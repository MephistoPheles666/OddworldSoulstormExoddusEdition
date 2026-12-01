#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>
    /// How the main menu is shared out: the title, then the game's "current level / total badges" block (moved up
    /// from under the entries), then the entries, and under them the mod's help. Everything is reckoned from where
    /// the menu entries really are, so it holds for any resolution and shape of screen. Heights are shares of the
    /// screen height, counted from the bottom.
    /// </summary>
    public static class MenuLayout
    {
        private const float UsualInfoAboveFirst = 2.65f;   // entry spacings, if the title cannot be measured
        private const float TitleAtLeast = 3f;             // a title lies this many spacings above the first entry,
        private const float TitleAtMost = 7f;              // and no farther than this
        private const float HelpUnderLast = 0.9f;
        private const float HelpUnderInfo = 0.5f;

        /// <summary>The distance between two neighbouring menu entries.</summary>
        public static float Pitch(IReadOnlyList<float> entries)
        {
            var sorted = entries.OrderByDescending(y => y).ToList();
            var steps = sorted.Zip(sorted.Skip(1), (upper, lower) => upper - lower).Where(step => step > 0.001f)
                .OrderBy(step => step).ToList();
            return steps.Count == 0 ? 0.037f : steps[steps.Count / 2];
        }

        /// <summary>Where the middle of the level info block goes: half way between the title and the entries.</summary>
        /// <param name="titleBottom">The lower edge of the game's title, if it could be measured.</param>
        public static float InfoCentre(IReadOnlyList<float> entries, float? titleBottom)
        {
            var first = entries.Max();
            var pitch = Pitch(entries);
            if (titleBottom == null || !CanBeTitle(titleBottom.Value, entries)) return first + pitch * UsualInfoAboveFirst;
            return (titleBottom.Value + first + pitch / 2f) / 2f;
        }

        /// <summary>Is this a believable lower edge of the title above these entries?</summary>
        public static bool CanBeTitle(float bottom, IReadOnlyList<float> entries)
        {
            var above = (bottom - entries.Max()) / Pitch(entries);
            return above >= TitleAtLeast && above <= TitleAtMost;
        }

        /// <summary>The four texts of the block, by the names the game gave them and their groups.</summary>
        public static bool IsLevelInfo(string group, string name)
            => (group == "Level" || group == "Badges") && (name == "Label" || name == "Data");

        /// <summary>The highest the help may reach.</summary>
        /// <param name="infoStillBelow">The lower edge of the level info if it is still under the entries.</param>
        public static float HelpTop(IReadOnlyList<float> entries, float? infoStillBelow)
        {
            var pitch = Pitch(entries);
            var top = entries.Min() - pitch * HelpUnderLast;
            return infoStillBelow == null ? top : Math.Min(top, infoStillBelow.Value - pitch * HelpUnderInfo);
        }

        /// <summary>Is a text part of the block the game puts under the entries, on their side of the screen?</summary>
        public static bool IsUnderMenu(float x, float y, IReadOnlyList<float> entries)
            => x < 0.35f && y < entries.Min() - Pitch(entries) * HelpUnderLast && y > 0.08f;
    }
}
