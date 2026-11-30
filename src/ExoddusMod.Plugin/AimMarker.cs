using System;
using ExoddusMod.Plugin.Features;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>
    /// The mod's own crosshair while a distant slig aims at Abe's platform. It sits exactly where the bullets are
    /// sent: the game's own sight belongs to its sideways aiming and does not show this.
    /// </summary>
    public class AimMarker : MonoBehaviour
    {
        private const float Arm = 14f;
        private const float Gap = 5f;
        private const float Thickness = 3f;

        public AimMarker(IntPtr pointer) : base(pointer) { }

        private void OnGUI()
        {
            Guard.Run("AutoPossession", () =>
            {
                var slig = DistantSlig.Held;
                if (slig == null || !DistantSligAim.Aiming(slig)) return;

                var mouse = Input.mousePosition;
                var x = mouse.x;
                var y = Screen.height - mouse.y;   // GUI counts from the top
                var previous = GUI.color;
                GUI.color = new Color(1f, 0.25f, 0.15f, 1f);
                var dot = Texture2D.whiteTexture;
                GUI.DrawTexture(new Rect(x - Gap - Arm, y - Thickness / 2f, Arm, Thickness), dot);
                GUI.DrawTexture(new Rect(x + Gap, y - Thickness / 2f, Arm, Thickness), dot);
                GUI.DrawTexture(new Rect(x - Thickness / 2f, y - Gap - Arm, Thickness, Arm), dot);
                GUI.DrawTexture(new Rect(x - Thickness / 2f, y + Gap, Thickness, Arm), dot);
                GUI.color = previous;
            });
        }
    }
}
