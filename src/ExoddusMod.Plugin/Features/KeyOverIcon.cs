using System.Collections.Generic;
using ExoddusMod.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// A button icon that is a picture: while the keyboard is in use the picture is hidden and the key's name is
    /// written in its place; with a controller the picture comes back.
    /// </summary>
    internal static class KeyOverIcon
    {
        private const string ObjectName = "ExoddusModKey";

        private sealed class Label
        {
            public TextMeshProUGUI Text;
            public float NextLook;
            public bool Hidden;     // whether we are the ones who hid the picture
        }

        private static readonly Dictionary<int, Label> Labels = new Dictionary<int, Label>();

        public static void Show(Image image, string icon, bool menu)
        {
            if (image == null) return;
            var id = image.GetInstanceID();
            if (!Labels.TryGetValue(id, out var label)) Labels[id] = label = new Label();

            // The bindings are asked a few times a second; the picture is kept hidden every time.
            if (label.Hidden && image.enabled) image.enabled = false;
            var now = Time.realtimeSinceStartup;
            if (now < label.NextLook) return;
            label.NextLook = now + 0.3f;

            var keys = global::OddInput.isUsingKeyboard
                ? KeyboardPrompts.KeysFor(icon, menu, KeyboardPromptIcons.KeyFor)
                : null;
            if (keys == null || keys.Count == 0)
            {
                if (label.Hidden) image.enabled = true;
                label.Hidden = false;
                if (label.Text != null) label.Text.gameObject.SetActive(false);
                return;
            }

            if (label.Text == null)
            {
                label.Text = Create(image);
                if (label.Text == null) return;
                var sprite = image.sprite != null ? image.sprite.name : "(no sprite)";
                KeyboardPromptIcons.NoteOnce($"PROMPT picture icon {icon} replaced on {image.gameObject.name} sprite {sprite}");
            }
            var written = $"<b>[{string.Join("/", keys)}]</b>";
            label.Text.text = written;
            label.Text.gameObject.SetActive(true);
            image.enabled = false;
            label.Hidden = true;
        }

        // The name takes the picture's place and may grow to the left, away from the words the icon stands before.
        private static TextMeshProUGUI Create(Image image)
        {
            var font = MenuHelp.Font;
            if (font == null) return null;

            var height = image.rectTransform.rect.height;
            if (height <= 0f) return null;

            var item = new GameObject(ObjectName);
            item.layer = image.gameObject.layer;
            var text = item.AddComponent<TextMeshProUGUI>();
            var rect = text.rectTransform;
            rect.SetParent(image.transform, false);
            rect.anchorMin = new Vector2(1f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(height * 6f, height);
            rect.anchoredPosition = Vector2.zero;

            text.font = font;
            text.fontSize = height * 0.72f;
            text.alignment = TextAlignmentOptions.MidlineRight;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            return text;
        }
    }
}
