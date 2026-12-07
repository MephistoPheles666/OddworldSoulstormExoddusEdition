using System;
namespace ExoddusMod.Core
{
    public static class PlatformWalk
    {
        public const float Step = 0.35f;
        public const float MinimumSpan = 3f;
        public const float MaximumMove = 1.5f;
        public static bool Qualifies(float behind, float ahead)
            => float.IsFinite(behind) && float.IsFinite(ahead) && behind >= 0f && ahead >= 0f
                && behind + ahead >= MinimumSpan;
        public static bool Inside(float t, float minimum, float maximum)
            => float.IsFinite(t) && float.IsFinite(minimum) && float.IsFinite(maximum)
                && minimum <= maximum && t >= minimum && t <= maximum;
        public static bool Supported(bool verifiedSupport, bool dynamicFloor, float heightError, float normalUp)
            => verifiedSupport && !dynamicFloor && float.IsFinite(heightError) && float.IsFinite(normalUp)
                && Math.Abs(heightError) <= 0.22f && normalUp >= 0.8661f;
        // A native-owned floor can have both pair and layer collision disabled.
        // Only active native path locking replaces those collisions; unrelated floors still need both enabled.
        public static bool CollisionSupport(bool ownFloor, bool layerIgnored, bool pairIgnored, bool nativePathLock)
            => (ownFloor && nativePathLock) || (!layerIgnored && !pairIgnored);
        // A lift carries its path straight up and down: the path's own parameter, and so the surveyed range, still
        // holds. Anything sliding sideways, turning or resizing is another matter.
        public static bool SamePlatform(float movedX, float movedY, float movedZ, float turned, float resized)
            => float.IsFinite(movedY) && Math.Abs(movedX) < 0.005f && Math.Abs(movedZ) < 0.005f
                && turned < 0.1f && resized < 0.001f;
        public static int Samples(float distance)
            => !float.IsFinite(distance) || distance < 0f || distance > MaximumMove ? 0
                : Math.Max(1, (int)Math.Ceiling(distance / (Step * 0.5f)));
        public static bool NativeLocomotion(bool enabled, bool surveyed, bool possessed, bool aiming)
            => enabled && surveyed && possessed && !aiming;
    }

    /// <summary>A bounded, incremental survey. Never skips a failed point to reach another island.</summary>
    public sealed class PlatformSurvey
    {
        private readonly int _limit;
        private int _ahead = 1, _behind = 1;
        private bool _origin, _forward = true, _aheadDone, _behindDone;
        public PlatformSurvey(float reach) { _limit = (int)Math.Floor(Math.Clamp(float.IsFinite(reach) ? reach : 40f, 4f, 100f) / PlatformWalk.Step); }
        public bool Complete { get; private set; }
        public float Ahead { get; private set; }
        public float Behind { get; private set; }
        public bool Walkable => Complete && _origin && PlatformWalk.Qualifies(Behind, Ahead);
        public float NextOffset => !_origin ? 0f : _forward ? _ahead * PlatformWalk.Step : -_behind * PlatformWalk.Step;
        public void Observe(bool supported)
        {
            if (Complete) return;
            if (!_origin)
            {
                _origin = supported;
                if (!supported) Complete = true;
                return;
            }
            if (_forward)
            {
                if (supported) Ahead = _ahead * PlatformWalk.Step;
                _aheadDone = !supported || _ahead >= _limit; _ahead++;
            }
            else
            {
                if (supported) Behind = _behind * PlatformWalk.Step;
                _behindDone = !supported || _behind >= _limit; _behind++;
            }
            Complete = _aheadDone && _behindDone;
            _forward = !_aheadDone && (_behindDone || !_forward);
        }
    }
}
