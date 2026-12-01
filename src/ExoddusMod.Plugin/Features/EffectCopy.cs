using System.Collections.Generic;
using System.Linq;
using ExoddusMod.Core;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// A copy of one of the game's effects with nothing but its looks: particles, meshes and lights. Everything that
    /// could harm, burn, push or be saved (scripts, colliders, bodies) is taken off before the copy ever wakes up.
    /// </summary>
    internal static class EffectCopy
    {
        public static GameObject Make(GameObject prefab, Vector3 at, bool keepGoing, string what, float size = 1f)
        {
            if (prefab == null) return null;

            // Made under a switched-off holder, so that none of its scripts runs before they are removed.
            var holder = new GameObject("ExoddusEffectHolder");
            holder.SetActive(false);
            var copy = Object.Instantiate(prefab, holder.transform);

            var removed = new List<string>();
            // Twice: a part another part depends on can only go once that one is gone.
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var part in copy.GetComponentsInChildren<Component>(true).Reverse())
                {
                    if (part == null || EffectParts.Keep(part.GetIl2CppType().Name, keepGoing)) continue;
                    if (pass == 0) removed.Add(part.GetIl2CppType().Name);
                    Object.DestroyImmediate(part);
                }
            }

            copy.transform.SetParent(null, false);
            copy.transform.position = at;
            Object.Destroy(holder);
            copy.name = "ExoddusMod " + what;
            foreach (var child in copy.GetComponentsInChildren<Transform>(true)) child.gameObject.SetActive(true);

            copy.transform.localScale *= size;
            foreach (var light in copy.GetComponentsInChildren<Light>(true)) light.range *= size;

            if (!keepGoing)
                foreach (var system in copy.GetComponentsInChildren<ParticleSystem>(true))
                    if (EffectParts.IsFlash(system.gameObject.name))
                    {
                        removed.Add("flash:" + system.gameObject.name);
                        Object.DestroyImmediate(system.gameObject);
                    }
            var systems = copy.GetComponentsInChildren<ParticleSystem>(true);
            Probe.Note($"EFFECT {what} particle systems: " + string.Join(", ", systems.Select(s => s.gameObject.name)));
            if (!keepGoing)
                foreach (var system in systems)
                {
                    var look = system.GetComponent<ParticleSystemRenderer>();
                    if (look != null) look.maxParticleSize = 0.25f;      // no sheet may fill the screen
                }
            foreach (var system in systems)
            {
                var main = system.main;
                if (keepGoing) main.loop = true;
                if (keepGoing) FromAPoint(system);
                if (size != 1f) Shrink(system, size);
                var emission = system.emission;
                emission.enabled = true;
                system.Play(true);
            }

            Probe.Note($"EFFECT {what} copied from {prefab.name}: {systems.Length} particle systems; left out: " +
                       string.Join(", ", removed.Distinct()));
            return copy;
        }

        // A fire taken from a character emits from that character's mesh, left in the copy: it is made to come from a
        // small ball around the copy itself instead.
        private static void FromAPoint(ParticleSystem system)
        {
            try
            {
                var shape = system.shape;
                if (shape.shapeType == ParticleSystemShapeType.SkinnedMeshRenderer || shape.shapeType == ParticleSystemShapeType.MeshRenderer
                    || shape.shapeType == ParticleSystemShapeType.Mesh)
                {
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                }
            }
            catch (System.Exception e)
            {
                Probe.Note($"EFFECT shape not changed ({e.GetType().Name})");
            }
        }

        // Particles do not shrink with their object unless told to. The game is built without parts of Unity, so if
        // that setting is missing, each particle's size and speed are scaled instead.
        private static void Shrink(ParticleSystem system, float size)
        {
            try
            {
                system.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            catch (System.Exception e)
            {
                Probe.Note($"EFFECT scaling setting missing ({e.GetType().Name}); scaling particle size and speed");
                var main = system.main;
                main.startSizeMultiplier *= size;
                main.startSpeedMultiplier *= size;
            }
        }
    }
}
