using System;
using System.Collections.Generic;
using System.Linq;
using ExoddusMod.Core;
using ExoddusMod.Plugin.Features;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ExoddusMod.Plugin
{
    /// <summary>The per-frame tick of <see cref="KeyboardPictureKeeper"/>.</summary>
    public class KeyboardPictures : MonoBehaviour
    {
        public KeyboardPictures(IntPtr pointer) : base(pointer) { }

        private void LateUpdate() => KeyboardPictureKeeper.Tick();
    }

    // Everything with the mod's own types lives outside the Unity component, which the game's runtime has to see.
    /// <summary>
    /// While the keyboard is in use, the game's controller diagram (controls screen, loading screen) is replaced by a
    /// drawing of a keyboard and mouse whose lines point at the keys bound right now. Also swaps the button icons
    /// that are pictures. With a controller everything is the game's own.
    /// </summary>
    internal static class KeyboardPictureKeeper
    {
        private const string Feature = "KeyboardPrompts";
        private const float LookForNew = 0.25f;     // seconds
        private const float ReadBindings = 0.4f;    // seconds
        private const float ShareOfWidth = 0.58f;   // of the screen, for the whole drawing

        private static readonly Color LitCap = new Color(0.95f, 0.77f, 0.24f, 1f);
        private static readonly Color DarkCap = new Color(0.17f, 0.17f, 0.18f, 1f);
        private static readonly Color LitFace = new Color(0.08f, 0.07f, 0.05f, 1f);
        private static readonly Color DarkFace = new Color(0.55f, 0.55f, 0.56f, 1f);
        private static readonly Color Body = new Color(0.12f, 0.12f, 0.13f, 1f);
        private static readonly Color LineColour = new Color(0.85f, 0.85f, 0.85f, 0.9f);
        private static readonly Color NoteColour = new Color(0.85f, 0.85f, 0.85f, 1f);

        private sealed class Picture
        {
            public global::ControlsDiagram Diagram;
            public CanvasGroup Fade;           // hides the controller diagram without switching it off
            public RectTransform Root;
            public string Shown;
            public float NextRead;
            public bool HidingTheOriginal;
        }

        private static readonly Dictionary<int, Picture> Pictures = new Dictionary<int, Picture>();
        private static readonly List<global::PlatformSpriteSwapper> Icons = new List<global::PlatformSpriteSwapper>();
        private static float _nextLook;

        public static void Tick()
        {
            Guard.Run(Feature, () =>
            {
                if (Time.realtimeSinceStartup >= _nextLook)
                {
                    _nextLook = Time.realtimeSinceStartup + LookForNew;
                    Look();
                }
                foreach (var icon in Icons)
                    if (icon != null && icon.image != null)
                        KeyOverIcon.Show(icon.image, icon.imageInputType.ToString(),
                            KeyboardPromptIcons.InMenu(icon.transform));

                foreach (var picture in Pictures.Values) Keep(picture);
            });
        }

        private static void Look()
        {
            foreach (var diagram in UnityEngine.Object.FindObjectsOfType<global::ControlsDiagram>())
            {
                var id = diagram.GetInstanceID();
                if (!Pictures.ContainsKey(id)) Pictures[id] = new Picture { Diagram = diagram };
            }

            Icons.Clear();
            foreach (var icon in UnityEngine.Object.FindObjectsOfType<global::PlatformSpriteSwapper>())
                if (icon.image != null) Icons.Add(icon);
        }

        private static void Keep(Picture picture)
        {
            var diagram = picture.Diagram;
            var up = diagram != null && diagram.gameObject.activeInHierarchy;
            var wanted = up && global::OddInput.isUsingKeyboard;
            if (!wanted)
            {
                if (picture.Root != null && picture.Root.gameObject.activeSelf) picture.Root.gameObject.SetActive(false);
                if (picture.HidingTheOriginal && picture.Fade != null) picture.Fade.alpha = 1f;
                picture.HidingTheOriginal = false;
                picture.NextRead = 0f;
                return;
            }

            if (Time.realtimeSinceStartup >= picture.NextRead)
            {
                picture.NextRead = Time.realtimeSinceStartup + ReadBindings;
                Redraw(picture);
            }
            if (picture.Root == null) return;   // nothing to show: the game's diagram stays

            if (!picture.Root.gameObject.activeSelf) picture.Root.gameObject.SetActive(true);
            picture.Fade.alpha = 0f;
            picture.HidingTheOriginal = true;
            Centre(picture);
        }

        // Rebuilt only when what it says has changed, a rebinding for example.
        private static void Redraw(Picture picture)
        {
            var diagram = picture.Diagram;
            var slig = diagram.gameObject.name.IndexOf("slig", StringComparison.OrdinalIgnoreCase) >= 0;
            var actions = new List<(string Label, IReadOnlyList<string> Keys)>();
            TMP_FontAsset font = null;

            foreach (var swapper in new[] { diagram.faceButtons, diagram.dPad, diagram.lTrigger, diagram.rTrigger,
                         diagram.leftStick, diagram.rightStick })
            {
                if (swapper == null) continue;
                var text = swapper.TMPText;
                if (text == null) continue;
                font = font != null ? font : text.font;
                var original = KeyboardPromptIcons.OriginalOf(text) ?? swapper.originalString;
                if (original == null) continue;
                foreach (var line in ControlsText.Parse(original))
                {
                    var keys = line.Icons
                        .SelectMany(icon => KeyboardPrompts.KeysFor(icon, false, KeyboardPromptIcons.KeyFor, slig))
                        .Distinct().ToList();
                    actions.Add((line.Label, keys));
                }
            }
            if (actions.Count == 0 || font == null)
            {
                KeyboardPromptIcons.NoteOnce($"PROMPT controls diagram {diagram.gameObject.name}: no readable lines");
                return;
            }

            var said = string.Join(";", actions.Select(a => $"{a.Label}={string.Join("/", a.Keys)}"));
            if (said == picture.Shown && picture.Root != null) return;

            if (picture.Fade == null)
            {
                var fade = diagram.gameObject.GetComponent<CanvasGroup>();
                picture.Fade = fade != null ? fade : diagram.gameObject.AddComponent<CanvasGroup>();
            }
            if (picture.Root != null) UnityEngine.Object.Destroy(picture.Root.gameObject);
            picture.Root = Draw(diagram, ControlsDrawing.Build(actions), font);
            picture.Shown = said;
            if (picture.Root != null) Probe.Note($"PROMPT keyboard picture for {diagram.gameObject.name}: {said}");
        }

        // The drawing is a neighbour of the diagram, so it fades and closes with the same screen.
        private static RectTransform Draw(global::ControlsDiagram diagram, Drawing drawing, TMP_FontAsset font)
        {
            var screen = ScreenOf(diagram);
            if (screen == null || diagram.transform.parent == null) return null;
            var unit = screen.rect.width * ShareOfWidth / KeyboardPicture.Width;

            var root = Rect("ExoddusKeyboard", diagram.transform.parent, Vector2.zero, Vector2.zero);

            // Drawing units to positions around the middle: x to the right, y downwards.
            Vector2 At(float x, float y)
                => new Vector2((x - KeyboardPicture.Width / 2f) * unit, (KeyboardPicture.Height / 2f - y) * unit);

            var gap = unit * 0.07f;
            foreach (var cap in KeyboardPicture.Caps)
            {
                var lit = drawing.Lit.Contains(cap.Id);
                var colour = lit ? LitCap : cap.Id == "MOUSE BODY" ? Body : DarkCap;
                Box(root, At(cap.CentreX, cap.CentreY), new Vector2(cap.Width * unit - gap, cap.Height * unit - gap), colour);
                if (cap.Face.Length == 0) continue;
                var face = Words(root, font, At(cap.CentreX, cap.CentreY), new Vector2(cap.Width * unit - gap, unit * 0.7f),
                    cap.Face, unit * 0.34f, lit ? LitFace : DarkFace);
                if (lit) face.fontStyle = FontStyles.Bold;
            }

            foreach (var callout in drawing.Callouts)
            {
                var above = callout.Note.Y < 0f;
                var cap = KeyboardPicture.Caps.First(c => Math.Abs(c.CentreX - callout.Target.X) < 0.01f
                    && Math.Abs(c.CentreY - callout.Target.Y) < 0.01f);
                // The line stops short of the key's name.
                var end = At(cap.CentreX, above ? cap.Y + cap.Height * 0.2f : cap.Y + cap.Height * 0.8f);
                var start = At(callout.Note.X, callout.Note.Y + (above ? 0.3f : -0.3f));
                Line(root, start, end, Mathf.Max(1.5f, unit * 0.035f));
                Box(root, end, new Vector2(unit * 0.14f, unit * 0.14f), Color.white);
            }

            // Notes last, so no line runs over their words.
            foreach (var callout in drawing.Callouts)
                Words(root, font, At(callout.Note.X, callout.Note.Y),
                    new Vector2(ControlsDrawing.NoteWidth * unit, unit * 0.65f), callout.Text, unit * 0.38f, NoteColour);

            if (drawing.OffThePicture.Count > 0)
                Words(root, font, At(KeyboardPicture.Width / 2f, KeyboardPicture.Height + 3.2f),
                    new Vector2(KeyboardPicture.Width * unit, unit * 0.65f),
                    string.Join("     ", drawing.OffThePicture), unit * 0.38f, NoteColour);
            return root;
        }

        // In the middle of the screen, whatever the neighbouring parts of the menu are placed like.
        private static void Centre(Picture picture)
        {
            var screen = ScreenOf(picture.Diagram);
            var parent = picture.Root.parent;
            if (screen == null || parent == null || Mathf.Abs(parent.lossyScale.x) < 1e-5f) return;
            var middle = screen.rect.center;
            picture.Root.position = screen.TransformPoint(new Vector3(middle.x, middle.y, 0f));
            var scale = screen.lossyScale.x / parent.lossyScale.x;
            picture.Root.localScale = new Vector3(scale, scale, 1f);
        }

        private static RectTransform ScreenOf(global::ControlsDiagram diagram)
        {
            var canvas = diagram.GetComponentInParent<Canvas>();
            return canvas == null ? null : canvas.rootCanvas.GetComponent<RectTransform>();
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var item = new GameObject(name);
            item.layer = parent.gameObject.layer;
            var rect = item.AddComponent<RectTransform>();
            Place(rect, parent, position, size);
            return rect;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
        }

        private static Image Box(Transform parent, Vector2 position, Vector2 size, Color colour)
        {
            var image = Rect("box", parent, position, size).gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static void Line(Transform parent, Vector2 from, Vector2 to, float thickness)
        {
            var way = to - from;
            var line = Box(parent, (from + to) / 2f, new Vector2(way.magnitude, thickness), LineColour);
            line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
        }

        private static TextMeshProUGUI Words(Transform parent, TMP_FontAsset font, Vector2 position, Vector2 size,
            string content, float fontSize, Color colour)
        {
            var item = new GameObject("words");
            item.layer = parent.gameObject.layer;
            var text = item.AddComponent<TextMeshProUGUI>();
            Place(text.rectTransform, parent, position, size);
            text.font = font;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.enableAutoSizing = true;     // long words shrink to their room
            text.fontSizeMin = fontSize * 0.5f;
            text.fontSizeMax = fontSize;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }
}
