#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ExoddusMod.Core
{
    public readonly record struct PromptText(string Text, IReadOnlyList<string> Missing);

    /// <summary>
    /// The game writes button icons into its texts as sprite tags naming a controller button. For a keyboard player
    /// each tag becomes the name of the key bound to what that button does. Which button does what is taken from
    /// the game's own keyboard routine, which the shipped game never calls.
    /// </summary>
    public static class KeyboardPrompts
    {
        private const string Gameplay = "Gameplay";
        private const string Menu = "Menu";

        private static readonly Regex Icon = new Regex("<sprite=\"InputButton\" name=\"(\\w+)\">");

        private sealed record Button(string[] Actions, string? MenuAction = null, string? FixedKey = null);

        // Gamespeak is not among the rebindable actions: the game reads the number keys for it directly.
        private static readonly string[] SligGamespeakKeys = { "1", "2", "3", "4" };

        private static readonly Dictionary<string, Button> Buttons = new Dictionary<string, Button>
        {
            ["Face_Down"] = new(new[] { "Jump" }, "Menu Select"),
            ["Face_Left"] = new(new[] { "Interact" }),
            ["Face_Right"] = new(new[] { "Crouch" }, "Menu Back"),
            ["Face_Up"] = new(new[] { "Inventory" }),
            ["DPad_Up"] = new(new[] { "Gamespeak 1" }, "Menu Up", "1"),
            ["DPad_Down"] = new(new[] { "Gamespeak 2" }, "Menu Down", "2"),
            ["DPad_Left"] = new(new[] { "Gamespeak 3" }, "Menu Left", "3"),
            ["DPad_Right"] = new(new[] { "Gamespeak 4" }, "Menu Right", "3"),
            ["L1"] = new(new[] { "Sneak" }),
            ["R1"] = new(new[] { "Run" }),
            ["L2"] = new(new[] { "Chant" }),
            ["R2"] = new(new[] { "Throw" }),
            ["R3"] = new(new[] { "Item Toggle" }),
            ["Start"] = new(new[] { "Pause" }),
            ["LeftStick"] = new(new[] { "Move Up", "Move Left", "Move Down", "Move Right" }),
            ["RightStick"] = new(new[] { "Aim" }),
        };

        public static bool HasIcons(string text) => Icon.IsMatch(text);

        private static readonly Regex AnyTag = new Regex("<[^>]*>");

        /// <summary>The text is one icon and nothing else: the game draws such an icon inside a ring or a box.</summary>
        public static bool StandsAlone(string text)
            => Icon.Matches(text).Count == 1 && AnyTag.Replace(text, "").Trim().Length == 0;

        /// <summary>A key's name where room is short.</summary>
        public static string Short(string key) => key switch
        {
            "LEFT SHIFT" => "SHIFT",
            "LEFT CONTROL" => "CTRL",
            "LEFT ALT" => "ALT",
            "RIGHT SHIFT" => "R SHIFT",
            "RIGHT CONTROL" => "R CTRL",
            "RETURN" => "ENTER",
            "BACKSPACE" => "BKSP",
            _ => key,
        };

        /// <summary>
        /// Letter size, as a share of the icon's own size, for a name of this many letters written where the icon
        /// was: a single letter is about as big as the icon's, a long name shrinks to stay inside the ring.
        /// </summary>
        public static float RingScale(int letters) => Math.Clamp(1.9f / Math.Max(1, letters), 0.3f, 0.85f);

        public static IReadOnlyList<string> IconsIn(string text)
            => Icon.Matches(text).Select(match => match.Groups[1].Value).ToList();

        /// <summary>The names of the keys behind one icon; empty if none is known.</summary>
        /// <param name="slig">A slig's words are on the number keys 1 to 4, in a different arrangement.</param>
        public static IReadOnlyList<string> KeysFor(string icon, bool menu, Func<string, string, string?> keyFor,
            bool slig = false)
        {
            if (!Buttons.TryGetValue(icon, out var button)) return Array.Empty<string>();
            if (slig && !menu && button.FixedKey != null) return SligGamespeakKeys;
            return Keys(button, menu, keyFor);
        }

        /// <param name="menu">The text belongs to a menu, where the menu's own bindings come first.</param>
        /// <param name="keyFor">(category, action) to the bound key's name; null, empty or BAD_KEY if none.</param>
        /// <returns>The new text; icons with no known key stay as they were and are listed.</returns>
        public static PromptText Replace(string text, bool menu, Func<string, string, string?> keyFor)
        {
            var missing = new List<string>();
            var result = Icon.Replace(text, match =>
            {
                var name = match.Groups[1].Value;
                var keys = KeysFor(name, menu, keyFor);
                if (keys.Count > 0) return $"<b>[{string.Join("/", keys)}]</b>";
                missing.Add(name);
                return match.Value;
            });
            return new PromptText(result, missing);
        }

        private static IReadOnlyList<string> Keys(Button button, bool menu, Func<string, string, string?> keyFor)
        {
            if (menu && button.MenuAction != null)
            {
                var key = Name(keyFor(Menu, button.MenuAction));
                if (key != null) return new[] { key };
            }
            if (button.FixedKey != null) return new[] { button.FixedKey };

            return button.Actions.Select(action => Name(keyFor(Gameplay, action)))
                .Where(name => name != null).Select(name => name!).Distinct().ToList();
        }

        // Short, upper-case names, as the game's own keyboard routine writes them; mouse buttons abbreviated.
        private static string? Name(string? key)
        {
            if (string.IsNullOrWhiteSpace(key) || key == "BAD_KEY") return null;
            var upper = key.ToUpperInvariant();
            return upper switch
            {
                "LEFT MOUSE BUTTON" => "LMB",
                "RIGHT MOUSE BUTTON" => "RMB",
                "MOUSE BUTTON 3" => "MMB",
                "MOUSE HORIZONTAL" or "MOUSE VERTICAL" => "MOUSE",
                _ => upper,
            };
        }
    }
}
