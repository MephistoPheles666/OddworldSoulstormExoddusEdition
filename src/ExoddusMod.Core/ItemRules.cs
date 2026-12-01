#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>Bigger stacks, and items that stay with Abe from level to level. Items go by their names in the game.</summary>
    public static class ItemRules
    {
        public const int BigStack = 99;

        /// <summary>The most of an item Abe may carry. Things there is only one of stay as they are.</summary>
        public static int StackLimit(int games, bool unique, bool unlimited)
            => unique || unlimited || games < 2 || games >= BigStack ? games : BigStack;

        /// <summary>Keys open one level's locks, and Quarma is the game's own score: neither travels.</summary>
        public static bool Carries(string item)
            => !item.StartsWith("Key", StringComparison.Ordinal) && item != "Quarma";

        /// <summary>What to hand back after a level's start has set the backpack: only what is now short.</summary>
        public static IReadOnlyDictionary<string, int> ToGiveBack(IReadOnlyDictionary<string, int> before,
            Func<string, int> now)
            => before.Where(item => Carries(item.Key))
                .Select(item => (item.Key, Short: item.Value - now(item.Key)))
                .Where(item => item.Short > 0)
                .ToDictionary(item => item.Key, item => item.Short);

        public static string Write(IReadOnlyDictionary<string, int> items)
            => string.Join("\n", items.Where(item => item.Value > 0 && Carries(item.Key))
                .Select(item => $"{item.Key}={item.Value.ToString(CultureInfo.InvariantCulture)}"));

        public static IReadOnlyDictionary<string, int> Parse(string text)
        {
            var items = new Dictionary<string, int>();
            foreach (var line in text.Split('\n'))
            {
                var parts = line.Trim().Split('=');
                if (parts.Length == 2 && parts[0].Length > 0
                    && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) && count > 0)
                    items[parts[0]] = count;
            }
            return items;
        }
    }
}
