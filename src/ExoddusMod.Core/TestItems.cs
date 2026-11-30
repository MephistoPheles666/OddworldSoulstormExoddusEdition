using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    /// <summary>Which inventory items the test key hands out.</summary>
    public static class TestItems
    {
        // Placeholders, plus keys and Quarma, which could change level or story progress.
        private static readonly HashSet<string> Excluded = new HashSet<string>
        {
            "None", "EmptyHanded", "ItemTypeCount", "Shrykull", "Quarma",
            "KeyA", "KeyB", "KeyC", "KeyD", "KeyE", "KeyF", "KeyG", "KeyH", "KeyI",
        };

        public static IEnumerable<string> Select(IEnumerable<string> itemNames)
            => itemNames.Where(name => !Excluded.Contains(name));
    }
}
