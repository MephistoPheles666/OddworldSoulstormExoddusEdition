using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExoddusMod.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Shares out the main menu from where its entries really are: the game's "current level / total badges" block
    /// is moved above them, and the mod's help gets the room under them. The block is not part of the menu screen
    /// itself, so it is looked for among all texts shown, by standing under the entries.
    /// </summary>
    internal static class MainMenuArranger
    {
        private const float LookEvery = 0.4f;
        private const int LogAfter = 12;    // looks without finding the block

        internal readonly struct Plan
        {
            public readonly float Left;      // where the words of the entries begin, as a share of the width
            public readonly float HelpTop;   // the highest the help may reach, as a share of the height

            public Plan(float left, float helpTop)
            {
                Left = left;
                HelpTop = helpTop;
            }
        }

        private sealed class Moved
        {
            public TMP_Text Text;
            public Vector2 Offset;   // what the mod has added to its place
        }

        private sealed class Menu
        {
            public float NextLook;
            public int Looks;
            public Plan? Plan;
            public readonly List<Moved> Info = new List<Moved>();
            public string TitleNoted;
        }

        private static readonly Dictionary<int, Menu> Menus = new Dictionary<int, Menu>();

        /// <summary>Keeps the menu arranged; null until its entries have been seen.</summary>
        public static Plan? Keep(Component screen)
        {
            var id = screen.GetInstanceID();
            if (!Menus.TryGetValue(id, out var menu)) Menus[id] = menu = new Menu();

            // The block is put back in its place every frame: the game may lay it out again.
            foreach (var moved in menu.Info)
                if (moved.Text != null) Nudge(moved, Vector2.zero);

            if (Time.realtimeSinceStartup >= menu.NextLook)
            {
                menu.NextLook = Time.realtimeSinceStartup + LookEvery;
                Look(screen, menu);
            }
            return menu.Plan;
        }

        private static void Look(Component screen, Menu menu)
        {
            var entries = new List<float>();
            var left = 1f;
            foreach (var text in screen.GetComponentsInChildren<TextMeshProUGUI>())
            {
                if (!text.gameObject.name.StartsWith("MainMenuElement")) continue;
                if (!TryMeasure(text, out var middle, out var edges)) continue;
                entries.Add(middle.y);
                left = Mathf.Min(left, edges.x);
            }
            if (entries.Count < 3) return;

            menu.Info.RemoveAll(moved => moved.Text == null);
            if (menu.Info.Count < 2) FindInfo(menu, entries);

            float? stillBelow = null;
            if (menu.Info.Count >= 2)
            {
                // Move the block as one piece so that its middle comes to its new place.
                var heights = new List<float>();
                foreach (var moved in menu.Info)
                    if (TryMeasure(moved.Text, out var middle, out _)) heights.Add(middle.y);
                if (heights.Count > 0)
                {
                    var step = MenuLayout.InfoCentre(entries, TitleBottom(menu, entries)) - (heights.Max() + heights.Min()) / 2f;
                    if (Mathf.Abs(step) > 0.002f)
                        foreach (var moved in menu.Info) Raise(moved, step);
                }
            }
            else
            {
                menu.Looks++;
                var lowest = LowestUnderMenu(entries);
                stillBelow = lowest;
            }

            menu.Plan = new Plan(Mathf.Clamp(left, 0.02f, 0.4f), MenuLayout.HelpTop(entries, stillBelow));
        }

        private static IEnumerable<(TMP_Text Text, Vector2 Middle, Vector2 Edges)> TextsUnderMenu(List<float> entries)
        {
            foreach (var text in Object.FindObjectsOfType<TMP_Text>())
            {
                var name = text.gameObject.name;
                if (name == MenuHelp.ObjectName || name.StartsWith("MainMenuElement") || name.StartsWith("ExoddusMod"))
                    continue;
                if (!TryMeasure(text, out var middle, out var edges)) continue;
                if (MenuLayout.IsUnderMenu(middle.x, middle.y, entries)) yield return (text, middle, edges);
            }
        }

        // Known by name, wherever it stands: other texts can be under the menu for a moment, the loading screen's
        // for example, and must not be taken along.
        private static void FindInfo(Menu menu, List<float> entries)
        {
            var found = new List<(TMP_Text Text, Vector2 Middle, Vector2 Edges)>();
            foreach (var text in Object.FindObjectsOfType<TMP_Text>())
            {
                var parent = text.transform.parent;
                if (parent == null || !MenuLayout.IsLevelInfo(parent.name, text.gameObject.name)) continue;
                if (TryMeasure(text, out var middle, out var edges)) found.Add((text, middle, edges));
            }

            if (found.Count >= 2)
            {
                menu.Info.Clear();
                foreach (var item in found) menu.Info.Add(new Moved { Text = item.Text });
                Probe.Note("HELP level info found: " + Describe(found));
            }
            else if (menu.Looks == LogAfter)
            {
                var under = TextsUnderMenu(entries).ToList();
                Probe.Note($"HELP level info not found; texts under the menu: {Describe(under)}");
            }
        }

        // The title is a picture above the entries, on their side of the screen. Of the wide pictures there, the one
        // whose lower edge is a believable distance above the first entry, taking the lowest.
        private static float? TitleBottom(Menu menu, List<float> entries)
        {
            float? bottom = null;
            var name = "";
            var corners = new Il2CppStructArray<Vector3>(4);
            foreach (var picture in Object.FindObjectsOfType<Image>())
            {
                var canvas = picture.GetComponentInParent<Canvas>();
                if (canvas == null || !picture.enabled || picture.sprite == null) continue;
                var camera = CameraOf(canvas);
                picture.rectTransform.GetWorldCorners(corners);
                var low = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                var high = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                var width = (high.x - low.x) / Screen.width;
                var middle = (high.x + low.x) / 2f / Screen.width;
                var edge = low.y / Screen.height;
                if (width < 0.12f || width > 0.6f || middle > 0.45f || !MenuLayout.CanBeTitle(edge, entries)) continue;
                if (bottom != null && edge >= bottom.Value) continue;
                bottom = edge;
                name = picture.gameObject.name + "/" + picture.sprite.name;
            }

            var noted = bottom == null ? "not found" : string.Format(CultureInfo.InvariantCulture, "{0} ends at {1:F3}", name, bottom.Value);
            if (menu.TitleNoted != noted)
            {
                menu.TitleNoted = noted;
                Probe.Note($"HELP title picture: {noted}");
            }
            return bottom;
        }

        private static float? LowestUnderMenu(List<float> entries)
        {
            var found = TextsUnderMenu(entries).Select(item => item.Edges.y).ToList();
            return found.Count == 0 ? (float?)null : found.Min();
        }

        private static string Describe(IEnumerable<(TMP_Text Text, Vector2 Middle, Vector2 Edges)> found)
            => string.Join(" ", found.Select(item => string.Format(CultureInfo.InvariantCulture, "{0}/{1}({2:F3},{3:F3})",
                item.Text.transform.parent == null ? "" : item.Text.transform.parent.name, item.Text.gameObject.name,
                item.Middle.x, item.Middle.y)));

        // Where the letters are, not where their box is (it can be much wider than the words): the middle, and the
        // left and lower edge, as shares of the screen.
        private static bool TryMeasure(TMP_Text text, out Vector2 middle, out Vector2 edges)
        {
            middle = edges = default;
            var item = text.rectTransform;
            var canvas = text.GetComponentInParent<Canvas>();
            if (item == null || canvas == null) return false;
            var bounds = text.textBounds;
            if (bounds.size.x <= 0f || bounds.size.x > 100000f) return false;   // nothing written (yet)

            var camera = CameraOf(canvas);
            var centre = RectTransformUtility.WorldToScreenPoint(camera, item.TransformPoint(bounds.center));
            var corner = RectTransformUtility.WorldToScreenPoint(camera, item.TransformPoint(bounds.min));
            middle = new Vector2(centre.x / Screen.width, centre.y / Screen.height);
            edges = new Vector2(corner.x / Screen.width, corner.y / Screen.height);
            return true;
        }

        private static Camera CameraOf(Canvas canvas)
            => canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        // Lifts a text by a share of the screen height, whatever units its parent works in.
        private static void Raise(Moved moved, float share)
        {
            var item = moved.Text.rectTransform;
            var parent = item.parent == null ? null : item.parent.TryCast<RectTransform>();
            var canvas = moved.Text.GetComponentInParent<Canvas>();
            if (parent == null || canvas == null) return;

            var camera = CameraOf(canvas);
            var from = RectTransformUtility.WorldToScreenPoint(camera, item.position);
            var to = from + new Vector2(0f, share * Screen.height);
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, from, camera, out var a)
                && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, to, camera, out var b))
                Nudge(moved, b - a);
        }

        // Keeps the text at "its own place plus the offset": the own place is whatever the game last gave it.
        private static readonly Dictionary<int, Vector2> Written = new Dictionary<int, Vector2>();

        private static void Nudge(Moved moved, Vector2 more)
        {
            var item = moved.Text.rectTransform;
            var id = item.GetInstanceID();
            var ours = Written.TryGetValue(id, out var last) && (item.anchoredPosition - last).sqrMagnitude < 0.01f;
            var home = ours ? item.anchoredPosition - moved.Offset : item.anchoredPosition;
            moved.Offset += more;
            var wanted = home + moved.Offset;
            if (item.anchoredPosition != wanted) item.anchoredPosition = wanted;
            Written[id] = wanted;
        }
    }
}
