using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    public readonly record struct HelpLine(string Key, string Text);

    /// <summary>The on-screen list of what the mod adds. Written in English, like the game's own menus.</summary>
    public static class HelpText
    {
        public const string Title = "MOD CONTROLS";

        // Colours picked to sit with the game's menus: gold for keys (as in its counters), muted grey for text.
        private const string TitleColour = "#FFFFFF";
        private const string KeyColour = "#F2C43C";
        private const string TextColour = "#A8A8A8";

        public static IReadOnlyList<HelpLine> Lines(bool skip, bool tap, bool mines, bool auto)
        {
            var lines = new List<HelpLine>
            {
                new HelpLine("F6", "Give all items (x10)"),
                new HelpLine("F7", "Invincibility on / off"),
                new HelpLine("F8 / F9", "Previous / next checkpoint"),
                new HelpLine("F10", "Game speed x1 / x2 / x5 / x10"),
            };
            if (skip) lines.Add(new HelpLine("SPACE", "Skip cutscene or video (one tap)"));
            if (tap) lines.Add(new HelpLine("ONE TAP", "Tie, pickpocket, untie, heal, close help"));
            if (mines) lines.Add(new HelpLine("FLYING MINES", "Explode when hit by throws or shots"));
            if (auto)
            {
                lines.Add(new HelpLine("CHANT", "Possess the nearest visible slig"));
                lines.Add(new HelpLine("RMB / S+RMB", "Distant slig: aim aside / near platform"));
            }
            return lines;
        }

        /// <summary>TextMeshPro rich text: the title, then one entry per line.</summary>
        public static string Render(string title, IEnumerable<HelpLine> lines)
        {
            var rows = new[] { $"<color={TitleColour}>{title}</color>" }.Concat(lines.Select(line =>
                $"<color={KeyColour}>{line.Key}</color><indent=32%><color={TextColour}>{line.Text}</color></indent>"));
            return string.Join("\n", rows);
        }
    }
}
