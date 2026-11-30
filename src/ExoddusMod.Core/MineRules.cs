using System;

namespace ExoddusMod.Core
{
    public static class MineRules
    {
        public const float MinRadius = 0.5f;
        public const float MaxRadius = 1.5f;
        public const float ObjectMargin = 0.25f;   // the flying object has a size of its own

        // A pending or switched-off mine is left alone (the game's own call also ignores a pending one).
        public static bool ShouldDetonate(bool enabled, bool detonationPending) => enabled && !detonationPending;

        /// <summary>How close a flight must pass to the mine's visual centre to count as a hit.</summary>
        public static float HitRadius(float modelRadius) => Math.Clamp(modelRadius, MinRadius, MaxRadius) + ObjectMargin;
    }
}
