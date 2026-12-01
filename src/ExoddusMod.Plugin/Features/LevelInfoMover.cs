using System.Collections.Generic;
using System.Globalization;
using ExoddusMod.Core;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Moves the main menu's "current level / total badges" texts up, between the title and the entries, out of the
    /// way of the mod's help. The game gives no handle on that block, so its texts are known by where they stand;
    /// that is looked at only once the menu has finished sliding in.
    /// </summary>
    internal static class LevelInfoMover
    {
        private const float SettleTime = 1.5f;     // seconds of the menu standing still before looking
        private const float LookAgain = 0.5f;
        private const int Expected = 4;            // two captions and their two values
        private const int Tries = 8;

        private sealed class Menu
        {
            public float LookAt;
            public int Looked;
            public List<(RectTransform Item, Vector2 Home, Vector2 Up)> Moved;
        }

        private static readonly Dictionary<int, Menu> Menus = new Dictionary<int, Menu>();

        public static void Keep(Component screen)
        {
            var id = screen.GetInstanceID();
            if (!Menus.TryGetValue(id, out var menu))
                Menus[id] = menu = new Menu { LookAt = Time.realtimeSinceStartup + SettleTime };

            if (menu.Moved == null)
            {
                if (menu.Looked >= Tries || Time.realtimeSinceStartup < menu.LookAt) return;
                menu.LookAt = Time.realtimeSinceStartup + LookAgain;
                menu.Looked++;
                Find(screen, menu);
                return;
            }

            // Re-applied every frame: the menu may lay itself out again.
            foreach (var (item, home, up) in menu.Moved)
                if (item != null && item.anchoredPosition != home + up)
                    item.anchoredPosition = home + up;
        }

        private static void Find(Component screen, Menu menu)
        {
            var found = new List<(RectTransform, Vector2, Vector2)>();
            var seen = new List<string>();
            foreach (var text in screen.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if (text.gameObject.name == MenuHelp.ObjectName) continue;
                var item = text.rectTransform;
                var parent = item.parent == null ? null : item.parent.TryCast<RectTransform>();
                var canvas = text.canvas;
                if (parent == null || canvas == null) continue;
                var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

                // Where the letters are, not where their box is: the box can be much wider than the words.
                var middle = RectTransformUtility.WorldToScreenPoint(camera, item.TransformPoint(text.textBounds.center));
                var x = middle.x / Screen.width;
                var y = middle.y / Screen.height;
                seen.Add(string.Format(CultureInfo.InvariantCulture, "{0}({1:F3},{2:F3})", text.gameObject.name, x, y));
                if (!MenuLayout.IsLevelInfo(x, y)) continue;

                var raised = middle + new Vector2(0f, MenuLayout.LevelInfoLift * Screen.height);
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, middle, camera, out var from)
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, raised, camera, out var to))
                    found.Add((item, item.anchoredPosition, to - from));
            }

            // All four, or after the last try whatever there is.
            if (found.Count != Expected && menu.Looked < Tries) return;
            if (found.Count <= Expected) menu.Moved = found;
            Probe.Note($"HELP level info: moved {(menu.Moved == null ? 0 : menu.Moved.Count)} of {found.Count} found; texts: {string.Join(" ", seen)}");
        }
    }
}
