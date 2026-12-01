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

        private sealed record Button(string[] Actions, string? MenuAction = null);

        private static readonly Dictionary<string, Button> Buttons = new Dictionary<string, Button>
        {
            ["Face_Down"] = new(new[] { "Jump" }, "Menu Select"),
            ["Face_Left"] = new(new[] { "Interact" }),
            ["Face_Right"] = new(new[] { "Crouch" }, "Menu Back"),
            ["Face_Up"] = new(new[] { "Inventory" }),
            ["DPad_Up"] = new(new[] { "Gamespeak 1" }, "Menu Up"),
            ["DPad_Down"] = new(new[] { "Gamespeak 2" }, "Menu Down"),
            ["DPad_Left"] = new(new[] { "Gamespeak 3" }, "Menu Left"),
            ["DPad_Right"] = new(new[] { "Gamespeak 4" }, "Menu Right"),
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

        /// <param name="menu">The text belongs to a menu, where the menu's own bindings come first.</param>
        /// <param name="keyFor">(category, action) to the bound key's name; null, empty or BAD_KEY if none.</param>
        /// <returns>The new text; icons with no known key stay as they were and are listed.</returns>
        public static PromptText Replace(string text, bool menu, Func<string, string, string?> keyFor)
        {
            var missing = new List<string>();
            var result = Icon.Replace(text, match =>
            {
                var name = match.Groups[1].Value;
                var keys = Buttons.TryGetValue(name, out var button) ? Keys(button, menu, keyFor) : null;
                if (keys != null) return $"<b>[{keys}]</b>";
                missing.Add(name);
                return match.Value;
            });
            return new PromptText(result, missing);
        }

        private static string? Keys(Button button, bool menu, Func<string, string, string?> keyFor)
        {
            if (menu && button.MenuAction != null)
            {
                var key = Name(keyFor(Menu, button.MenuAction));
                if (key != null) return key;
            }

            var names = button.Actions.Select(action => Name(keyFor(Gameplay, action)))
                .Where(name => name != null).Distinct().ToList();
            return names.Count == 0 ? null : string.Join("/", names);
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
