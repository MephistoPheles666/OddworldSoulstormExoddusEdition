using System;
using System.Collections.Generic;
using System.Linq;
using ExoddusMod.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>A frozen sample of Abe's native throwing grip, raised to drink without playing its shake loop.</summary>
    internal sealed class BrewDrink : IDisposable
    {
        private const uint DrinkEvent = 3585598286u;
        private static bool _bankTried, _bankReady;
        private global::Abe _abe;
        private GameObject _bottle;
        private Transform _hand, _elbow, _shoulder, _head, _neck;
        private readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<Transform, Quaternion> _fingers = new Dictionary<Transform, Quaternion>();
        private static global::Abe _restoreIK;
        private static float _restorePositionWeight, _restoreRotationWeight, _restoreHintWeight;
        private static Vector3 _restoreHintPosition;
        private float _positionWeight, _rotationWeight, _hintWeight;
        private Vector3 _hintPosition, _startWristLocal, _tipInHand, _headLocalPosition, _neckLocalPosition;
        private bool _hintCaptured, _soundStarted;
        private Quaternion _lockedHeadWorld, _startWristRotation, _gripBottleRotation, _gripHandRotation, _bottleInHandRotation;
        private Vector3 _bottleAxis = Vector3.up, _bottleTip;
        private readonly Quaternion _holdRotation = Quaternion.Euler(-90f, 0f, 0f);
        private int _ikFrame = -1;
        private int _aimLayer = -1;
        private float _aimWeight;
        private readonly List<(Renderer Item, bool Enabled)> _hiddenHeld = new List<(Renderer, bool)>();

        public BrewDrink(global::Abe abe, global::InventoryManager manager)
        {
            _abe = abe;
            var animator = abe.animator;
            _positionWeight = abe.IKPositionWeightRightHand;
            _rotationWeight = abe.IKRotationWeightRightHand;
            _hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightHand) : abe.m_RightHand;
            _elbow = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightLowerArm) : _hand?.parent;
            _shoulder = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightUpperArm) : _elbow?.parent;
            _head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : abe.Head;
            _neck = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Neck) : _head?.parent;
            if (_hand == null || _head == null) throw new InvalidOperationException("Drinking hand/head unavailable");
            foreach (var bone in new[] { _hand, _elbow, _shoulder, _head, _neck }) Remember(bone);
            foreach (HumanBodyBones id in Enum.GetValues(typeof(HumanBodyBones)))
            {
                var name = id.ToString();
                if (!name.StartsWith("Right") || !(name.Contains("Thumb") || name.Contains("Index")
                    || name.Contains("Middle") || name.Contains("Ring") || name.Contains("Little"))) continue;
                var finger = animator.GetBoneTransform(id);
                if (finger != null) { Remember(finger); _fingers[finger] = finger.localRotation; }
            }
            _headLocalPosition = _head.localPosition;
            _neckLocalPosition = _neck == null ? Vector3.zero : _neck.localPosition;
            _lockedHeadWorld = _head.rotation;
            _startWristRotation = _hand.rotation;
            _startWristLocal = abe.transform.InverseTransformPoint(_hand.position);
            try
            {
                SampleNativeGrip();
                var nativeAim = abe.aimController?.TryCast<global::AimControllerBasic>();
                if (nativeAim != null && nativeAim.aimLayer > 0 && nativeAim.aimLayer < animator.layerCount)
                {
                    _aimLayer = nativeAim.aimLayer; _aimWeight = animator.GetLayerWeight(_aimLayer);
                    animator.SetLayerWeight(_aimLayer, 0f);
                }
                var held = abe.InHandPickUp;
                if (held != null)
                    foreach (var renderer in held.GetComponentsInChildren<Renderer>(true))
                    {
                        _hiddenHeld.Add((renderer, renderer.enabled)); renderer.enabled = false;
                    }
                MakeBottle(manager);
                global::AudioWrapper.PostEvent("Play_sfx_bottle_cap_impact", abe.gameObject);
            }
            catch { Dispose(); throw; }
        }

        private void Remember(Transform bone)
        {
            if (bone != null && !_rest.ContainsKey(bone)) _rest[bone] = bone.localRotation;
        }

        private void SampleNativeGrip()
        {
            var controller = _abe.animator.runtimeAnimatorController;
            var clips = controller == null ? Array.Empty<AnimationClip>() : controller.animationClips.ToArray();
            var clip = clips.FirstOrDefault(c => c != null && c.name.Equals("abe_throw_mid_idle", StringComparison.OrdinalIgnoreCase))
                ?? Resources.FindObjectsOfTypeAll<AnimationClip>().FirstOrDefault(c => c.name.Equals("abe_throw_mid_idle", StringComparison.OrdinalIgnoreCase));
            if (clip == null) throw new InvalidOperationException("Native abe_throw_mid_idle grip clip unavailable");
            var root = _abe.animator.transform;
            var saved = root.GetComponentsInChildren<Transform>(true)
                .Select(t => (Bone: t, Position: t.localPosition, Rotation: t.localRotation, Scale: t.localScale)).ToArray();
            var events = _abe.animator.fireEvents;
            var actorRotation = root.rotation;
            try
            {
                // Direct fixed-time clip sampling: no animator-state transition, throw input, pickup or shake loop.
                _abe.animator.fireEvents = false;
                clip.SampleAnimation(root.gameObject, Mathf.Min(0.12f, clip.length * 0.15f));
                foreach (var finger in _fingers.Keys.ToArray()) _fingers[finger] = finger.localRotation;
                var relativeHand = Quaternion.Inverse(root.rotation) * _hand.rotation;
                _gripHandRotation = actorRotation * relativeHand;
                var changed = _fingers.Count(p => Quaternion.Angle(_rest[p.Key], p.Value) > 1f);
                Probe.Note($"BREWFART native grip sampled: {clip.name}, finger bones={_fingers.Count}, changed={changed}");
            }
            finally
            {
                foreach (var item in saved)
                    if (item.Bone != null)
                    {
                        item.Bone.localPosition = item.Position;
                        item.Bone.localRotation = item.Rotation;
                        item.Bone.localScale = item.Scale;
                    }
                _abe.animator.fireEvents = events;
            }
        }

        private void MakeBottle(global::InventoryManager manager)
        {
            var definition = manager.GetItemDefinitionByItemID(global::ItemID.BrewBottle);
            if (definition == null || definition.prefab == null) throw new InvalidOperationException("Brew bottle model unavailable");
            var holder = new GameObject("Exoddus drink bottle holder");
            holder.SetActive(false);
            try
            {
                _bottle = Object.Instantiate(definition.prefab, holder.transform);
                for (var pass = 0; pass < 2; pass++)
                    foreach (var part in _bottle.GetComponentsInChildren<Component>(true).Reverse())
                    {
                        if (part == null) continue;
                        var type = part.GetIl2CppType().Name;
                        if (type == "Transform" || type == "MeshFilter" || type == "MeshRenderer" || type == "SkinnedMeshRenderer") continue;
                        Object.DestroyImmediate(part);
                    }
                var attachment = _abe.m_RightHand == null ? _hand : _abe.m_RightHand;
                _bottle.transform.SetParent(attachment, false);
                // Exactly the attachment used by Abe.InitProjectile; keep the model's native scale for this grip.
                _bottle.transform.localPosition = global::Abe.ItemHandPositionOffset;
                _bottle.transform.localRotation = _holdRotation;
                foreach (var child in _bottle.GetComponentsInChildren<Transform>(true)) child.gameObject.SetActive(true);
                foreach (var renderer in _bottle.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
                var low = Vector3.one * float.MaxValue; var high = Vector3.one * float.MinValue;
                var measured = false;
                foreach (var mesh in _bottle.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mesh.sharedMesh == null) continue;
                    var bounds = mesh.sharedMesh.bounds;
                    for (var corner = 0; corner < 8; corner++)
                    {
                        var signs = new Vector3((corner & 1) == 0 ? -1f : 1f,
                            (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                        var point = bounds.center + Vector3.Scale(bounds.extents, signs);
                        var local = _bottle.transform.InverseTransformPoint(mesh.transform.TransformPoint(point));
                        low = Vector3.Min(low, local); high = Vector3.Max(high, local); measured = true;
                    }
                }
                if (!measured) throw new InvalidOperationException("Brew bottle model bounds unavailable");
                var size = high - low; var longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                _bottleAxis = size.y >= longest * 0.7f ? Vector3.up : size.x >= size.z ? Vector3.right : Vector3.forward;
                var height = _bottleAxis.y > 0f ? size.y : _bottleAxis.x > 0f ? size.x : size.z;
                _bottleTip = (low + high) * 0.5f + _bottleAxis * height * 0.5f;
                _tipInHand = _hand.InverseTransformPoint(_bottle.transform.TransformPoint(_bottleTip));
                _bottleInHandRotation = Quaternion.Inverse(_hand.rotation) * _bottle.transform.rotation;
                _gripBottleRotation = _gripHandRotation * _bottleInHandRotation;
                Probe.Note($"BREWFART native bottle attachment={attachment.name}, IK hand={_hand.name}");
            }
            finally { Object.Destroy(holder); }
        }

        private Vector3 Forward => _abe.GetFlatDirection().normalized;
        private Vector3 Mouth => _head.position + Forward * 0.2f + Vector3.up * 0.06f;
        private Quaternion WristRotation(float seconds)
        {
            var desiredAxis = (-Forward * 0.94f - Vector3.up * 0.34f).normalized;
            var bottleRotation = Quaternion.FromToRotation(_gripBottleRotation * _bottleAxis, desiredAxis) * _gripBottleRotation;
            return Quaternion.Slerp(_startWristRotation, bottleRotation * Quaternion.Inverse(_bottleInHandRotation), GasMotion.DrinkLift(seconds));
        }
        private Vector3 WristPosition(float seconds)
        {
            var rotation = WristRotation(seconds);
            var target = Mouth + Forward * 0.015f - rotation * Vector3.Scale(_hand.lossyScale, _tipInHand);
            return Vector3.Lerp(_abe.transform.TransformPoint(_startWristLocal), target, GasMotion.DrinkLift(seconds));
        }
        private void LockHead()
        {
            if (_neck != null && _rest.TryGetValue(_neck, out var neck))
            {
                _neck.localPosition = _neckLocalPosition; _neck.localRotation = neck;
            }
            if (_head != null) { _head.localPosition = _headLocalPosition; _head.rotation = _lockedHeadWorld; }
        }

        public void ApplyIK(global::Character character, int layer, float seconds)
        {
            if (character != _abe || layer != 0 || !_abe.animator.isHuman) return;
            LockHead();
            var animator = _abe.animator;
            if (!_hintCaptured)
            {
                _hintWeight = animator.GetIKHintPositionWeight(AvatarIKHint.RightElbow);
                _hintPosition = animator.GetIKHintPosition(AvatarIKHint.RightElbow); _hintCaptured = true;
            }
            animator.SetLookAtWeight(0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKPosition(AvatarIKGoal.RightHand, WristPosition(seconds));
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 1f);
            animator.SetIKRotation(AvatarIKGoal.RightHand, WristRotation(seconds));
            if (_shoulder != null)
            {
                animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, GasMotion.DrinkLift(seconds));
                animator.SetIKHintPosition(AvatarIKHint.RightElbow, _shoulder.position - Vector3.up * 0.24f - Forward * 0.03f);
            }
            _ikFrame = Time.frameCount;
        }

        public void Pose(float seconds)
        {
            LockHead();
            if (_aimLayer >= 0) _abe.animator.SetLayerWeight(_aimLayer, 0f);
            foreach (var pair in _fingers)
                if (pair.Key != null) pair.Key.localRotation = Quaternion.Slerp(_rest[pair.Key], pair.Value, Mathf.Clamp01(seconds / 0.22f));
            if (_hand != null && _elbow != null && _shoulder != null && _ikFrame != Time.frameCount)
            {
                var target = WristPosition(seconds);
                for (var i = 0; i < 4; i++) { AimJoint(_elbow, target); AimJoint(_shoulder, target); }
            }
            if (_hand != null) _hand.rotation = WristRotation(seconds);
            // Bottle stays attached to the palm using native coordinates: it never slides independently through the hand.
        }

        public void Tick(float seconds)
        {
            Pose(seconds);
            if (!_soundStarted && seconds >= 0.42f)
            {
                _soundStarted = true;
                Guard.Run("BrewDrinkSound", () =>
                {
                    if (!_bankTried)
                    {
                        _bankTried = true;
                        var result = global::AkSoundEngine.LoadBank("Fleech_Basic", out var bank);
                        _bankReady = result == global::AKRESULT.AK_Success || result == global::AKRESULT.AK_BankAlreadyLoaded;
                        Probe.Note($"BREWFART drinking bank: {result}, id={bank}");
                    }
                    if (_bankReady)
                    {
                        var playing = global::AkSoundEngine.PostEvent(DrinkEvent, _abe.gameObject);
                        Probe.Note($"BREWFART drinking sound playing={playing}");
                    }
                });
            }
        }
        private void AimJoint(Transform joint, Vector3 target)
        {
            var from = _hand.position - joint.position; var to = target - joint.position;
            if (from.sqrMagnitude > 0.00001f && to.sqrMagnitude > 0.00001f)
                joint.rotation = Quaternion.FromToRotation(from, to) * joint.rotation;
        }
        public static bool NeedsRestore(global::Character character) => _restoreIK != null && character == _restoreIK;
        public static void RestoreIK(global::Character character, int layer)
        {
            if (_restoreIK == null || character != _restoreIK || layer != 0) return;
            character.animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _restorePositionWeight);
            character.animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _restoreRotationWeight);
            character.animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, _restoreHintWeight);
            character.animator.SetIKHintPosition(AvatarIKHint.RightElbow, _restoreHintPosition);
            _restoreIK = null;
        }
        public void Dispose()
        {
            if (_ikFrame >= 0 && _abe != null)
            {
                _restoreIK = _abe; _restorePositionWeight = _positionWeight; _restoreRotationWeight = _rotationWeight;
                _restoreHintWeight = _hintWeight; _restoreHintPosition = _hintPosition;
            }
            if (_soundStarted && _abe != null)
                Guard.Run("BrewDrinkSound", () => global::AkSoundEngine.ExecuteActionOnEvent(DrinkEvent,
                    global::AkActionOnEventType.AkActionOnEventType_Stop, _abe.gameObject, 80,
                    global::AkCurveInterpolation.AkCurveInterpolation_Linear));
            if (_aimLayer >= 0 && _abe != null) _abe.animator.SetLayerWeight(_aimLayer, _aimWeight);
            foreach (var pair in _hiddenHeld) if (pair.Item != null) pair.Item.enabled = pair.Enabled;
            _hiddenHeld.Clear();
            if (_bottle != null) Object.Destroy(_bottle);
            _bottle = null;
            foreach (var pair in _rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            _rest.Clear(); _fingers.Clear(); _abe = null;
        }
    }
}
