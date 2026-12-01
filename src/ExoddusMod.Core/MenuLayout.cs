namespace ExoddusMod.Core
{
    /// <summary>
    /// The main menu's "current level / total badges" block sits where the mod's help needs room, so it is moved up
    /// between the title and the entries. Places are shares of the screen, from the left and from the bottom.
    /// </summary>
    public static class MenuLayout
    {
        public const float LevelInfoLift = 0.485f;

        public static bool IsLevelInfo(float x, float y) => x > 0.06f && x < 0.27f && y > 0.13f && y < 0.215f;
    }
}
