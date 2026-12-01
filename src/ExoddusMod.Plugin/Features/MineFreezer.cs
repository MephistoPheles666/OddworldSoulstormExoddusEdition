using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>
    /// Foam from the fire extinguisher freezes a mine lying on the ground: after six seconds of it the mine is
    /// switched off, turned white, and stays inert for half a minute. Nothing sets it off while it is frozen.
    /// </summary>
    internal static class MineFreezer
    {
        private const string Feature = "MinesExplodeOnAnyHit";
        private const float SmallestStep = 0.02f;
        private const float ForgetAfterSeconds = 0.5f;
        private static readonly Color Frost = new Color(0.92f, 0.96f, 1f, 1f);

        private sealed class Frozen
        {
            public global::Explosive Mine;
            public readonly FoamClock Foam = new FoamClock();
            public bool Inert;
            public bool WasEnabled;
            public readonly List<Collider> Switched = new List<Collider>();
            public BrewGoo Frost;
            public readonly List<Behaviour> Stopped = new List<Behaviour>();      // its scripts and animations
            public readonly List<ParticleSystem> Paused = new List<ParticleSystem>();
        }

        private static readonly Dictionary<int, Frozen> Mines = new Dictionary<int, Frozen>();
        private static readonly Dictionary<int, (Vector3 Position, float Time)> Drops =
            new Dictionary<int, (Vector3, float)>();

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::BaseBlob), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(MineFreezer), nameof(AfterFoamMove)));
        }

        private static void AfterFoamMove(global::BaseBlob __instance)
        {
            if (__instance.mType != global::BaseBlob.BlobType.Foam) return;
            Guard.Run(Feature, () =>
            {
                var id = __instance.GetInstanceID();
                var to = __instance.transform.position;
                var now = Time.time;
                var known = Drops.TryGetValue(id, out var last) && now - last.Time <= ForgetAfterSeconds;
                if (Drops.Count > 2000) Drops.Clear();
                Drops[id] = (to, now);
                if (!known || (to - last.Position).magnitude < SmallestStep) return;

                var mine = MineSensor.FindHit(last.Position, to, __instance.transform, out _, out _, groundMines: true);
                if (mine == null || !MineRules.IsOnTheGround(mine.GetIl2CppType().Name)) return;
                var key = mine.GetInstanceID();
                if (!Mines.TryGetValue(key, out var state)) Mines[key] = state = new Frozen { Mine = mine };
                state.Foam.DropArrived(now);
            });
        }

        /// <summary>Once a frame: counts the foam and freezes or thaws.</summary>
        public static void Tick()
        {
            if (Mines.Count == 0) return;
            Guard.Run(Feature, () =>
            {
                var now = Time.time;
                foreach (var state in Mines.Values.ToList())
                {
                    if (state.Mine == null)
                    {
                        Mines.Remove(state.Mine == null ? 0 : state.Mine.GetInstanceID());
                        continue;
                    }
                    if (state.Foam.Add(now, Time.deltaTime)) Freeze(state);
                    else if (state.Inert && !state.Foam.Frozen(now)) Thaw(state);
                }
                foreach (var gone in Mines.Where(pair => pair.Value.Mine == null).Select(pair => pair.Key).ToList())
                    Mines.Remove(gone);
            });
        }

        private static void Freeze(Frozen state)
        {
            state.WasEnabled = state.Mine.IsEnabled;
            state.Mine.IsEnabled = false;
            // The game's own triggers react to anything entering a collider, so the colliders go too.
            foreach (var solid in state.Mine.GetComponentsInChildren<Collider>())
                if (solid.enabled)
                {
                    solid.enabled = false;
                    state.Switched.Add(solid);
                }
            Stop(state);
            var models = state.Mine.GetComponentsInChildren<Renderer>()
                .Where(r => r.TryCast<MeshRenderer>() != null || r.TryCast<SkinnedMeshRenderer>() != null);
            state.Frost = BrewGoo.Put(state.Mine.transform, models, Frost, 0.8f);
            state.Inert = true;
            Probe.Note(string.Format(CultureInfo.InvariantCulture, "MINE {0} frozen by foam for {1:F0} s", state.Mine.gameObject.name,
                MineRules.FrozenSeconds));
        }

        // Switched off, a mine neither beeps nor turns: its own scripts and animations are what do both, and its
        // sounds are cut. All of it is put back when the frost is gone.
        private static void Stop(Frozen state)
        {
            foreach (var script in state.Mine.GetComponentsInChildren<global::OddBehaviour>())
                if (script.enabled)
                {
                    script.enabled = false;
                    state.Stopped.Add(script);
                }
            foreach (var animation in state.Mine.GetComponentsInChildren<Animator>())
                if (animation.enabled)
                {
                    animation.enabled = false;
                    state.Stopped.Add(animation);
                }
            foreach (var system in state.Mine.GetComponentsInChildren<ParticleSystem>())
            {
                system.Pause(true);
                state.Paused.Add(system);
            }
            foreach (var part in state.Mine.GetComponentsInChildren<Transform>())
                global::AkSoundEngine.StopAll(part.gameObject);
        }

        private static void Thaw(Frozen state)
        {
            foreach (var part in state.Stopped)
                if (part != null)
                    part.enabled = true;
            state.Stopped.Clear();
            foreach (var system in state.Paused)
                if (system != null)
                    system.Play(true);
            state.Paused.Clear();
            state.Mine.IsEnabled = state.WasEnabled;
            foreach (var solid in state.Switched)
                if (solid != null)
                    solid.enabled = true;
            state.Switched.Clear();
            if (state.Frost != null) state.Frost.WashOff();
            state.Frost = null;
            state.Inert = false;
            state.Foam.Reset();
            Probe.Note($"MINE {state.Mine.gameObject.name} thawed");
        }
    }
}
