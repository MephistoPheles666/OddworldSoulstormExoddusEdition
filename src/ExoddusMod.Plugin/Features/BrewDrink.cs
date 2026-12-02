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
        private Vector3 _hintPosition, _tipInHand, _headLocalPosition, _neckLocalPosition;
        private bool _hintCaptured, _soundStarted;
        private Quaternion _lockedHeadWorld, _lockedNeckRotation, _bottleInHandRotation;
        private readonly Dictionary<Transform, Quaternion> _sourceArm = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<Transform, Quaternion> _sipArm = new Dictionary<Transform, Quaternion>();
        private readonly Dictionary<Transform, Quaternion> _anchors = new Dictionary<Transform, Quaternion>();
        private Vector3 _gripSocket, _mouthInHead, _neckPoint, _bodyCentre, _headGuardCentre;
        private float _headGuardRadius, _bodyRadius;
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
            _lockedNeckRotation = _neck == null ? Quaternion.identity : _neck.localRotation;
            foreach (var id in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.RightShoulder })
            {
                var anchor = animator.GetBoneTransform(id);
                if (anchor != null) { Remember(anchor); _anchors[anchor] = anchor.localRotation; }
            }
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
                MeasureMouth();
                BuildSipPose();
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
                foreach (var bone in new[] { _shoulder, _elbow, _hand }) _sourceArm[bone] = bone.localRotation;
                _lockedHeadWorld = actorRotation * Quaternion.Inverse(root.rotation) * _head.rotation;
                if (_neck != null) _lockedNeckRotation = _neck.localRotation;
                var thumb = _abe.animator.GetBoneTransform(HumanBodyBones.RightThumbDistal);
                var index = _abe.animator.GetBoneTransform(HumanBodyBones.RightIndexDistal);
                if (thumb == null || index == null) throw new InvalidOperationException("Native thumb/index grip markers unavailable");
                // Leave room for a narrow glass neck instead of closing finger skin through it.
                for (var curl = 0.95f; Vector3.Distance(thumb.position, index.position) < 0.035f && curl >= 0.65f; curl -= 0.05f)
                    foreach (var finger in _fingers.Keys) finger.localRotation = Quaternion.Slerp(_rest[finger], _fingers[finger], curl);
                foreach (var finger in _fingers.Keys.ToArray()) _fingers[finger] = finger.localRotation;
                _gripSocket = _hand.InverseTransformPoint((thumb.position + index.position) * 0.5f);
                if (_gripSocket.magnitude > 0.001f) _gripSocket += _gripSocket.normalized * 0.008f;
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
                // The native throw grip can hold the body; drinking grips the neck BETWEEN thumb and index.
                _neckPoint = _bottleTip - _bottleAxis * height * 0.18f;
                _bodyCentre = (low + high) * 0.5f;
                _bodyRadius = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * _bottle.transform.lossyScale.magnitude / 1.732f * 0.35f;
                _bottle.transform.position += _hand.TransformPoint(_gripSocket) - _bottle.transform.TransformPoint(_neckPoint);
                _tipInHand = _hand.InverseTransformPoint(_bottle.transform.TransformPoint(_bottleTip));
                _bottleInHandRotation = Quaternion.Inverse(_hand.rotation) * _bottle.transform.rotation;
                Probe.Note($"BREWFART native bottle attachment={attachment.name}, IK hand={_hand.name}");
            }
            finally { Object.Destroy(holder); }
        }

        private Vector3 Forward => _abe.GetFlatDirection().normalized;
        private Vector3 Mouth => _head.TransformPoint(_mouthInHead);

        private void MeasureMouth()
        {
            LockHead();
            var head = _head.position;
            var forward = Forward;
            var across = Vector3.Cross(Vector3.up, forward).normalized;
            var jaw = _abe.animator.GetBoneTransform(HumanBodyBones.Jaw);
            var mouthY = jaw == null ? head.y + 0.06f : jaw.position.y + 0.035f;
            var front = float.NegativeInfinity;
            var points = 0;
            foreach (var skin in _abe.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.sharedMesh == null || !skin.bones.Any(b => b == _head)) continue;
                var baked = new Mesh();
                try
                {
                    skin.BakeMesh(baked);
                    var matrix = skin.transform.localToWorldMatrix;
                    foreach (var vertex in baked.vertices)
                    {
                        var world = matrix.MultiplyPoint3x4(vertex);
                        var relative = world - head;
                        if (Mathf.Abs(world.y - mouthY) > 0.035f || Mathf.Abs(Vector3.Dot(relative, across)) > 0.075f
                            || relative.sqrMagnitude > 0.25f) continue;
                        var ahead = Vector3.Dot(relative, forward);
                        if (ahead <= 0f) continue;
                        front = Mathf.Max(front, ahead); points++;
                    }
                }
                finally { Object.Destroy(baked); }
            }
            if (points == 0) throw new InvalidOperationException("No mouth-height head surface found; drink pose not applied");
            // The broad surface band finds the projecting nose/upper muzzle, not the lip itself.
            // Calibrate the contact point below and behind that surface; the arm now reaches it accurately.
            var lip = head + Vector3.up * (mouthY - head.y - 0.065f) + forward * (front - 0.040f);
            _mouthInHead = _head.InverseTransformPoint(lip);
            _headGuardCentre = _head.InverseTransformPoint(head + Vector3.up * (mouthY - head.y + 0.040f) + forward * front * 0.15f);
            _headGuardRadius = Mathf.Clamp(front * 0.8f, 0.1f, 0.18f);
            Probe.Note($"BREWFART measured mouth: vertices={points}, front={front:F3}, headLocal=({_mouthInHead.x:F3},{_mouthInHead.y:F3},{_mouthInHead.z:F3})");
        }

        private static System.Numerics.Vector3 N(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
        private static Vector3 U(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        private void SourceArm()
        {
            foreach (var bone in new[] { _shoulder, _elbow, _hand }) bone.localRotation = _sourceArm[bone];
        }
        private void BuildSipPose()
        {
            LockHead();
            SourceArm();
            var upper = Vector3.Distance(_shoulder.position, _elbow.position);
            var lower = Vector3.Distance(_elbow.position, _hand.position);
            var baseBottle = _bottle.transform.rotation;
            var outward = _shoulder.position - (_abe.Chest == null ? _abe.transform.position : _abe.Chest.position);
            outward.y = 0f;
            var pole = -Vector3.up + (outward.sqrMagnitude > 0.00001f ? outward.normalized : _abe.transform.right) * 0.35f;
            Probe.Note($"BREWFART arm geometry: upper={upper:F3}, forearm={lower:F3}, gripSocket={_gripSocket}, tipInHand={_tipInHand}");
            var best = float.PositiveInfinity;
            var bestWrist = 0f;
            var bestBend = 0f;
            var bestMouthError = 0f;
            var bestPenetration = 0f;
            try
            {
                // Bottle roll is free. Choose it ONCE to keep the wrist near the authored grip, not twist the elbow.
                foreach (var tilt in new[] { -0.3f, -0.15f, 0f })
                    for (var roll = 0; roll < 360; roll += 15)
                    {
                        SourceArm();
                        var axis = (-Forward + Vector3.up * tilt).normalized;
                        var bottleRotation = Quaternion.AngleAxis(roll, axis)
                            * Quaternion.FromToRotation(baseBottle * _bottleAxis, axis) * baseBottle;
                        var wristRotation = bottleRotation * Quaternion.Inverse(_bottleInHandRotation);
                        var target = Mouth - wristRotation * Vector3.Scale(_hand.lossyScale, _tipInHand);
                        var solve = DrinkArm.Solve(N(_shoulder.position), N(target), N(pole), upper, lower);
                        PlaceArm(U(solve.Elbow), U(solve.Wrist));
                        _hand.rotation = wristRotation;
                        // Clamp each candidate rather than rejecting every pose when the grip cannot reach the lips.
                        // The fixed FK path still uses shortest-arc interpolation and cannot accumulate rotations.
                        _shoulder.localRotation = Quaternion.RotateTowards(_rest[_shoulder], _shoulder.localRotation, 135f);
                        _elbow.localRotation = Quaternion.RotateTowards(_rest[_elbow], _elbow.localRotation, 145f);
                        _hand.localRotation = Quaternion.RotateTowards(_rest[_hand], _hand.localRotation, 95f);
                        var wristAngle = Quaternion.Angle(_sourceArm[_hand], _hand.localRotation);
                        var shoulderAngle = Quaternion.Angle(_rest[_shoulder], _shoulder.localRotation);
                        var mouthError = Vector3.Distance(_bottle.transform.TransformPoint(_bottleTip), Mouth);
                        var upperPose = _shoulder.localRotation; var lowerPose = _elbow.localRotation; var wristPose = _hand.localRotation;
                        var penetration = PathHeadPenetration(upperPose, lowerPose, wristPose);
                        // Head clearance takes precedence; reach and native wrist comfort rank the remaining candidates.
                        var score = penetration * 1000000f + mouthError * 20000f
                            + wristAngle * wristAngle * 0.01f + shoulderAngle * shoulderAngle * 0.001f;
                        if (score >= best) continue;
                        best = score; bestWrist = wristAngle; bestBend = solve.BendDegrees;
                        bestMouthError = mouthError; bestPenetration = penetration;
                        foreach (var bone in new[] { _shoulder, _elbow, _hand }) _sipArm[bone] = bone.localRotation;
                    }
                if (_sipArm.Count != 3) throw new InvalidOperationException("No bounded drinking arm pose found");
                RefineSipPose();
                foreach (var bone in new[] { _shoulder, _elbow, _hand }) bone.localRotation = _sipArm[bone];
                bestMouthError = Vector3.Distance(_bottle.transform.TransformPoint(_bottleTip), Mouth);
                bestPenetration = PathHeadPenetration(_sipArm[_shoulder], _sipArm[_elbow], _sipArm[_hand]);
                Probe.Note($"BREWFART sip keyframe: elbow={bestBend:F1} degrees, wrist deviation={bestWrist:F1}, mouth error={bestMouthError:F3}, head clearance deficit={bestPenetration:F3}; ranked bounded FK path");
            }
            finally { foreach (var bone in new[] { _shoulder, _elbow, _hand }) bone.localRotation = _rest[bone]; }
        }
        // Once per drink: remove the residual caused by clamping the analytic wrist solution.
        // The bottle and fingers stay rigidly attached; only bounded joint keyframes change.
        private void RefineSipPose()
        {
            var joints = new[] { _shoulder, _elbow, _hand };
            var limits = new[] { 135f, 145f, 95f };
            foreach (var bone in joints) bone.localRotation = _sipArm[bone];
            var original = joints.Select(b => b.localRotation).ToArray();
            float Cost()
            {
                var centre = _head.TransformPoint(_headGuardCentre);
                var penetration = Mathf.Max(0f, Mathf.Max(
                    _headGuardRadius + 0.004f - Vector3.Distance(_bottle.transform.TransformPoint(_bottleTip), centre), Mathf.Max(
                    _headGuardRadius + 0.01f - Vector3.Distance(_bottle.transform.TransformPoint(_neckPoint), centre),
                    _headGuardRadius + _bodyRadius - Vector3.Distance(_bottle.transform.TransformPoint(_bodyCentre), centre))));
                return penetration * 1000000f + Vector3.Distance(_bottle.transform.TransformPoint(_bottleTip), Mouth) * 20000f;
            }
            var baselinePath = PathHeadPenetration(original[0], original[1], original[2]);
            var score = Cost();
            foreach (var step in new[] { 4f, 2f, 1f, 0.5f })
                for (var pass = 0; pass < 4; pass++)
                {
                    var changed = false;
                    for (var joint = 0; joint < joints.Length; joint++)
                    {
                        var bone = joints[joint];
                        var start = bone.localRotation;
                        var bestRotation = start;
                        foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
                            foreach (var sign in new[] { -1f, 1f })
                            {
                                bone.localRotation = Quaternion.RotateTowards(_rest[bone], start * Quaternion.AngleAxis(step * sign, axis), limits[joint]);
                                var candidate = Cost();
                                if (candidate + 0.001f < score) { score = candidate; bestRotation = bone.localRotation; changed = true; }
                            }
                        bone.localRotation = bestRotation;
                    }
                    if (!changed) break;
                }
            var refined = joints.Select(b => b.localRotation).ToArray();
            var path = PathHeadPenetration(refined[0], refined[1], refined[2]);
            if (path <= baselinePath + 0.001f)
                for (var j = 0; j < joints.Length; j++) _sipArm[joints[j]] = refined[j];
            else
                for (var j = 0; j < joints.Length; j++) joints[j].localRotation = original[j];
        }

        private float PathHeadPenetration(Quaternion upper, Quaternion lower, Quaternion wrist)
        {
            var centre = _head.TransformPoint(_headGuardCentre);
            var penetration = 0f;
            for (var sample = 0; sample <= 10; sample++)
            {
                var t = sample / 10f;
                _shoulder.localRotation = Quaternion.Slerp(_rest[_shoulder], upper, t);
                _elbow.localRotation = Quaternion.Slerp(_rest[_elbow], lower, t);
                _hand.localRotation = Quaternion.Slerp(_rest[_hand], wrist, t);
                penetration = Mathf.Max(penetration, Mathf.Max(
                    _headGuardRadius + 0.004f - Vector3.Distance(_bottle.transform.TransformPoint(_bottleTip), centre), Mathf.Max(
                    _headGuardRadius + 0.01f - Vector3.Distance(_bottle.transform.TransformPoint(_neckPoint), centre),
                    _headGuardRadius + _bodyRadius - Vector3.Distance(_bottle.transform.TransformPoint(_bodyCentre), centre))));
            }
            return penetration;
        }
        private void PlaceArm(Vector3 elbow, Vector3 wrist)
        {
            var oldUpper = _elbow.position - _shoulder.position;
            var oldLower = _hand.position - _elbow.position;
            var newUpper = elbow - _shoulder.position;
            var newLower = wrist - elbow;
            var oldNormal = Vector3.Cross(oldUpper, oldLower).normalized;
            var newNormal = Vector3.Cross(newUpper, newLower).normalized;
            if (oldNormal.sqrMagnitude < 0.5f) oldNormal = Vector3.Cross(oldUpper, Forward).normalized;
            var frame = Quaternion.LookRotation(newUpper, newNormal) * Quaternion.Inverse(Quaternion.LookRotation(oldUpper, oldNormal));
            _shoulder.rotation = frame * _shoulder.rotation;
            _elbow.rotation = Quaternion.FromToRotation(_hand.position - _elbow.position, wrist - _elbow.position) * _elbow.rotation;
        }
        private void LockHead()
        {
            foreach (var anchor in _anchors) if (anchor.Key != null) anchor.Key.localRotation = anchor.Value;
            if (_neck != null && _rest.TryGetValue(_neck, out var neck))
            {
                _neck.localPosition = _neckLocalPosition; _neck.localRotation = _lockedNeckRotation;
            }
            if (_head != null) { _head.localPosition = _headLocalPosition; _head.rotation = _lockedHeadWorld; }
        }
        public void ApplyIK(global::Character character, int layer, float seconds)
        {
            if (character != _abe || layer != 0 || !_abe.animator.isHuman) return;
            var animator = _abe.animator;
            if (!_hintCaptured)
            {
                _hintWeight = animator.GetIKHintPositionWeight(AvatarIKHint.RightElbow);
                _hintPosition = animator.GetIKHintPosition(AvatarIKHint.RightElbow); _hintCaptured = true;
            }
            // Exactly ONE author controls the drinking arm. Unity IK must not fight the fixed FK keyframes.
            animator.SetLookAtWeight(0f);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            _ikFrame = Time.frameCount;
        }
        public void Pose(float seconds)
        {
            LockHead();
            if (_aimLayer >= 0) _abe.animator.SetLayerWeight(_aimLayer, 0f);
            var lift = GasMotion.DrinkLift(seconds);
            foreach (var bone in new[] { _shoulder, _elbow, _hand })
                if (bone != null && _sipArm.TryGetValue(bone, out var sip)) bone.localRotation = Quaternion.Slerp(_rest[bone], sip, lift);
            foreach (var pair in _fingers)
                if (pair.Key != null) pair.Key.localRotation = Quaternion.Slerp(_rest[pair.Key], pair.Value, Mathf.Clamp01(seconds / 0.22f));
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
