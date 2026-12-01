using System;
using System.Collections.Generic;
using ExoddusMod.Core;
using ExoddusMod.Plugin.Features;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>A small yellow line with a black outline at the top of the screen: what is switched on right now.</summary>
    public class CheatHud : MonoBehaviour
    {
        private const float TextHeight = 0.019f;       // share of the screen height
        private const float OutlineWidth = 0.0017f;    // share of the screen height

        // The outline is drawn as black copies of the line, shifted all around, under the yellow one:
        // TextMeshPro's own outline did not show with the game's font.
        private static readonly Vector2[] Around =
        {
            new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(0f, -1f), new Vector2(0f, 1f),
            new Vector2(-0.7f, -0.7f), new Vector2(0.7f, -0.7f), new Vector2(-0.7f, 0.7f), new Vector2(0.7f, 0.7f),
        };

        private static readonly List<TextMeshProUGUI> Layers = new List<TextMeshProUGUI>();
        private static GameObject _canvas;
        private static string _shown;

        public CheatHud(IntPtr pointer) : base(pointer) { }

        private void Update()
        {
            Guard.Run("CheatHud", () =>
            {
                var line = string.Join("     ", HudText.Active(Toggles.Status()));
                if (_canvas == null)
                {
                    if (line.Length == 0 || !Build()) return;
                }

                if (_canvas.activeSelf != (line.Length > 0)) _canvas.SetActive(line.Length > 0);
                if (line == _shown) return;
                foreach (var layer in Layers) layer.text = line;
                _shown = line;
            });
        }

        private static bool Build()
        {
            // The game's menu font if the menu has been shown, otherwise whatever text is on screen.
            var font = MenuHelp.Font;
            if (font == null)
            {
                var any = FindObjectOfType<TextMeshProUGUI>();
                if (any != null) font = any.font;
            }
            if (font == null) return false;

            _canvas = new GameObject("ExoddusCheatHud");
            DontDestroyOnLoad(_canvas);
            var canvas = _canvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 29000;

            Layers.Clear();
            var width = Mathf.Max(1.2f, Screen.height * OutlineWidth);
            foreach (var direction in Around) Layers.Add(Line(font, direction * width, Color.black));
            Layers.Add(Line(font, Vector2.zero, new Color(1f, 0.86f, 0.1f, 1f)));   // the last one is on top
            _shown = null;
            return true;
        }

        private static TextMeshProUGUI Line(TMP_FontAsset font, Vector2 shift, Color colour)
        {
            var item = new GameObject("list");
            var text = item.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.SetParent(_canvas.transform, false);
            rect.anchorMin = new Vector2(0.1f, 0.955f);
            rect.anchorMax = new Vector2(0.9f, 0.995f);
            rect.offsetMin = shift;
            rect.offsetMax = shift;

            text.font = font;
            text.fontSize = Screen.height * TextHeight;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Top;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }
    }
}
