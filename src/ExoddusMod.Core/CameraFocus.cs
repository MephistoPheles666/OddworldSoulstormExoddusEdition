using System;

namespace ExoddusMod.Core
{
    /// <summary>How the held view moves in on a distant slig: gradually, turning most of the way and zooming a bit.</summary>
    public static class CameraFocus
    {
        /// <summary>The share of the way the view turns from Abe's picture toward the slig.</summary>
        public const float Turn = 0.7f;

        // The part of the picture left once fully zoomed in.
        private const double Zoom = 0.68;
        private const double Seconds = 0.3;

        /// <summary>How far the move has got: 0 is Abe's view, 1 is on the slig.</summary>
        public static float Step(float amount, bool wanted, float deltaTime)
        {
            if (!(deltaTime > 0f)) return amount;
            var target = wanted ? 1f : 0f;
            return amount + (target - amount) * (float)(1.0 - Math.Exp(-deltaTime / Seconds));
        }

        /// <summary>The vertical field of view, in degrees.</summary>
        public static float FieldOfView(float wide, float amount)
        {
            var half = Math.Tan(wide * Math.PI / 360.0) * (1.0 - (1.0 - Zoom) * amount);
            return (float)(Math.Atan(half) * 360.0 / Math.PI);
        }
    }
}
