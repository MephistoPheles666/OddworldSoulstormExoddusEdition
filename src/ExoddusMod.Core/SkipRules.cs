namespace ExoddusMod.Core
{
    /// <summary>When the mod may tell the game "this scene is skippable".</summary>
    public static class SkipRules
    {
        // "ending" and "skipped" are respected: the game closes skipping near the end, and one scene is skipped once.
        public static bool ShouldOpenCutscene(bool started, bool ending, bool skipped) => started && !ending && !skipped;

        public static bool ShouldOpenMovie(bool prepared, bool playing) => prepared && playing;
    }
}
