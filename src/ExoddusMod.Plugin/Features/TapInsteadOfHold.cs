using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// One tap does what used to need holding a key: Abe's held interactions and the tutorial and prompt windows.
    /// Each time the game's own timer is filled and the game finishes the action itself.
    /// Levers, the quick item wheel, confirmation windows and purchases are not touched.
    /// </summary>
    internal static class TapInsteadOfHold
    {
        private const string Feature = "TapInsteadOfHold";
        private const float LongerThanAnyHold = 1000f;
        private static readonly TapToComplete Windows = new TapToComplete();

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "ProcessHeldInteractions"),
                prefix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(BeforeHeldInteraction)));
            harmony.Patch(AccessTools.Method(typeof(global::TutorialScreen), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(BeforeTutorialUpdate)));
            harmony.Patch(AccessTools.Method(typeof(global::InGamePromptScreen), "OddUpdate"),
                prefix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(BeforePromptUpdate)));

            // The words follow: "hold ... to" becomes "press ... to" for what one press now does.
            harmony.Patch(AccessTools.Method(typeof(global::TutorialScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(Reword)));
            harmony.Patch(AccessTools.Method(typeof(global::InGamePromptScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(Reword)));
            harmony.Patch(AccessTools.Method(typeof(global::HelpTriggerScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(Reword)));
            harmony.Patch(AccessTools.Method(typeof(global::InteractScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(TapInsteadOfHold), nameof(Reword)));
        }

        private static void Reword(MonoBehaviour __instance) => Guard.Run(Feature, () => PromptWords.Keep(__instance));

        // The game only has an active held interaction once the key went down on something. It knows four kinds:
        // tying and pickpocketing a slig, untying and healing a Mudokon. It still checks that the key is down, then
        // adds this frame to the timer, so a filled timer completes on the very frame of the press.
        private static void BeforeHeldInteraction(global::Abe __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (Toggles.OneTap && (int)__instance.activeHoldInteraction != 0) __instance.interactHoldTimer = LongerThanAnyHold;
            });
        }

        // In both windows the game's timer is above zero exactly while the close key is held.
        private static void BeforeTutorialUpdate(global::TutorialScreen __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (Toggles.OneTap && Windows.ShouldComplete($"tutorial:{__instance.GetInstanceID()}", __instance.holdTimer > 0f, Time.frameCount))
                    __instance.holdTimer = LongerThanAnyHold;
            });
        }

        private static void BeforePromptUpdate(global::InGamePromptScreen __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (Toggles.OneTap && Windows.ShouldComplete($"prompt:{__instance.GetInstanceID()}", __instance.holdTimer > 0f, Time.frameCount))
                    __instance.holdTimer = LongerThanAnyHold;
            });
        }
    }
}
