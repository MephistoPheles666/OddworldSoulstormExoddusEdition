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

    /// <summary>
    /// A note around the picture: its words, the key it is about, where it stands, and its line from the note's
    /// edge to a point on the key.
    /// </summary>
    public readonly record struct Callout(string Text, string Key, (float X, float Y) Note, (float X, float Y) Start,
        (float X, float Y) End);

    public sealed record Drawing(IReadOnlyList<Callout> Callouts, IReadOnlyCollection<string> Lit,
        IReadOnlyList<string> OffThePicture);

    /// <summary>Straight line pieces in the drawing's units.</summary>
    public static class Segments
    {
        public static bool Cross((float X, float Y) a, (float X, float Y) b, (float X, float Y) c, (float X, float Y) d)
        {
            static float Side((float X, float Y) p, (float X, float Y) q, (float X, float Y) r)
                => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
            return Side(a, b, c) * Side(a, b, d) < 0f && Side(c, d, a) * Side(c, d, b) < 0f;
        }

        /// <summary>The share of the way from a to b at which the line first enters the box; null if it never does.</summary>
        public static float? Enters((float X, float Y) a, (float X, float Y) b, float left, float top, float right,
            float bottom)
        {
            var from = 0f;
            var to = 1f;
            bool Narrow(float start, float step, float low, float high)
            {
                if (Math.Abs(step) < 1e-6f) return start > low && start < high;
                var first = (low - start) / step;
                var last = (high - start) / step;
                from = Math.Max(from, Math.Min(first, last));
                to = Math.Min(to, Math.Max(first, last));
                return from < to;
            }
            return Narrow(a.X, b.X - a.X, left, right) && Narrow(a.Y, b.Y - a.Y, top, bottom) ? from : (float?)null;
        }

        public static bool EntersBox((float X, float Y) a, (float X, float Y) b, (float X, float Y) centre, float width,
            float height)
            => Enters(a, b, centre.X - width / 2f, centre.Y - height / 2f, centre.X + width / 2f,
                centre.Y + height / 2f) != null;
    }

    /// <summary>
    /// Which keys light up and where each note goes, for the bindings as they are now. The notes stand all around
    /// the picture, and which note takes which place is chosen so that no two lines cross.
    /// </summary>
    public static class ControlsDrawing
    {
        public const float NoteWidth = 3.6f;
        public const float NoteHeight = 0.7f;
        public const float Left = -4.2f;                              // the outer edges of the notes
        public const float Right = KeyboardPicture.Width + 4.2f;
        private const float EndInset = 0.14f;                         // how far into the key a line reaches
        private const int Attempts = 14;

        private enum Side { Top, Bottom, Left, Right }

        private readonly record struct Place(Side Side, float X, float Y)
        {
            public (float X, float Y) Edge => Side switch
            {
                Side.Top => (X, Y + NoteHeight / 2f),
                Side.Bottom => (X, Y - NoteHeight / 2f),
                Side.Left => (X + NoteWidth / 2f, Y),
                _ => (X - NoteWidth / 2f, Y),
            };
        }

        private static readonly Place[] Places = AllPlaces();

        private static Place[] AllPlaces()
        {
            var places = new List<Place>();
            foreach (var x in new[] { 1.7f, 5.7f, 9.75f, 13.8f, 17.8f })
            {
                places.Add(new Place(Side.Top, x, -1.5f));
                places.Add(new Place(Side.Bottom, x, KeyboardPicture.Height + 1.5f));
            }
            foreach (var y in new[] { 0f, 1.25f, 2.5f, 3.75f, 5f })
            {
                places.Add(new Place(Side.Left, ControlsDrawing.Left + NoteWidth / 2f, y));
                places.Add(new Place(Side.Right, ControlsDrawing.Right - NoteWidth / 2f, y));
            }
            return places.ToArray();
        }

        public static Drawing Build(IEnumerable<(string Label, IReadOnlyList<string> Keys)> actions)
        {
            var lit = new HashSet<string>();
            var off = new List<string>();
            var notes = new List<(Cap Cap, List<string> Labels, string Keys)>();

            foreach (var (label, keys) in actions)
            {
                if (keys.Count == 0) continue;
                var written = string.Join("/", keys.Select(KeyboardPrompts.Short));
                var caps = keys.Select(KeyboardPicture.Find).Where(cap => cap != null).Select(cap => cap!.Value).ToList();
                if (caps.Count == 0)
                {
                    off.Add($"{label}  [{written}]");
                    continue;
                }
                foreach (var cap in caps) lit.Add(cap.Id);

                // Walking with four keys gets one line, to the one in the middle.
                var target = caps.Count > 1 && caps.Any(cap => cap.Id == "S") ? caps.First(cap => cap.Id == "S") : caps[0];
                var at = notes.FindIndex(note => note.Cap.Id == target.Id);
                if (at >= 0) notes[at].Labels.Add(label);
                else notes.Add((target, new List<string> { label }, written));
            }

            // Only as many notes as there are places can be drawn; the rest are listed.
            while (notes.Count > Places.Length)
            {
                var last = notes[notes.Count - 1];
                off.Add($"{string.Join(" / ", last.Labels)}  [{last.Keys}]");
                notes.RemoveAt(notes.Count - 1);
            }

            var chosen = Arrange(notes.Select(note => note.Cap).ToList(), lit);
            var callouts = notes.Select((note, i) =>
            {
                var place = Places[chosen[i]];
                return new Callout($"{string.Join(" / ", note.Labels)}  [{note.Keys}]", note.Cap.Id, (place.X, place.Y),
                    place.Edge, EndOn(note.Cap, place.Edge));
            }).ToList();
            return new Drawing(callouts, lit, off);
        }

        // The line heads for the middle of the key and stops just inside it, clear of its letter.
        private static (float X, float Y) EndOn(Cap cap, (float X, float Y) from)
        {
            var to = (X: cap.CentreX, Y: cap.CentreY);
            var share = Segments.Enters(from, to, cap.X + EndInset, cap.Y + EndInset, cap.X + cap.Width - EndInset,
                cap.Y + cap.Height - EndInset) ?? 1f;
            return (from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share);
        }

        // Which place each note gets: swaps and moves for as long as they make the picture better, from several
        // starting points. The same bindings always give the same picture.
        private static int[] Arrange(List<Cap> caps, HashSet<string> lit)
        {
            var count = caps.Count;
            var cost = new float[count, Places.Length];      // of one line by itself
            var ends = new (float X, float Y)[count, Places.Length];
            var litCaps = KeyboardPicture.Caps.Where(cap => lit.Contains(cap.Id)).ToList();
            for (var i = 0; i < count; i++)
            for (var p = 0; p < Places.Length; p++)
            {
                var from = Places[p].Edge;
                var end = ends[i, p] = EndOn(caps[i], from);
                var length = MathF.Sqrt((end.X - from.X) * (end.X - from.X) + (end.Y - from.Y) * (end.Y - from.Y));
                var own = caps[i].Id;
                var over = litCaps.Count(other => other.Id != own && Segments.Enters(from, end, other.X, other.Y,
                    other.X + other.Width, other.Y + other.Height) != null);
                cost[i, p] = length + over * 5f;
            }

            float Clash(int i, int p, int j, int q)
            {
                var a = Places[p];
                var b = Places[q];
                var bad = 0f;
                if (Segments.Cross(a.Edge, ends[i, p], b.Edge, ends[j, q])) bad += 1000f;
                if (Segments.EntersBox(a.Edge, ends[i, p], (b.X, b.Y), NoteWidth, NoteHeight)) bad += 1000f;
                if (Segments.EntersBox(b.Edge, ends[j, q], (a.X, a.Y), NoteWidth, NoteHeight)) bad += 1000f;
                return bad;
            }

            // The first `count` entries of `slots` are the places of the notes.
            float Total(int[] slots)
            {
                var sum = 0f;
                for (var i = 0; i < count; i++)
                {
                    sum += cost[i, slots[i]];
                    for (var j = i + 1; j < count; j++) sum += Clash(i, slots[i], j, slots[j]);
                }
                return sum;
            }

            var random = new Random(1);
            var best = new int[count];
            var bestCost = float.MaxValue;
            for (var attempt = 0; attempt < Attempts; attempt++)
            {
                var slots = Enumerable.Range(0, Places.Length).OrderBy(_ => random.Next()).ToArray();
                if (attempt == 0)
                {
                    // First try: every note takes the nearest place still free.
                    for (var i = 0; i < count; i++)
                    {
                        var nearest = i;
                        for (var j = i + 1; j < slots.Length; j++)
                            if (cost[i, slots[j]] < cost[i, slots[nearest]]) nearest = j;
                        (slots[i], slots[nearest]) = (slots[nearest], slots[i]);
                    }
                }

                var current = Total(slots);
                var better = true;
                while (better)
                {
                    better = false;
                    for (var i = 0; i < count; i++)
                    for (var j = i + 1; j < slots.Length; j++)
                    {
                        (slots[i], slots[j]) = (slots[j], slots[i]);
                        var changed = Total(slots);
                        if (changed < current - 0.001f)
                        {
                            current = changed;
                            better = true;
                        }
                        else (slots[i], slots[j]) = (slots[j], slots[i]);
                    }
                }

                if (current >= bestCost) continue;
                bestCost = current;
                Array.Copy(slots, best, count);
            }
            return best;
        }
    }
}
