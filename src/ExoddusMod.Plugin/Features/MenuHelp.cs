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
        internal const string ObjectName = "ExoddusModHelp";

        // Where the panels go, as fractions of the screen (left, bottom, right, top), in free space of that menu.
        // On the main menu the list is split into two columns under the entries; how high they may reach follows
        // from where the entries are (see MainMenuArranger). Widths are from the left edge of the entries.
        private const float MainMenuBottom = 0.008f;
        private const float ColumnWidth = 0.245f;
        private const float SecondColumn = 0.26f;
        private static readonly Vector4 PauseMenuArea = new Vector4(0.036f, 0.05f, 0.268f, 0.45f);

        // What each panel shows is remembered here, not read back: the game routes reading an on-screen text through
        // its translation table, which throws for a new text that has not been given any content yet.
        private sealed class Panel
        {
            public readonly List<TextMeshProUGUI> Outline = new List<TextMeshProUGUI>();   // black, underneath
            public readonly List<TextMeshProUGUI> Face = new List<TextMeshProUGUI>();      // coloured, on top
            public string Content;

            public bool Alive => Face.Count > 0 && Face[0] != null;
        }

        private const float OutlineWidth = 0.0017f;   // share of the screen height
        private const float Thickening = 0.0006f;     // the face is drawn twice, this far apart

        // Black copies shifted all around make the outline (TextMeshPro's own did not show with the game's font).
        private static readonly Vector2[] Around =
        {
            new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(0f, 1f),
            new Vector2(-0.7f, -0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, 0.7f),
        };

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
                var root = (int)__instance.mCurrentState == 0;
                var plan = root ? MainMenuArranger.Keep(__instance) : null;
                if (Lines == null || (root && plan == null)) return;   // the entries are not there yet
                var visible = HelpText.ShownInMenu(root, Toggles.Status());
                var left = plan?.Left ?? 0f;
                var top = plan?.HelpTop ?? 0f;
                var (first, second) = HelpText.Columns(Lines());
                Show(__instance, "left", new Vector4(left, MainMenuBottom, left + ColumnWidth, top),
                    HelpText.Render(HelpText.Title, first), visible);
                Show(__instance, "right",
                    new Vector4(left + SecondColumn, MainMenuBottom, left + SecondColumn + ColumnWidth, top),
                    HelpText.Render(" ", second), visible);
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
            if (!Panels.TryGetValue(key, out var panel) || !panel.Alive)
            {
                panel = Build(screen, area);
                if (panel == null) return;   // the menu's texts are not there yet: try again next frame
                Panels[key] = panel;
            }
            foreach (var layer in panel.Outline) Toggle(layer, visible);
            foreach (var layer in panel.Face) Toggle(layer, visible);
            if (visible)   // the room can change, with the resolution for example
            {
                foreach (var layer in panel.Outline) Fit(layer, area);
                foreach (var layer in panel.Face) Fit(layer, area);
            }
            if (visible && panel.Content != content)   // the switches change while the menu is open
            {
                var plain = HelpText.Plain(content);
                foreach (var layer in panel.Outline) layer.text = plain;
                foreach (var layer in panel.Face) layer.text = content;
                panel.Content = content;
            }
        }

        private static void Toggle(TextMeshProUGUI layer, bool visible)
        {
            if (layer.gameObject.activeSelf != visible) layer.gameObject.SetActive(visible);
        }

        private static void Fit(TextMeshProUGUI layer, Vector4 area)
        {
            var rect = layer.rectTransform;
            var low = new Vector2(area.x, area.y);
            var high = new Vector2(area.z, area.w);
            if (rect.anchorMin != low) rect.anchorMin = low;
            if (rect.anchorMax != high) rect.anchorMax = high;
        }

        private static Panel Build(Component screen, Vector4 area)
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

            var panel = new Panel();
            var width = Mathf.Max(1.2f, Screen.height * OutlineWidth);
            foreach (var direction in Around)
            {
                var copy = Create(screen, area, model, direction * width);
                copy.color = Color.black;
                panel.Outline.Add(copy);
            }
            panel.Face.Add(Create(screen, area, model, Vector2.zero));
            panel.Face.Add(Create(screen, area, model, new Vector2(Mathf.Max(0.5f, Screen.height * Thickening), 0f)));

            Probe.Note($"HELP shown on {screen.gameObject.name} with font {model.font.name}");
            return panel;
        }

        private static TextMeshProUGUI Create(Component screen, Vector4 area, TextMeshProUGUI model, Vector2 shift)
        {
            var panel = new GameObject(ObjectName);
            panel.layer = screen.gameObject.layer;
            var text = panel.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.SetParent(screen.transform, false);
            rect.anchorMin = new Vector2(area.x, area.y);
            rect.anchorMax = new Vector2(area.z, area.w);
            rect.offsetMin = shift;
            rect.offsetMax = shift;

            text.font = model.font;
            text.fontSharedMaterial = model.fontSharedMaterial;
            text.raycastTarget = false;
            text.richText = true;
            text.alignment = TextAlignmentOptions.BottomLeft;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;      // fits the free space at any resolution
            text.fontSizeMin = 8f;
            text.fontSizeMax = 22f;
            return text;
        }
    }
}
