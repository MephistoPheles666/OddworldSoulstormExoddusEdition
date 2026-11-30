using System.Numerics;

namespace ExoddusMod.Core
{
    public static class Bounce
    {
        /// <summary>Reflects a velocity that is heading into a surface, keeping only part of its speed.</summary>
        public static Vector3 Off(Vector3 velocity, Vector3 normal, float keptSpeed)
            => Vector3.Dot(velocity, normal) >= 0f ? velocity : Vector3.Reflect(velocity, normal) * keptSpeed;
    }
}
