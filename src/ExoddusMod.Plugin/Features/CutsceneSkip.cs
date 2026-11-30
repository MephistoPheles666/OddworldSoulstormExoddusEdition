using ExoddusMod.Core;
using HarmonyLib;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Only opens the game's own gate. Input, on-screen prompt, hold bar and the skip itself stay the game's,
    /// so the scene is wrapped up the same way as any skip the game allows.
    /// </summary>
    internal static class CutsceneSkip
    {
        private const string Feature = "SkipAnyCutscene";

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::CutsceneHandler), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(CutsceneSkip), nameof(BeforeCutsceneUpdate)));
            harmony.Patch(AccessTools.Method(typeof(global::Movie), "Update"),
                prefix: new HarmonyMethod(typeof(CutsceneSkip), nameof(BeforeMovieUpdate)));
        }

        private static void BeforeCutsceneUpdate(global::CutsceneHandler __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (__instance.allowSkip) return;
                if (!SkipRules.ShouldOpenCutscene(__instance.started, __instance.ending, __instance.skipped)) return;
                __instance.allowSkip = true;
                Probe.Note($"SKIP opened {__instance.gameObject.name} (skipMode={__instance.skipMode}, watched={__instance.alreadyWatched})");
            });
        }

        private static void BeforeMovieUpdate(global::Movie __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (__instance.mSkippable) return;
                if (!SkipRules.ShouldOpenMovie(__instance.mPrepared, __instance.mPlaying)) return;
                __instance.mSkippable = true;
                Probe.Note($"SKIP opened movie {__instance.m_eMovie} (gameAllowed={__instance.mWillBeSkippable})");
            });
        }
    }
}
