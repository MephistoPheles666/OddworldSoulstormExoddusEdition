using System;

namespace ExoddusMod.Core
{
    public static class MineRules
    {
        public const float MinRadius = 0.5f;
        public const float MaxRadius = 1.5f;
        public const float ObjectMargin = 0.25f;   // the flying object has a size of its own

        // The game's chain-explosion call restarts its fuse every time, so a pending mine must be left alone.
        public static bool ShouldDetonate(bool enabled, bool detonationPending) => enabled && !detonationPending;

        /// <summary>How close a flight must pass to the mine's visual centre to count as a hit.</summary>
        public static float HitRadius(float modelRadius) => Math.Clamp(modelRadius, MinRadius, MaxRadius) + ObjectMargin;
    }
}
