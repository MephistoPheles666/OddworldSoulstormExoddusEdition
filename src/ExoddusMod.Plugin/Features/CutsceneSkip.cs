using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Only opens the game's own gate. Input, on-screen prompt, hold bar and the skip itself stay the game's,
    /// so the scene is wrapped up the same way as any skip the game allows.
    /// The gate is held shut for a scene that begins while Space is still held from the previous one.
    /// </summary>
    internal static class CutsceneSkip
    {
        private const string Feature = "SkipAnyCutscene";
        private const string MovieScene = "movie";
        private static readonly SkipLatch Latch = new SkipLatch();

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
                if (!Toggles.SkipAny) return;   // F3 off: the game decides what can be skipped

                var scene = $"cutscene:{__instance.GetInstanceID()}";
                if (!SkipRules.ShouldOpenCutscene(__instance.started, __instance.ending, __instance.skipped))
                {
                    Latch.Forget(scene);
                    return;
                }

                // Also closes scenes the game itself allows, until the key is released.
                if (!Latch.MayOpen(scene, Input.GetKey(KeyCode.Space)))
                {
                    __instance.allowSkip = false;
                    return;
                }

                if (!__instance.allowSkip)
                {
                    __instance.allowSkip = true;
                    Probe.Note($"SKIP opened {__instance.gameObject.name} (skipMode={__instance.skipMode}, watched={__instance.alreadyWatched}, keepsInput={__instance.SkipInputChange})");
                }

                // One tap runs the game's own skip. SkipInputChange: the cutscene leaves the player's controls as they are.
                if (!SkipRules.TapSkips(true, Input.GetKeyDown(KeyCode.Space), __instance.SkipInputChange, Time.timeScale <= 0f))
                    return;
                Latch.BlockAllUntilRelease();
                Probe.Note($"SKIP tap {__instance.gameObject.name}");
                __instance.ExternalSkipCutscene();
            });
        }

        private static void BeforeMovieUpdate(global::Movie __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (!Toggles.SkipAny) return;

                // One player object shows every movie: a movie ends when it stops playing.
                if (!SkipRules.ShouldOpenMovie(__instance.mPrepared, __instance.mPlaying))
                {
                    Latch.Forget(MovieScene);
                    return;
                }

                if (!Latch.MayOpen(MovieScene, Input.GetKey(KeyCode.Space)))
                {
                    __instance.mSkippable = false;
                    return;
                }

                if (!__instance.mSkippable)
                {
                    __instance.mSkippable = true;
                    Probe.Note($"SKIP opened movie {__instance.m_eMovie} (gameAllowed={__instance.mWillBeSkippable})");
                }

                if (!SkipRules.TapSkips(true, Input.GetKeyDown(KeyCode.Space), false, __instance.mPaused)) return;
                Latch.BlockAllUntilRelease();
                Probe.Note($"SKIP tap movie {__instance.m_eMovie}");
                __instance.Stop();   // what the game itself calls when its hold bar fills
            });
        }
    }
}
