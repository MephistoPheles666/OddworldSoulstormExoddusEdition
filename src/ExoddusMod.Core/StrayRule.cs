namespace ExoddusMod.Core
{
    /// <summary>When a distant slig has to be put back on its spot.</summary>
    public static class StrayRule
    {
        // Turning and aiming shift a slig by about one unit on their own.
        public const float Limit = 2.5f;

        // Never while turning: putting it back also recalculates which way it faces, which would undo the turn.
        public static bool ShouldPullBack(float strayed, bool turning) => !turning && strayed > Limit;
    }
}
