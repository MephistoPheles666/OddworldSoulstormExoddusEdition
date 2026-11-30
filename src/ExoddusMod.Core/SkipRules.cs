namespace ExoddusMod.Core
{
    /// <summary>When the mod may tell the game "this scene is skippable".</summary>
    public static class SkipRules
    {
        // "ending" and "skipped" are respected: the game closes skipping near the end, and one scene is skipped once.
        public static bool ShouldOpenCutscene(bool started, bool ending, bool skipped) => started && !ending && !skipped;

        public static bool ShouldOpenMovie(bool prepared, bool playing) => prepared && playing;

        /// <summary>
        /// One tap skips an open scene, except where the player still controls the character (the key is then a
        /// game key, and only the game's own hold-to-skip applies) or while the game is paused.
        /// </summary>
        public static bool TapSkips(bool open, bool tapped, bool playerKeepsControl, bool paused)
            => open && tapped && !playerKeepsControl && !paused;
    }
}
