using System;
using System.Numerics;

namespace ExoddusMod.Core
{
    public readonly record struct WispPoint(Vector3 Position, float Size, float Alpha, float Rotation);
    /// <summary>A bounded, breathing cloud. Absolute time never produces accumulated upward travel.</summary>
    public static class GasWisp
    {
        public const int Count = 8;
        public const float Scale = 1.68f;
        public static float Visibility(float age, float remaining, bool controlled)
        {
            float Smooth(float x) { x = Math.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }
            return Smooth(age / 0.45f) * (controlled ? 1f : Smooth(remaining / 0.9f));
        }
        public static WispPoint At(int index, float seconds)
        {
            var phase = index * 2.399963f;
            var turn = phase + 0.3f * MathF.Sin(seconds * 0.65f + phase);
            var position = new Vector3(MathF.Cos(turn) * 0.09f,
                MathF.Sin(phase * 0.81f + seconds * 0.43f) * 0.055f,
                MathF.Sin(phase * 0.63f + seconds * 0.27f) * 0.035f);
            return new WispPoint(position * Scale, (0.2f + 0.035f * MathF.Sin(seconds * 0.7f + phase)) * Scale,
                0.025f + 0.02f * (0.5f + 0.5f * MathF.Sin(seconds * 0.8f + phase)),
                phase * 25f + seconds * (index % 2 == 0 ? 5f : -5f));
        }
    }
}
