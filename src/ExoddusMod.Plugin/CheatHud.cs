using System;
using ExoddusMod.Core;
using ExoddusMod.Plugin.Features;
using TMPro;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>A small yellow line with a black outline at the top of the screen: what is switched on right now.</summary>
    public class CheatHud : MonoBehaviour
    {
        private const float TextHeight = 0.019f;   // share of the screen height

        private static GameObject _canvas;
        private static TextMeshProUGUI _text;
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
                _shown = line;
                _text.text = line;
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

            var item = new GameObject("list");
            _text = item.AddComponent<TextMeshProUGUI>();
            var rect = _text.rectTransform;
            rect.SetParent(_canvas.transform, false);
            rect.anchorMin = new Vector2(0.1f, 0.955f);
            rect.anchorMax = new Vector2(0.9f, 0.995f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            _text.font = font;
            _text.fontSize = Screen.height * TextHeight;
            _text.color = new Color(1f, 0.86f, 0.1f, 1f);
            _text.alignment = TextAlignmentOptions.Top;
            _text.enableWordWrapping = false;
            _text.raycastTarget = false;
            Outline(_text);
            _shown = null;
            return true;
        }

        // A separate step: if the outline is not available, the yellow text still shows.
        private static void Outline(TextMeshProUGUI text)
        {
            Guard.Run("CheatHud outline", () =>
            {
                text.outlineWidth = 0.25f;
                text.outlineColor = new Color32(0, 0, 0, 255);
            });
        }
    }
}
