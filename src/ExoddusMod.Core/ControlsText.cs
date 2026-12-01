#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ExoddusMod.Core
{
    /// <summary>One line of the game's controls diagram: the button icons on it and the words beside them.</summary>
    public readonly record struct DiagramLine(IReadOnlyList<string> Icons, string Label);

    /// <summary>
    /// Reads the controls diagram's own texts, so the keyboard picture says the same things in the same words, for
    /// whichever character the diagram is about.
    /// </summary>
    public static class ControlsText
    {
        private static readonly Regex Break = new Regex(@"<br\s*/?>|\r?\n", RegexOptions.IgnoreCase);
        private static readonly Regex Tag = new Regex("<[^>]*>");
        private static readonly Regex Spaces = new Regex(@"\s+");

        public static IReadOnlyList<DiagramLine> Parse(string text)
        {
            var lines = new List<DiagramLine>();
            foreach (var line in Break.Split(text))
            {
                var icons = KeyboardPrompts.IconsIn(line);
                if (icons.Count == 0) continue;
                var label = Spaces.Replace(Tag.Replace(line, " "), " ").Trim();
                if (label.Length > 0) lines.Add(new DiagramLine(icons, label));
            }
            return lines;
        }
    }
}
