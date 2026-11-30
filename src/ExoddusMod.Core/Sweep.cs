using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    public static class Sweep
    {
        /// <summary>
        /// Where a flight that reaches the target first touches it: the impact point.
        /// Meant for flights for which <see cref="Reaches"/> is true.
        /// </summary>
        public static Vector3 EntryPoint(Vector3 from, Vector3 to, Vector3 center, float radius)
        {
            Reaches(from, to, center, radius, out var closest, out var distance);
            if (Vector3.Distance(from, center) <= radius) return from;

            // Step back from the closest point by half the chord the flight cuts through the sphere.
            var halfChord = (float)Math.Sqrt(Math.Max(0f, radius * radius - distance * distance));
            var back = from - closest;
            var length = back.Length();
            return length <= 0f ? closest : closest + back / length * Math.Min(halfChord, length);
        }

        /// <summary>
        /// The stretches that must be free of walls for a hit to count: the flight up to its closest point, and
        /// from there on to the mine itself. Without the second, a mine behind a thin wall would go off.
        /// </summary>
        public static (Vector3 From, Vector3 To)[] SightLegs(Vector3 from, Vector3 closest, Vector3 center)
            => new[] { (from, closest), (closest, center) };

        /// <summary>
        /// Does a straight stretch of flight pass within <paramref name="radius"/> of a point?
        /// Gives back the closest point of the flight and how far it is from the centre.
        /// </summary>
        public static bool Reaches(Vector3 from, Vector3 to, Vector3 center, float radius,
            out Vector3 closest, out float distance)
        {
            var step = to - from;
            var lengthSquared = step.LengthSquared();
            var along = lengthSquared <= 0f ? 0f : Math.Clamp(Vector3.Dot(center - from, step) / lengthSquared, 0f, 1f);
            closest = from + step * along;
            distance = Vector3.Distance(closest, center);
            return distance <= radius;
        }
    }
}
