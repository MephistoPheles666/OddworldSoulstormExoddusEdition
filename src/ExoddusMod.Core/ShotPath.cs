using System.Collections.Generic;
using System.Linq;

namespace ExoddusMod.Core
{
    public enum HitKind
    {
        Mine,
        Character,
        Solid,
    }

    public readonly record struct PathHit(float Distance, HitKind Kind);

    public static class ShotPath
    {
        /// <summary>Index of the mine this stretch of a bullet's flight reaches, or -1. Solid things block; characters do not.</summary>
        public static int FirstMine(IReadOnlyList<PathHit> hits)
        {
            foreach (var index in Enumerable.Range(0, hits.Count).OrderBy(i => hits[i].Distance))
            {
                if (hits[index].Kind == HitKind.Mine) return index;
                if (hits[index].Kind == HitKind.Solid) return -1;
            }
            return -1;
        }
    }
}
