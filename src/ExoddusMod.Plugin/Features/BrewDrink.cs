using System;
using System.Collections.Generic;
using System.Linq;
using ExoddusMod.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>A native hand IK target and visible bottle, with a timed native drinking sound.</summary>
    internal sealed class BrewDrink : IDisposable
    {
        private const uint DrinkEvent = 3585598286u; // Play_fleech_drink_quarma, shipped Fleech_Basic bank
        private static bool _bankTried, _bankReady;
        private global::Abe _abe;
        private GameObject _bottle;
        private Transform _hand, _elbow, _shoulder, _head;
        private readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();
        private static global::Abe _restoreIK;
        private static float _restorePositionWeight, _restoreRotationWeight;
        private float _positionWeight, _rotationWeight;
        private float _bottleHeight = 0.35f;
        private Vector3 _bottleAxis = Vector3.up, _bottleCentre;
        private bool _soundStarted;
        private int _ikFrame = -1;

        public BrewDrink(global::Abe abe, global::InventoryManager manager)
        {
            _abe = abe;
            var animator = abe.animator;
            _positionWeight = abe.IKPositionWeightLeftHand;
            _rotationWeight = abe.IKRotationWeightLeftHand;
            _hand = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftHand) : abe.m_LeftHand;
            _elbow = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftLowerArm) : _hand?.parent;
            _shoulder = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftUpperArm) : _elbow?.parent;
            _head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : abe.Head;
            foreach (var bone in new[] { _hand, _elbow, _shoulder })
                if (bone != null) _rest[bone] = bone.localRotation;
            try
            {
                MakeBottle(manager);
                global::AudioWrapper.PostEvent("Play_sfx_bottle_cap_impact", abe.gameObject);
                Probe.Note($"BREWFART drink rig: human={animator.isHuman}, hand={_hand?.name}, elbow={_elbow?.name}, shoulder={_shoulder?.name}");
            }
            catch { Dispose(); throw; }
        }

        private void MakeBottle(global::InventoryManager manager)
        {
            var definition = manager.GetItemDefinitionByItemID(global::ItemID.BrewBottle);
            if (definition == null || definition.prefab == null || _hand == null)
                throw new InvalidOperationException("Brew drinking bottle or hand unavailable");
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
                _bottle.transform.SetParent(_hand, false);
                _bottle.transform.localPosition = Vector3.zero;
                _bottle.transform.localRotation = Quaternion.identity;
                foreach (var child in _bottle.GetComponentsInChildren<Transform>(true)) child.gameObject.SetActive(true);
                foreach (var renderer in _bottle.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
                // Mesh bounds remain available on inactive prefabs, unlike renderer world bounds.
                foreach (var mesh in _bottle.GetComponentsInChildren<MeshFilter>(true))
                    if (mesh.sharedMesh != null)
                    {
                        var size = mesh.sharedMesh.bounds.size;
                        var scale = mesh.transform.lossyScale;
                        _bottleHeight = Mathf.Clamp(Mathf.Max(size.x * Mathf.Abs(scale.x),
                            Mathf.Max(size.y * Mathf.Abs(scale.y), size.z * Mathf.Abs(scale.z))), 0.2f, 0.5f);
                        var axis = size.y >= size.x && size.y >= size.z ? Vector3.up
                            : size.x >= size.z ? Vector3.right : Vector3.forward;
                        _bottleAxis = _bottle.transform.InverseTransformDirection(mesh.transform.TransformDirection(axis)).normalized;
                        _bottleCentre = _bottle.transform.InverseTransformPoint(mesh.transform.TransformPoint(mesh.sharedMesh.bounds.center));
                        break;
                    }
            }
            finally { Object.Destroy(holder); }
        }

        private Vector3 Forward => _abe.GetFlatDirection().normalized;
        private Vector3 Mouth => _head.position + Forward * 0.26f + Vector3.up * 0.08f;
        private Vector3 Wrist => Mouth + Forward * (_bottleHeight * 0.55f + 0.04f) - Vector3.up * (_bottleHeight * 0.33f);

        // Invoked after the game's OnAnimatorIK, within Unity's IK pass, so the animator actually solves the arm.
        public void ApplyIK(global::Character character, int layer, float seconds)
        {
            if (character != _abe || layer != 0 || _head == null || !_abe.animator.isHuman) return;
            var weight = GasMotion.DrinkLift(seconds);
            var animator = _abe.animator;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, weight);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, Wrist);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, weight * 0.75f);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, Quaternion.LookRotation(-Forward, Vector3.up));
            _ikFrame = Time.frameCount;
        }

        public void Tick(float seconds)
        {
            var weight = GasMotion.DrinkLift(seconds);
            if (_head != null && _hand != null && _elbow != null && _shoulder != null && _ikFrame != Time.frameCount)
            {
                // Fallback for an avatar/layer without an IK pass: solve BOTH arm joints, not one guessed bone.
                var target = Vector3.Lerp(_hand.position, Wrist, weight);
                for (var i = 0; i < 4; i++)
                {
                    AimJoint(_elbow, target);
                    AimJoint(_shoulder, target);
                }
            }
            if (_bottle != null && _hand != null)
            {
                var axis = Vector3.Slerp(Vector3.up, (-Forward * 0.85f + Vector3.up * 0.52f).normalized, weight);
                _bottle.transform.rotation = Quaternion.FromToRotation(_bottleAxis, axis);
                _bottle.transform.position = _hand.position + axis * (_bottleHeight * 0.1f)
                    - _bottle.transform.TransformVector(_bottleCentre);
            }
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
                        var id = global::AkSoundEngine.PostEvent(DrinkEvent, _abe.gameObject);
                        Probe.Note($"BREWFART drinking sound playing={id}");
                    }
                });
            }
        }

        private void AimJoint(Transform joint, Vector3 target)
        {
            var from = _hand.position - joint.position;
            var to = target - joint.position;
            if (from.sqrMagnitude > 0.00001f && to.sqrMagnitude > 0.00001f)
                joint.rotation = Quaternion.FromToRotation(from, to) * joint.rotation;
        }

        // IK setters must run inside an IK callback, including restoration after drinking.
        public static bool NeedsRestore(global::Character character) => _restoreIK != null && character == _restoreIK;

        public static void RestoreIK(global::Character character, int layer)
        {
            if (_restoreIK == null || character != _restoreIK || layer != 0) return;
            character.animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, _restorePositionWeight);
            character.animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, _restoreRotationWeight);
            _restoreIK = null;
        }

        public void Dispose()
        {
            if (_ikFrame >= 0 && _abe != null)
            {
                _restoreIK = _abe;
                _restorePositionWeight = _positionWeight;
                _restoreRotationWeight = _rotationWeight;
            }
            if (_soundStarted && _abe != null)
                Guard.Run("BrewDrinkSound", () => global::AkSoundEngine.ExecuteActionOnEvent(DrinkEvent,
                    global::AkActionOnEventType.AkActionOnEventType_Stop, _abe.gameObject, 80,
                    global::AkCurveInterpolation.AkCurveInterpolation_Linear));
            if (_bottle != null) Object.Destroy(_bottle);
            _bottle = null;
            foreach (var pair in _rest) if (pair.Key != null) pair.Key.localRotation = pair.Value;
            _rest.Clear();
            _abe = null;
        }
    }
}
