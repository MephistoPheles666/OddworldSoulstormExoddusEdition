using System.Collections.Generic;
using ExoddusMod.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// While the player uses the keyboard, the button icons in the game's texts show the bound keys. Every such text
    /// goes through one routine of the game, which only ever picks Xbox or PlayStation icons. With a controller in
    /// use the game's routine runs untouched.
    /// </summary>
    internal static class KeyboardPromptIcons
    {
        private const string Feature = "KeyboardPrompts";

        // The tagged text as the game last handed it over, per on-screen text: once the keys are written in, the
        // tags are gone, and the keyboard picture needs them to follow a rebinding.
        private static readonly Dictionary<int, string> Originals = new Dictionary<int, string>();

        internal static bool Installed { get; private set; }

        internal static string OriginalOf(TMP_Text text)
            => Originals.TryGetValue(text.GetInstanceID(), out var original) ? original : null;

        // Each binding and each unreadable icon is written to the log once.
        private static readonly HashSet<string> Noted = new HashSet<string>();

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::PlatformSpriteSwapper), "SwapControls",
                    new[] { typeof(TMP_Text), typeof(bool), typeof(global::PlatformSpriteSwapper.PlatformSpriteSet) }),
                prefix: new HarmonyMethod(typeof(KeyboardPromptIcons), nameof(BeforeSwap)));
            harmony.Patch(AccessTools.Method(typeof(global::Soulstorm.UI.MainMenuScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(KeyboardPromptIcons), nameof(AfterMainMenu)));
            Installed = true;
        }

        // The icon beside the chosen main menu entry is a picture of its own, not part of any text.
        private static void AfterMainMenu(global::Soulstorm.UI.MainMenuScreen __instance)
        {
            Guard.Run(Feature, () =>
            {
                var cursor = __instance.m_Cursor;
                if (cursor == null) return;
                foreach (var image in cursor.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    KeyOverIcon.Show(image, "Face_Down", menu: true);
            });
        }

        // Returns false (the game's icon swap is skipped) only when every icon in the text got its key.
        private static bool BeforeSwap(TMP_Text text)
        {
            var runTheGames = true;
            Guard.Run(Feature, () =>
            {
                if (text == null) return;
                var original = text.text;
                if (original == null || !KeyboardPrompts.HasIcons(original)) return;
                Originals[text.GetInstanceID()] = original;
                if (!global::OddInput.isUsingKeyboard) return;

                var swapped = KeyboardPrompts.Replace(original, InMenu(text.transform), KeyFor);
                if (swapped.Text != original) text.text = swapped.Text;
                foreach (var icon in swapped.Missing)
                    NoteOnce($"PROMPT no key found for icon {icon}: the controller icon stays");
                runTheGames = swapped.Missing.Count > 0;   // it turns what is left into controller icons
            });
            return runTheGames;
        }

        internal static string KeyFor(string category, string action)
        {
            var key = global::OddInput.GetKeyboardButtonNameForAction(category, action);
            if (string.IsNullOrEmpty(key) || key == "BAD_KEY") key = MouseButtonFor(action) ?? key;
            NoteOnce($"PROMPT binding {category}/{action} = {key ?? "(none)"}");
            return key;
        }

        // The game's routine reads the keyboard's bindings only; throwing and aiming sit on the mouse.
        private static string MouseButtonFor(string action)
        {
            var player = Rewired.ReInput.players.GetPlayer(0);
            if (player == null) return null;

            var maps = new Il2CppSystem.Collections.Generic.List<Rewired.ControllerMap>();
            player.controllers.maps.GetAllMaps(maps);
            for (var i = 0; i < maps.Count; i++)
            {
                if (maps[i].controllerType != Rewired.ControllerType.Mouse) continue;
                var bindings = maps[i].GetElementMaps();
                for (var j = 0; j < bindings.Length; j++)
                {
                    var binding = bindings[j];
                    if (!binding.enabled) continue;
                    var bound = Rewired.ReInput.mapping.GetAction(binding.actionId);
                    if (bound != null && bound.name == action) return binding.elementIdentifierName;
                }
            }
            return null;
        }

        // The in-game help and the loading screen speak of what the character does; any other screen is a menu.
        // Walked by hand, because texts are often set while their screen is still inactive.
        internal static bool InMenu(Transform item)
        {
            for (var at = item; at != null; at = at.parent)
            {
                if (at.GetComponent<global::InteractScreen>() != null
                    || at.GetComponent<global::HelpTriggerScreen>() != null
                    || at.GetComponent<global::TutorialScreen>() != null
                    || at.GetComponent<global::InGamePromptScreen>() != null
                    || at.GetComponent<global::LoadingScreen>() != null
                    || at.GetComponent<global::ControlsDiagram>() != null)
                    return false;
            }
            return true;
        }

        internal static void NoteOnce(string line)
        {
            if (Noted.Add(line)) Probe.Note(line);
        }
    }
}
