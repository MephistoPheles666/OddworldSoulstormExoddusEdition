namespace ExoddusMod.Core
{
    public static class MineRules
    {
        // The game's chain-explosion call restarts its fuse every time, so a pending mine must be left alone.
        public static bool ShouldDetonate(bool enabled, bool detonationPending) => enabled && !detonationPending;
    }
}
