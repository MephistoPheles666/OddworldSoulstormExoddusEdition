using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>Visual-only copies of the game's smoke, retaining its textures, shaders and particle animation.</summary>
    internal sealed class BrewGasLook : IDisposable
    {
        public GameObject Root { get; private set; }
        private readonly List<Material> _materials = new List<Material>();

        public static BrewGasLook Make(Vector3 position)
        {
            var look = new BrewGasLook { Root = new GameObject("Exoddus brew smoke cloud") };
            look.Root.transform.position = position;
            try
            {
                var manager = global::InventoryManager.Instance;
                var item = manager.GetItemDefinitionByItemID(global::ItemID.SmokeScreenKnockout)
                    ?? manager.GetItemDefinitionByItemID(global::ItemID.SmokeScreen);
                var pickup = item == null || item.prefab == null ? null : item.prefab.GetComponentInChildren<global::ThrowablePickup>(true);
                var prefab = pickup == null ? null : pickup.spawnPrefabOnBreak;
                var candidates = prefab == null ? Array.Empty<ParticleSystem>() : prefab.GetComponentsInChildren<ParticleSystem>(true).ToArray();
                // Resources includes unloaded-from-scene prefabs already resident in memory. Search only on creation.
                if (!candidates.Any(p => Score(p, true) > 0))
                    candidates = Resources.FindObjectsOfTypeAll<ParticleSystem>().Where(p => Score(p, false) > 0).ToArray();
                var selected = candidates.Where(p => Score(p, prefab != null) > 0)
                    .OrderByDescending(p => Score(p, prefab != null))
                    .Where(p => p.GetComponentsInChildren<ParticleSystem>(true).Length == 1).Take(3).ToArray();
                if (selected.Length == 0) throw new InvalidOperationException("No native smoke particles found");
                foreach (var original in selected)
                {
                    var copy = EffectCopy.Make(original.gameObject, position, true, "brew smoke", 0.35f);
                    copy.transform.SetParent(look.Root.transform, true);
                    foreach (var system in copy.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                        var main = system.main;
                        main.loop = true;
                        main.startLifetime = 0.85f;
                        main.startSpeedMultiplier *= 0.12f;
                        main.startColor = new Color(0.52f, 0.78f, 0.24f, 0.65f);
                        main.maxParticles = 48;
                        var emission = system.emission;
                        emission.SetBursts(new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ParticleSystem.Burst>(0));
                        emission.enabled = true;
                        emission.rateOverTime = 32f;
                        var renderer = system.GetComponent<ParticleSystemRenderer>();
                        if (renderer != null)
                        {
                            renderer.maxParticleSize = 0.18f;
                            var materials = renderer.sharedMaterials.ToArray();
                            for (var i = 0; i < materials.Length; i++)
                            {
                                if (materials[i] == null) continue;
                                var tint = new Material(materials[i]);
                                look._materials.Add(tint);
                                // Retain original alpha and all animated smoke textures.
                                foreach (var property in new[] { "_TintColor", "_Color", "_BaseColor" })
                                    if (tint.HasProperty(property))
                                    {
                                        var old = tint.GetColor(property);
                                        tint.SetColor(property, new Color(old.r * 0.65f, old.g * 0.9f, old.b * 0.35f, old.a));
                                    }
                                materials[i] = tint;
                            }
                            renderer.sharedMaterials = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Material>(materials);
                        }
                        system.Simulate(0.6f, true, true, true);
                        system.Play(true);
                    }
                    Probe.Note($"BREWFART native smoke source: {original.gameObject.name}");
                }
                return look;
            }
            catch { look.Dispose(); throw; }
        }

        private static int Score(ParticleSystem system, bool fromSmokeBomb)
        {
            if (system == null) return 0;
            var name = system.gameObject.name.ToLowerInvariant();
            if (name.Contains("exoddus") || new[] { "flash", "fire", "flame", "spark", "glow", "distort", "debris" }.Any(name.Contains)) return 0;
            if (name.Contains("smoke") || name.Contains("gas") || name.Contains("cloud")) return 10;
            var material = system.GetComponent<ParticleSystemRenderer>()?.sharedMaterial;
            var image = material != null && material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            var texture = image == null ? "" : image.name.ToLowerInvariant();
            if (texture.Contains("smoke") || texture.Contains("cloud") || texture.Contains("gas")) return 8;
            return fromSmokeBomb ? 1 : 0;
        }

        public void Dispose()
        {
            if (Root != null) Object.Destroy(Root);
            Root = null;
            foreach (var material in _materials) if (material != null) Object.Destroy(material);
            _materials.Clear();
        }
    }
}
