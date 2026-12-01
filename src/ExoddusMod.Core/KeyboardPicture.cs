#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>A key (or a mouse part) of the drawing. Units: one ordinary key is 1 wide; y runs downwards.</summary>
    public readonly record struct Cap(string Id, string Face, float X, float Y, float Width, float Height)
    {
        public float CentreX => X + Width / 2f;
        public float CentreY => Y + Height / 2f;
    }

    /// <summary>A drawing of a keyboard with the mouse beside it.</summary>
    public static class KeyboardPicture
    {
        public const float Width = 19.5f;
        public const float Height = 5f;
        public const float MouseLeft = 16.2f;

        public static IReadOnlyList<Cap> Caps { get; } = Build();

        private static readonly Dictionary<string, Cap> ById = Caps.ToDictionary(cap => cap.Id);

        // Other names the game's input library uses for the same things.
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            ["ENTER"] = "RETURN", ["ESCAPE"] = "ESC", ["MOUSE"] = "MOUSE BODY",
            ["CTRL"] = "LEFT CONTROL", ["SHIFT"] = "LEFT SHIFT", ["ALT"] = "LEFT ALT",
        };

        /// <summary>The cap a bound key's name stands for; null if the drawing has no such key.</summary>
        public static Cap? Find(string name)
        {
            var id = name.ToUpperInvariant();
            if (Aliases.TryGetValue(id, out var alias)) id = alias;
            return ById.TryGetValue(id, out var cap) ? cap : null;
        }

        private static IReadOnlyList<Cap> Build()
        {
            var caps = new List<Cap>();

            void Row(float y, params (string Id, string Face, float Width)[] keys)
            {
                var x = 0f;
                foreach (var (id, face, width) in keys)
                {
                    caps.Add(new Cap(id, face, x, y, width, 1f));
                    x += width;
                }
            }

            static (string, string, float) K(string id, float width = 1f, string? face = null) => (id, face ?? id, width);

            Row(0, K("ESC"), K("1"), K("2"), K("3"), K("4"), K("5"), K("6"), K("7"), K("8"), K("9"), K("0"), K("-"),
                K("="), K("BACKSPACE", 2f, "BACKSPACE"));
            Row(1, K("TAB", 1.5f), K("Q"), K("W"), K("E"), K("R"), K("T"), K("Y"), K("U"), K("I"), K("O"), K("P"),
                K("["), K("]"), K("\\", 1.5f));
            Row(2, K("CAPS LOCK", 1.75f, "CAPS"), K("A"), K("S"), K("D"), K("F"), K("G"), K("H"), K("J"), K("K"),
                K("L"), K(";"), K("'"), K("RETURN", 2.25f, "ENTER"));
            Row(3, K("LEFT SHIFT", 2.25f, "SHIFT"), K("Z"), K("X"), K("C"), K("V"), K("B"), K("N"), K("M"), K(","),
                K("."), K("/"), K("RIGHT SHIFT", 1.75f, "SHIFT"), K("UP ARROW", 1f, "↑"));
            Row(4, K("LEFT CONTROL", 1.5f, "CTRL"), K("LEFT WINDOWS", 1.25f, "WIN"), K("LEFT ALT", 1.25f, "ALT"),
                K("SPACE", 5.5f), K("RIGHT ALT", 1.25f, "ALT"), K("RIGHT CONTROL", 1.25f, "CTRL"),
                K("LEFT ARROW", 1f, "←"), K("DOWN ARROW", 1f, "↓"), K("RIGHT ARROW", 1f, "→"));

            // The mouse: two buttons and the wheel on top of its body.
            caps.Add(new Cap("MOUSE BODY", "", MouseLeft, 2.1f, 3.3f, 2.9f));
            caps.Add(new Cap("LMB", "LMB", MouseLeft, 0f, 1.35f, 2f));
            caps.Add(new Cap("MMB", "", MouseLeft + 1.4f, 0.35f, 0.5f, 1.3f));
            caps.Add(new Cap("RMB", "RMB", MouseLeft + 1.95f, 0f, 1.35f, 2f));
            return caps;
        }
    }

    /// <summary>A note beside the picture: its words, where it stands, and the key its line points at.</summary>
    public readonly record struct Callout(string Text, (float X, float Y) Note, (float X, float Y) Target);

    public sealed record Drawing(IReadOnlyList<Callout> Callouts, IReadOnlyCollection<string> Lit,
        IReadOnlyList<string> OffThePicture);

    /// <summary>Which keys light up and where each note goes, for the bindings as they are now.</summary>
    public static class ControlsDrawing
    {
        public const float NoteWidth = 3.6f;
        private const float NoteGap = 1.1f;      // between the keys and the first row of notes
        private const float RowStep = 0.85f;     // between rows of notes

        public static Drawing Build(IEnumerable<(string Label, IReadOnlyList<string> Keys)> actions)
        {
            var lit = new HashSet<string>();
            var off = new List<string>();
            var notes = new Dictionary<string, (Cap Cap, List<string> Labels, string Keys)>();

            foreach (var (label, keys) in actions)
            {
                if (keys.Count == 0) continue;
                var written = string.Join("/", keys);
                var caps = keys.Select(KeyboardPicture.Find).Where(cap => cap != null).Select(cap => cap!.Value).ToList();
                if (caps.Count == 0)
                {
                    off.Add($"{label}  [{written}]");
                    continue;
                }
                foreach (var cap in caps) lit.Add(cap.Id);

                // Walking with four keys gets one line, to the one in the middle.
                var target = caps.Any(cap => cap.Id == "S") && caps.Count > 1 ? caps.First(cap => cap.Id == "S") : caps[0];
                if (notes.TryGetValue(target.Id, out var note)) note.Labels.Add(label);
                else notes[target.Id] = (target, new List<string> { label }, written);
            }

            var callouts = new List<Callout>();
            var upper = notes.Values.Where(note => note.Cap.CentreY < 2.9f).ToList();
            var lower = notes.Values.Where(note => note.Cap.CentreY >= 2.9f).ToList();
            Place(upper, -NoteGap, -RowStep, callouts);
            Place(lower, KeyboardPicture.Height + NoteGap, RowStep, callouts);
            return new Drawing(callouts, lit, off);
        }

        // Left to right in the order of the keys, spread over as many rows as it takes to keep them apart.
        private static void Place(List<(Cap Cap, List<string> Labels, string Keys)> notes, float firstRow, float step,
            List<Callout> into)
        {
            if (notes.Count == 0) return;
            var ordered = notes.OrderBy(note => note.Cap.CentreX).ThenBy(note => note.Cap.CentreY).ToList();
            var perRow = (int)(KeyboardPicture.Width / NoteWidth);
            var rows = (ordered.Count + perRow - 1) / perRow;
            var span = KeyboardPicture.Width - NoteWidth;
            // Neighbours alternate between the rows, so each row's notes stand far apart.
            for (var row = 0; row < rows; row++)
            {
                var inRow = ordered.Where((_, i) => i % rows == row).ToList();
                var spacing = inRow.Count > 1 ? span / (inRow.Count - 1) : 0f;
                for (var i = 0; i < inRow.Count; i++)
                {
                    var x = inRow.Count > 1 ? NoteWidth / 2f + spacing * i : KeyboardPicture.Width / 2f;
                    var note = inRow[i];
                    into.Add(new Callout($"{string.Join(" / ", note.Labels)}  [{note.Keys}]",
                        (x, firstRow + step * row), (note.Cap.CentreX, note.Cap.CentreY)));
                }
            }
        }
    }
}
