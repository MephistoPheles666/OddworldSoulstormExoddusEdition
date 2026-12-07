using System;
using System.Globalization;
using BepInEx.Configuration;
using ExoddusMod.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>A possession-local permission to use native locomotion on one physically verified static path.</summary>
    internal sealed class DistantSligWalk
    {
        private static ConfigEntry<bool> _enabled;
        private readonly global::PantsSlig _slig;
        private readonly string _name;
        private readonly PlatformSurvey _survey = new PlatformSurvey(40f);
        private readonly Il2CppStructArray<RaycastHit> _hits = new Il2CppStructArray<RaycastHit>(32);
        private readonly Il2CppReferenceArray<Collider> _overlaps = new Il2CppReferenceArray<Collider>(32);
        private readonly int[] _supportIds = new int[5];
        private readonly CallGate _notes = new CallGate(4, 1.0);
        private global::SplineRevival.PathController _path;
        private global::SplineRevival.CurvedPath _curve;
        private CharacterController _body;
        private Vector3 _pathPosition, _pathScale, _rootOffset;
        private Quaternion _pathRotation;
        private float _originT, _minimumT, _maximumT, _radius, _height, _footOffset;
        private bool _initialized, _failed, _reported, _useFront, _describedFloor;
        private float _offset;
        private int _surveyFrame = -1;
        private string _reason;

        public static void Bind(ConfigFile config)
            => _enabled = config.Bind("BackgroundSligs", "WalkOnVerifiedPlatforms", true,
                "Allow native walking only on a surveyed static background platform. False restores the original stationary gunner for every distant slig.");
        public static bool Enabled => _enabled != null && _enabled.Value;
        public DistantSligWalk(global::PantsSlig slig) { _slig = slig; _name = slig.name; }
        public bool NativeLocomotion => PlatformWalk.NativeLocomotion(_enabled != null && _enabled.Value,
            !_failed && _initialized && _survey.Walkable && SamePath(),
            _slig != null && _slig.IsPossessed && global::App.Player == _slig, Input.GetMouseButton(1));

        public void Tick()
        {
            if (_failed || _enabled == null || !_enabled.Value || _slig == null || !_slig.IsPossessed) return;
            try
            {
                if (!_initialized)
                {
                    _path = _slig.m_PathController; _body = _slig.CharacterController;
                    if (_path == null || _path.curvedPath == null || _body == null || !_body.enabled || !_body.detectCollisions)
                    { Fail("missing path or physical character controller"); return; }
                    _curve = _path.curvedPath;
                    _pathPosition = _curve.transform.position; _pathRotation = _curve.transform.rotation;
                    _pathScale = _curve.transform.lossyScale;
                    _originT = _minimumT = _maximumT = _path.t;
                    _useFront = _path.useFront; _offset = _path.offset;
                    _rootOffset = _slig.transform.position - _path.GetPosition();
                    var scale = _body.transform.lossyScale;
                    _radius = Mathf.Max(0.12f, _body.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z))) + 0.06f;
                    _height = Mathf.Max(_body.height * Mathf.Abs(scale.y), _radius * 2f + 0.15f);
                    _footOffset = _body.bounds.min.y - _slig.transform.position.y;
                    _initialized = true;
                    Probe.Note($"WALK survey started: {_name}, path={_curve.name}, t={_originT:F3}, radius={_radius:F2}; gunner until complete");
                }
                if (!SamePath()) { Fail("path changed or platform moved (" + PathChange() + ")"); return; }
                if (_survey.Complete || _surveyFrame == Time.frameCount) return;
                _surveyFrame = Time.frameCount;
                for (var i = 0; i < 6 && !_survey.Complete; i++)
                {
                    var distance = _survey.NextOffset;
                    _reason = null;
                    var t = _curve.GetTWithDistance(_originT, distance, _path.useFront, false);
                    var actual = _curve.GetDistanceBetweenT(_originT, t, _path.useFront, 0f);
                    var ok = PlatformWalk.Inside(t, 0f, _curve.MaxT)
                        && Mathf.Abs(Mathf.Abs(actual) - Mathf.Abs(distance)) <= 0.12f
                        && SupportAt(PathPoint(t), t, true);
                    if (ok) { _minimumT = Mathf.Min(_minimumT, t); _maximumT = Mathf.Max(_maximumT, t); }
                    else Probe.Note($"WALK survey boundary: {_name}, offset={distance:F2}, t={t:F3}, reason={_reason ?? "path endpoint"}");
                    _survey.Observe(ok);
                }
                if (_survey.Complete && !_reported)
                {
                    _reported = true;
                    Probe.Note(string.Format(CultureInfo.InvariantCulture,
                        "WALK survey result: {0}, mode={1}, behind={2:F2}, ahead={3:F2}, t=[{4:F3},{5:F3}]",
                        _name, _survey.Walkable ? "native walking" : "stationary gunner", _survey.Behind, _survey.Ahead, _minimumT, _maximumT));
                }
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); }
        }
        private bool SamePath()
        {
            if (_slig == null || _path == null || _curve == null || _body == null || !_body.enabled || !_body.detectCollisions
                || _slig.m_PathController != _path || _path.curvedPath != _curve
                || _path.useFront != _useFront || Mathf.Abs(_path.offset - _offset) >= 0.01f) return false;
            var moved = _curve.transform.position - _pathPosition;
            return PlatformWalk.SamePlatform(moved.x, moved.y, moved.z,
                Quaternion.Angle(_curve.transform.rotation, _pathRotation),
                Vector3.Distance(_curve.transform.lossyScale, _pathScale));
        }
        // Which of those it was, for the log.
        private string PathChange()
        {
            if (_slig == null || _path == null || _curve == null || _body == null) return "something is gone";
            return $"body={_body.enabled}/{_body.detectCollisions}, samePath={_slig.m_PathController == _path && _path.curvedPath == _curve}, "
                + $"front={_path.useFront == _useFront}, offset={_path.offset - _offset:F3}, moved={_curve.transform.position - _pathPosition}, "
                + $"turned={Quaternion.Angle(_curve.transform.rotation, _pathRotation):F2}";
        }
        private Vector3 PathPoint(float t) => _path.GetPosition(t, _path.useFront, _path.offset) + _rootOffset;
        private bool InCorridor(float t) => SamePath() && PlatformWalk.Inside(t, _minimumT, _maximumT);

        public bool MayAdvance(float distance, bool allowForwardFlip, bool flattenDistance)
        {
            try
            {
                if (!NativeLocomotion || !InCorridor(_path.t)) return false;
                if (Mathf.Abs(distance) < 0.000001f) return true;
                var steps = PlatformWalk.Samples(Mathf.Abs(distance));
                if (steps == 0) return Block("oversized or invalid path step");
                for (var i = 1; i <= steps; i++)
                {
                    var t = _path.GetTWithDistance(distance * i / steps, allowForwardFlip, flattenDistance);
                    if (!InCorridor(t) || !SupportAt(PathPoint(t), t, false)) return Block("path edge or support lost");
                }
                return true;
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); return false; }
        }
        public bool MayMove(Vector3 motion, float startT)
        {
            try
            {
                if (!NativeLocomotion || !InCorridor(_path.t)) return false;
                var horizontal = new Vector3(motion.x, 0f, motion.z);
                var steps = PlatformWalk.Samples(horizontal.magnitude);
                if (steps == 0 || !float.IsFinite(motion.y) || motion.y > 0.35f) return Block("oversized or upward body step");
                var root = _slig.transform.position;
                for (var i = 1; i <= steps; i++)
                {
                    var fraction = (float)i / steps;
                    var t = Mathf.Lerp(startT, _path.t, fraction);
                    var candidate = root + horizontal * fraction;
                    // Gravity is resolved by the native controller against the verified floor, not by accepting an airborne landing.
                    candidate.y = PathPoint(t).y;
                    if (!InCorridor(t) || !SupportAt(candidate, t, false)) return Block("body footprint would leave the floor");
                }
                return true;
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); return false; }
        }
        private bool SupportAt(Vector3 root, float t, bool clearance)
        {
            var segment = _curve.GetSegment(t);
            if (segment == null || segment.IsScalable)
            { _reason = segment == null ? "missing native segment" : "scalable segment"; return false; }
            var floor = segment.FloorCollider;
            var pathLock = _slig.LockToPathPosition && _slig.ShouldLockPositionToPlatform();
            if (!_describedFloor)
            {
                _describedFloor = true;
                Probe.Note($"WALK floor: {_name}, floor={(floor == null ? "not registered; checking world floor" : floor.name)}, pathLock={pathLock}, footOffset={_footOffset:F3}, rootOffset={_rootOffset}");
                if (floor != null) Probe.Note($"WALK floor flags: enabled={floor.enabled}, trigger={floor.isTrigger}, active={floor.gameObject.activeInHierarchy}, rigidbody={floor.attachedRigidbody != null}, layerIgnored={Physics.GetIgnoreLayerCollision(_body.gameObject.layer, floor.gameObject.layer)}, pairIgnored={Physics.GetIgnoreCollision(_body, floor)}");
            }
            var tangent = _curve.GetTangent(t, _path.useFront, Space.World); tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.0001f) { _reason = "invalid path tangent"; return false; }
            tangent.Normalize();
            var normal = Vector3.Cross(Vector3.up, tangent);
            var foot = root + Vector3.up * _footOffset;
            for (var i = 0; i < 5; i++)
            {
                var offset = i == 0 ? Vector3.zero : i == 1 ? tangent * _radius : i == 2 ? -tangent * _radius
                    : i == 3 ? normal * _radius : -normal * _radius;
                var at = foot + offset;
                var count = Physics.RaycastNonAlloc(at + Vector3.up * 0.4f, Vector3.down, _hits, 0.8f, ~0, QueryTriggerInteraction.Ignore);
                if (count == _hits.Length) { _reason = "ambiguous floor query overflow"; return false; }
                var nearest = float.PositiveInfinity; var supported = false;
                var supportId = 0; var details = "no ray hit";
                for (var h = 0; h < count; h++)
                {
                    var hit = _hits[h]; var collider = hit.collider;
                    if (collider == null || collider.transform.IsChildOf(_slig.transform) || MineRules.IsNoWall(collider.name)) continue;
                    if (hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    var own = OwnFloor(collider, segment);
                    var layerIgnored = Physics.GetIgnoreLayerCollision(_body.gameObject.layer, collider.gameObject.layer);
                    var pairIgnored = Physics.GetIgnoreCollision(_body, collider);
                    var eligible = PlatformWalk.CollisionSupport(own, layerIgnored, pairIgnored, pathLock);
                    supported = PlatformWalk.Supported(eligible, collider.attachedRigidbody != null, hit.point.y - at.y, hit.normal.y);
                    supportId = supported ? collider.GetInstanceID() : 0;
                    if (!supported) details = $"hit={collider.name}, dy={hit.point.y-at.y:F3}, up={hit.normal.y:F3}, own={own}, layerIgnored={layerIgnored}, pairIgnored={pairIgnored}, pathLock={pathLock}, dynamic={collider.attachedRigidbody != null}";

                }
                if (!supported) { _reason = $"footprint sample {i}: {details}"; return false; }
                _supportIds[i] = supportId;
            }
            if (clearance)
            {
                var low = foot + Vector3.up * (_radius + 0.08f);
                var high = foot + Vector3.up * (_height - _radius);
                var count = Physics.OverlapCapsuleNonAlloc(low, high, _radius * 0.92f, _overlaps, ~0, QueryTriggerInteraction.Ignore);
                if (count == _overlaps.Length) { _reason = "ambiguous body query overflow"; return false; }
                for (var i = 0; i < count; i++)
                {
                    var collider = _overlaps[i];
                    if (collider == null || OwnFloor(collider, segment) || Array.IndexOf(_supportIds, collider.GetInstanceID()) >= 0
                        || collider.transform.IsChildOf(_slig.transform)
                        || MineRules.IsNoWall(collider.name)
                        || Physics.GetIgnoreLayerCollision(_body.gameObject.layer, collider.gameObject.layer)
                        || Physics.GetIgnoreCollision(_body, collider)) continue;
                    _reason = "body clearance blocked"; return false;
                }
            }
            _reason = null; return true;
        }
        private bool OwnFloor(Collider collider, global::SplineRevival.PathSegment segment)
        {
            if (collider == segment.FloorCollider) return true;
            // A footprint can straddle two connected native segments without crossing a gap.
            var previous = segment.previous; var next = segment.next;
            return (previous != null && previous.parentPath == _curve && !previous.IsScalable && collider == previous.FloorCollider)
                || (next != null && next.parentPath == _curve && !next.IsScalable && collider == next.FloorCollider);
        }
        private bool Block(string why)
        {
            if (_notes.ShouldLog(why, Time.realtimeSinceStartup, out _)) Probe.Note($"WALK blocked {_name}: {why}");
            return false;
        }
        public void Fail(string why)
        {
            if (_failed) return;
            _failed = true;
            Probe.Note($"WALK stationary fallback {_name}: {why}");
        }
    }
}
