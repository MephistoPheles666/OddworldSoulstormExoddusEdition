#nullable enable
using System.Numerics;

namespace ExoddusMod.Core
{
    /// <summary>
    /// One visible piece of a thing, taken as the rounded shape that fills its box: close to how it looks, so that
    /// a throw stops where it is seen to touch. Several pieces together make a thing of any shape.
    /// </summary>
    public static class MeshShape
    {
        public const float ThrownSize = 0.06f;      // the flying thing has a size of its own
        public const float ShotSize = 0.02f;        // a bullet is hardly more than a point
        private const float Thinnest = 0.05f;       // half of the thickness a flat piece is given

        /// <returns>Where the flight first touches the piece and which way its surface faces there; null if it
        /// goes past.</returns>
        public static (Vector3 Entry, Vector3 Normal)? Meets(Vector3 from, Vector3 to, Vector3 centre, Vector3 halfSize,
            float margin)
        {
            var size = Vector3.Max(halfSize, new Vector3(Thinnest)) + new Vector3(margin);
            // Measured in units of the piece's own size it is a ball of radius 1.
            var start = (from - centre) / size;
            var end = (to - centre) / size;
            if (!Sweep.Reaches(start, end, Vector3.Zero, 1f, out _, out _)) return null;

            var entry = Sweep.EntryPoint(start, end, Vector3.Zero, 1f);
            var normal = entry / size;               // the slope of the stretched ball
            if (normal.LengthSquared() < 1e-8f) normal = Vector3.UnitY;
            return (centre + entry * size, Vector3.Normalize(normal));
        }
    }
}
