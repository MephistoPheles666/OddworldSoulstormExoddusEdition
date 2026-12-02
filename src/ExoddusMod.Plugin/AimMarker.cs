using System;
using ExoddusMod.Plugin.Features;
using UnityEngine;
using UnityEngine.UI;

namespace ExoddusMod.Plugin
{
    /// <summary>
    /// The mod's own crosshair while a distant slig aims at Abe's platform: it marks the pointer the bullets are
    /// sent to (the game's own sight belongs to its sideways aiming). Built from plain UI images, because the game
    /// has Unity's immediate-mode drawing stripped out.
    /// </summary>
    public class AimMarker : MonoBehaviour
    {
        private const float Arm = 14f;
        private const float Gap = 5f;
        private const float Thickness = 3f;

        private static GameObject _canvas;
        private static RectTransform _cross;

        public AimMarker(IntPtr pointer) : base(pointer) { }

        // Late in the frame, so that the gunner's heading is set after the game has posed it.
        private void LateUpdate()
        {
            MovementWatch.Tick();
            BrewFart.Tick();
            ZapperProof.Reset();
            MineFreezer.Tick();
            SmokeKeeper.Tick();
            FlyingMines.FireWatch();
            ZapperOrbs.Tick();
            ItemKeeper.Tick();
            Guard.Run("Gunner", () =>
            {
                var slig = DistantSlig.Held;
                if (slig != null && slig.IsPossessed) DistantSligAim.Face(slig);
            });
        }

        private void Update()
        {
            Guard.Run("AimMarker", () =>
            {
                var slig = DistantSlig.Held;
                var show = slig != null && DistantSligAim.Aiming(slig);
                if (_canvas == null)
                {
                    if (!show) return;
                    Build();
                }
                if (_canvas.activeSelf != show) _canvas.SetActive(show);
                if (show) _cross.position = Input.mousePosition;
            });
        }

        private static void Build()
        {
            _canvas = new GameObject("ExoddusAimMarker");
            DontDestroyOnLoad(_canvas);
            var canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;

            _cross = NewRect("cross", _canvas.transform, Vector2.zero, Vector2.zero);
            var offset = Gap + Arm / 2f;
            Bar(new Vector2(-offset, 0f), new Vector2(Arm, Thickness));
            Bar(new Vector2(offset, 0f), new Vector2(Arm, Thickness));
            Bar(new Vector2(0f, -offset), new Vector2(Thickness, Arm));
            Bar(new Vector2(0f, offset), new Vector2(Thickness, Arm));
        }

        private static void Bar(Vector2 position, Vector2 size)
        {
            var image = NewRect("bar", _cross, position, size).gameObject.AddComponent<Image>();
            image.color = new Color(1f, 0.25f, 0.15f, 1f);
            image.raycastTarget = false;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var item = new GameObject(name);
            var rect = item.AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
