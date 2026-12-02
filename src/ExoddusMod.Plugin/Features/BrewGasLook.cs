using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>A small unlit gas wisp: native steam/smoke texture animation, with its darkness removed from RGB.</summary>
    internal sealed class BrewGasLook : IDisposable
    {
        public GameObject Root { get; private set; }
        private readonly List<Material> _materials = new List<Material>();
        private readonly List<Texture2D> _textures = new List<Texture2D>();

        public static BrewGasLook Make(Vector3 position)
        {
            var look = new BrewGasLook { Root = new GameObject("Exoddus brew gas") };
            look.Root.transform.position = position;
            try
            {
                // Prefer a resident steam/vapour/mist asset. Never accept arbitrary particles such as BottlePieces.
                var original = Resources.FindObjectsOfTypeAll<ParticleSystem>()
                    .Where(p => Score(p) > 0 && p.GetComponentsInChildren<ParticleSystem>(true).Length == 1)
                    .OrderByDescending(Score).FirstOrDefault();
                if (original == null) throw new InvalidOperationException("No native steam/gas/smoke texture available");
                var sourceRenderer = original.GetComponent<ParticleSystemRenderer>();
                var image = ImageOf(sourceRenderer.sharedMaterial);
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (shader == null) throw new InvalidOperationException("No unlit transparent shader available");
                var copy = EffectCopy.Make(original.gameObject, position, true, "brew vapour", 0.18f);
                copy.transform.SetParent(look.Root.transform, true);
                copy.transform.localScale = Vector3.one * 0.2f;
                var system = copy.GetComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.loop = true;
                main.startLifetime = 1.1f;
                main.startSpeed = 0.08f;
                main.startSize = 0.65f;
                main.startColor = new Color(0.65f, 1f, 0.28f, 0.1f);
                main.maxParticles = 24;
                var colours = system.colorOverLifetime;
                colours.enabled = false; // original black smoke gradients must not multiply the green back to black
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.scale = Vector3.one * 0.2f;
                var emission = system.emission;
                emission.SetBursts(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ParticleSystem.Burst>(0));
                emission.enabled = true;
                emission.rateOverTime = 14f;
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.maxParticleSize = 0.055f;
                var material = new Material(shader);
                look._materials.Add(material);
                var mask = look.WhiteMask(image);
                material.mainTexture = mask;
                if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
                if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", Color.white);
                renderer.sharedMaterial = material;
                system.Simulate(0.6f, true, true, true);
                system.Play(true);
                Probe.Note($"BREWFART vapour source={original.name}, texture={image.name}, shader={shader.name}; one small translucent emitter");
                return look;
            }
            catch { look.Dispose(); throw; }
        }

        private static Texture ImageOf(Material material)
        {
            if (material == null) return null;
            foreach (var name in new[] { "_MainTex", "_BaseMap", "_BaseColorMap", "_DiffuseTex" })
                if (material.HasProperty(name))
                {
                    var texture = material.GetTexture(name);
                    if (texture != null) return texture;
                }
            return null;
        }

        private static int Score(ParticleSystem system)
        {
            if (system == null) return 0;
            for (var parent = system.transform; parent != null; parent = parent.parent)
                if (parent.name.IndexOf("Exoddus", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            var name = system.name.ToLowerInvariant();
            if (new[] { "bottle", "piece", "flash", "fire", "flame", "spark", "glow", "distort", "debris", "dust", "blood" }.Any(name.Contains)) return 0;
            var material = system.GetComponent<ParticleSystemRenderer>()?.sharedMaterial;
            var image = ImageOf(material);
            if (image == null) return 0;
            var title = name + " " + image.name.ToLowerInvariant();
            if (title.Contains("steam") || title.Contains("vapour") || title.Contains("vapor") || title.Contains("mist")) return 100;
            if (title.Contains("gas")) return 60;
            if (title.Contains("smoke")) return 20;
            return 0;
        }

        // Read a downsampled native texture once on cloud creation. Preserve its opacity/flipbook, use white RGB.
        // Black pixels with alpha are a smoke colour, not an instruction to render black gas.
        private Texture2D WhiteMask(Texture original)
        {
            var width = Math.Min(256, original.width);
            var height = Math.Min(256, original.height);
            var previous = RenderTexture.active;
            var temporary = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var readable = new Texture2D(width, height, TextureFormat.RGBA32, false);
            _textures.Add(readable);
            try
            {
                Graphics.Blit(original, temporary);
                RenderTexture.active = temporary;
                readable.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                readable.Apply();
                var pixels = readable.GetPixels();
                var lowAlpha = 1f; var highAlpha = 0f;
                foreach (var pixel in pixels) { lowAlpha = Mathf.Min(lowAlpha, pixel.a); highAlpha = Mathf.Max(highAlpha, pixel.a); }
                var alphaMask = highAlpha > 0.02f && (highAlpha - lowAlpha > 0.05f || highAlpha < 0.95f);
                var border = (pixels[0].grayscale + pixels[width - 1].grayscale
                    + pixels[(height - 1) * width].grayscale + pixels[pixels.Length - 1].grayscale) * 0.25f;
                for (var i = 0; i < pixels.Length; i++)
                {
                    var opacity = alphaMask ? pixels[i].a : border > 0.5f ? 1f - pixels[i].grayscale : pixels[i].grayscale;
                    pixels[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
                }
                readable.SetPixels(pixels, 0);
                readable.Apply();
                return readable;
            }
            finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(temporary); }
        }

        public void Dispose()
        {
            if (Root != null) Object.Destroy(Root);
            Root = null;
            foreach (var material in _materials) if (material != null) Object.Destroy(material);
            foreach (var texture in _textures) if (texture != null) Object.Destroy(texture);
            _materials.Clear(); _textures.Clear();
        }
    }
}
