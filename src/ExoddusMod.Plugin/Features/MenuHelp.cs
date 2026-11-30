using System.Collections.Generic;
using ExoddusMod.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Shows the mod's controls on the main menu and the pause menu, in the menu's own font. The text is a child of
    /// the game's screen, so it appears and disappears with it; it is hidden while a submenu (settings, credits,
    /// controls) is open.
    /// </summary>
    internal static class MenuHelp
    {
        private const string Feature = "MenuHelp";
        private const string ObjectName = "ExoddusModHelp";

        // Where each panel goes, as fractions of the screen (left, bottom, right, top), in free space of that menu.
        private static readonly Vector4 MainMenuArea = new Vector4(0.093f, 0.008f, 0.52f, 0.135f);
        private static readonly Vector4 PauseMenuArea = new Vector4(0.036f, 0.07f, 0.268f, 0.44f);

        private static readonly Dictionary<int, GameObject> Panels = new Dictionary<int, GameObject>();
        private static string _text = "";

        public static string Text
        {
            set => _text = value;
        }

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::Soulstorm.UI.MainMenuScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(MenuHelp), nameof(AfterMainMenu)));
            harmony.Patch(AccessTools.Method(typeof(global::PauseMenuScreen), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(MenuHelp), nameof(AfterPauseMenu)));
        }

        private static void AfterMainMenu(global::Soulstorm.UI.MainMenuScreen __instance)
        {
            // State 0 is the list of main menu entries; anything else is a submenu.
            Guard.Run(Feature, () => Show(__instance, MainMenuArea, (int)__instance.mCurrentState == 0));
        }

        private static void AfterPauseMenu(global::PauseMenuScreen __instance)
        {
            Guard.Run(Feature, () => Show(__instance, PauseMenuArea, (int)__instance.m_CurrentState == 0));
        }

        private static void Show(Component screen, Vector4 area, bool visible)
        {
            var id = screen.GetInstanceID();
            if (!Panels.TryGetValue(id, out var panel) || panel == null)
            {
                panel = Create(screen, area);
                if (panel == null) return;   // the menu's texts are not there yet: try again next frame
                Panels[id] = panel;
            }
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }

        private static GameObject Create(Component screen, Vector4 area)
        {
            var model = screen.GetComponentInChildren<TextMeshProUGUI>();
            if (model == null || model.font == null) return null;

            var panel = new GameObject(ObjectName);
            panel.layer = screen.gameObject.layer;
            var text = panel.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = new Vector2(area.x, area.y);
            rect.anchorMax = new Vector2(area.z, area.w);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            text.font = model.font;
            text.fontSharedMaterial = model.fontSharedMaterial;
            text.raycastTarget = false;
            text.richText = true;
            text.alignment = TextAlignmentOptions.BottomLeft;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;      // fits the free space at any resolution
            text.fontSizeMin = 8f;
            text.fontSizeMax = 26f;
            text.text = _text;

            Probe.Note($"HELP shown on {screen.gameObject.name} with font {model.font.name}");
            return panel;
        }
    }
}
