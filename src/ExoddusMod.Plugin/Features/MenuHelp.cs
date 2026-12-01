using System;
using System.Collections.Generic;
using ExoddusMod.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Shows the mod's controls and the state of its switches on the main menu and the pause menu, in the menu's own
    /// font. The text is a child of the game's screen, so it appears and disappears with it; it is hidden while a
    /// submenu (settings, credits, controls) is open.
    /// </summary>
    internal static class MenuHelp
    {
        private const string Feature = "MenuHelp";
        private const string ObjectName = "ExoddusModHelp";

        // Where the panels go, as fractions of the screen (left, bottom, right, top), in free space of that menu.
        // The main menu has only a low strip under its entries, so the list is split into two columns there.
        private static readonly Vector4 MainMenuLeft = new Vector4(0.093f, 0.006f, 0.335f, 0.138f);
        private static readonly Vector4 MainMenuRight = new Vector4(0.35f, 0.006f, 0.6f, 0.138f);
        private static readonly Vector4 PauseMenuArea = new Vector4(0.036f, 0.05f, 0.268f, 0.45f);

        // What each panel shows is remembered here. It must never be read back from the panel: the game routes
        // reading any on-screen text through its translation table, which throws for a text that has no entry.
        private sealed class Panel
        {
            public TextMeshProUGUI Text;
            public string Content;
        }

        private static readonly Dictionary<string, Panel> Panels = new Dictionary<string, Panel>();

        /// <summary>The list as it is right now; set by the plugin, which knows which features run.</summary>
        public static Func<IReadOnlyList<HelpLine>> Lines;

        /// <summary>The menu's font, once a menu has been shown.</summary>
        public static TMP_FontAsset Font { get; private set; }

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
            Guard.Run(Feature, () =>
            {
                if (Lines == null) return;
                var visible = HelpText.ShownInMenu((int)__instance.mCurrentState == 0, Toggles.Status());
                var (first, second) = HelpText.Columns(Lines());
                Show(__instance, "left", MainMenuLeft, HelpText.Render(HelpText.Title, first), visible);
                Show(__instance, "right", MainMenuRight, HelpText.Render(" ", second), visible);
            });
        }

        private static void AfterPauseMenu(global::PauseMenuScreen __instance)
        {
            Guard.Run(Feature, () =>
            {
                if (Lines == null) return;
                Show(__instance, "pause", PauseMenuArea, HelpText.Render(HelpText.Title, Lines()),
                    HelpText.ShownInMenu((int)__instance.m_CurrentState == 0, Toggles.Status()));
            });
        }

        private static void Show(Component screen, string which, Vector4 area, string content, bool visible)
        {
            var key = $"{screen.GetInstanceID()}:{which}";
            if (!Panels.TryGetValue(key, out var panel) || panel.Text == null)
            {
                var text = Create(screen, area);
                if (text == null) return;   // the menu's texts are not there yet: try again next frame
                Panels[key] = panel = new Panel { Text = text };
            }
            var item = panel.Text.gameObject;
            if (item.activeSelf != visible) item.SetActive(visible);
            if (visible && panel.Content != content)   // the switches change while the menu is open
            {
                panel.Text.text = content;
                panel.Content = content;
            }
        }

        private static TextMeshProUGUI Create(Component screen, Vector4 area)
        {
            TextMeshProUGUI model = null;
            foreach (var candidate in screen.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if (candidate.gameObject.name == ObjectName) continue;   // not one of our own
                model = candidate;
                break;
            }
            if (model == null || model.font == null) return null;
            Font = model.font;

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

            Probe.Note($"HELP shown on {screen.gameObject.name} with font {model.font.name}");
            return text;
        }
    }
}
