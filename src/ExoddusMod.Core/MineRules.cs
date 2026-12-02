using System;

namespace ExoddusMod.Core
{
    public static class MineRules
    {
        public const float MinRadius = 0.5f;
        public const float MaxRadius = 1.5f;
        public const float ObjectMargin = 0.25f;   // the flying object has a size of its own

        public const float FlameReach = 0.6f;      // live flame particles must touch the body, not an emitter metres away

        public static bool FlamesReach(float distance) => distance >= 0f && distance <= FlameReach;

        public static bool IsLiveWorldFlame(bool playing, int particles, bool visible, bool attachedToCharacter)
            => playing && particles > 0 && visible && !attachedToCharacter;

        /// <summary>Is this the name of a flame (not of the mod's own copies, nor of putting one out)?</summary>
        public static bool IsFlameName(string name)
        {
            var low = name.ToLowerInvariant();
            if (low.Contains("exoddusmod") || low.Contains("extinguish") || low.Contains("foam") || low.Contains("firefly") || low.Contains("muzzle"))
                return false;
            return low.Contains("fire") || low.Contains("flame");
        }

        public const float OffTheFloor = 0.1f;     // the game's fire grid knows spots on the surface, not under it

        /// <summary>Where to ask the game's fire grid: on the floor under the mine, and a step around it.</summary>
        public static System.Collections.Generic.IReadOnlyList<System.Numerics.Vector3> FireSpots(System.Numerics.Vector3 floor)
        {
            var spots = new System.Collections.Generic.List<System.Numerics.Vector3>();
            foreach (var x in new[] { 0f, 0.9f, -0.9f })
                foreach (var z in new[] { 0f, 0.9f, -0.9f })
                    spots.Add(floor + new System.Numerics.Vector3(x, OffTheFloor, z));
            return spots;
        }

        /// <summary>A burning patch on the ground under or beside a mine sets it off, unless it is frozen.</summary>
        public static bool FireOnGroundSetsOff(bool onFire, bool frozen) => onFire && !frozen;

        public const float FoamSeconds = 6f;       // of extinguisher foam on a ground mine
        public const float FrozenSeconds = 30f;    // and it is inert for this long

        /// <summary>The longest distance a shot, rocket or flame can have flown in one frame and still be one flight.</summary>
        public const float LongestFlightPerFrame = 100f;

        /// <summary>
        /// Burning drops set a mine off: the sligs' and Abe's flames, and any other drop that is on fire. Water, foam and
        /// brew that is not alight do not.
        /// </summary>
        public static bool FlameSetsOffMines(string blobType, bool onFire = false)
            => onFire || blobType == "Fire" || blobType == "AbeFlameThrower";

        /// <summary>The game's kinds of mine: they are all explosives, and the mod finds them by these names.</summary>
        public static readonly System.Collections.Generic.HashSet<string> MineKinds =
            new System.Collections.Generic.HashSet<string> { "FlyingMine", "ProximityMine", "TimedMine", "ToggleMine" };

        public static bool IsOnTheGround(string kind) => kind != "FlyingMine";

        /// <summary>
        /// A smoke bomb that broke in the blast would have its smoke blown away. It bounces off instead and breaks
        /// wherever it lands, as it would anywhere.
        /// </summary>
        public static bool ReleasesSmoke(string item) => item == "SmokeScreen" || item == "SmokeScreenKnockout";

        /// <summary>
        /// Solid to the game's tests but not to the eye or to a throw: what hides characters from sight.
        /// </summary>
        public static bool IsNoWall(string name) => name.StartsWith("Vision Blocker", StringComparison.Ordinal);

        // A pending or switched-off mine is left alone (the game's own call also ignores a pending one).
        public static bool ShouldDetonate(bool enabled, bool detonationPending) => enabled && !detonationPending;

        /// <summary>How close a flight must pass to the mine's visual centre to count as a hit.</summary>
        public static float HitRadius(float modelRadius) => Math.Clamp(modelRadius, MinRadius, MaxRadius) + ObjectMargin;
    }
}
