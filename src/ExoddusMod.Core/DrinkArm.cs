using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    public readonly record struct ArmSolution(Vector3 Elbow, Vector3 Wrist, float BendDegrees);
    /// <summary>Two fixed-length segments and one bend plane; no iterative rotation or accumulated elbow roll.</summary>
    public static class DrinkArm
    {
        public static ArmSolution Solve(Vector3 shoulder, Vector3 wrist, Vector3 pole, float upper, float lower)
        {
            if (upper <= 0f || lower <= 0f) throw new ArgumentOutOfRangeException(nameof(upper));
            var delta = wrist - shoulder;
            var direction = delta.LengthSquared() < 0.000001f ? Vector3.UnitX : Vector3.Normalize(delta);
            const float minBend = 20f, maxBend = 140f;
            float Reach(float bend) => MathF.Sqrt(Math.Max(0f, upper * upper + lower * lower
                + 2f * upper * lower * MathF.Cos(bend * MathF.PI / 180f)));
            var distance = Math.Clamp(delta.Length(), Reach(maxBend), Reach(minBend));
            var side = pole - direction * Vector3.Dot(pole, direction);
            if (side.LengthSquared() < 0.00001f)
            {
                var fallback = Math.Abs(direction.Z) < 0.8f ? Vector3.UnitZ : Vector3.UnitX;
                side = fallback - direction * Vector3.Dot(fallback, direction);
            }
            side = Vector3.Normalize(side);
            var along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
            var away = MathF.Sqrt(Math.Max(0f, upper * upper - along * along));
            var elbow = shoulder + direction * along + side * away;
            var solvedWrist = shoulder + direction * distance;
            var cosine = Math.Clamp((distance * distance - upper * upper - lower * lower) / (2f * upper * lower), -1f, 1f);
            return new ArmSolution(elbow, solvedWrist, MathF.Acos(cosine) * 180f / MathF.PI);
        }
    }
}
