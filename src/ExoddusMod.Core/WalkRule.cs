namespace ExoddusMod.Core
{
    /// <summary>Which of the game's slig states carry it along its platform.</summary>
    public static class WalkRule
    {
        // Turning, including the turn out of a skid, is left alone.
        public static bool IsWalking(string state)
            => state == "Movement" || (state.StartsWith("Skid") && !state.Contains("Turn"));
    }
}
