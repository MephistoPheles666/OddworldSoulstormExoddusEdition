using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    /// <summary>Frame-rate independent velocity easing; the native ball still applies collision and path navigation.</summary>
    public sealed class GasMotion
    {
        public Vector2 Velocity { get; private set; }
        public Vector2 Step(Vector2 input, float seconds)
        {
            if (seconds <= 0f) return Velocity;
            if (input.LengthSquared() > 1f) input = Vector2.Normalize(input);
            var rate = input.LengthSquared() < 0.001f ? 2.6f : 3.2f;
            Velocity = Vector2.Lerp(Velocity, input, 1f - MathF.Exp(-rate * Math.Min(seconds, 0.1f)));
            if (input == Vector2.Zero && Velocity.LengthSquared() < 0.00001f) Velocity = Vector2.Zero;
            return Velocity;
        }
        public void Reset() => Velocity = Vector2.Zero;
        public static float DrinkLift(float seconds)
        {
            var rise = Smooth(Math.Clamp(seconds / 0.55f, 0f, 1f));
            var lower = Smooth(Math.Clamp((BrewFartCycle.DrinkSeconds - seconds) / 0.45f, 0f, 1f));
            return rise * lower;
        }
        private static float Smooth(float value) => value * value * (3f - 2f * value);
    }
}
