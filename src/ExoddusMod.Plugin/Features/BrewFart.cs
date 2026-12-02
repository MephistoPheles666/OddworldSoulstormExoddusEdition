using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ExoddusMod.Plugin.Features
{
    /// <summary>A bottle of brew makes one possessable cloud. The native possession ball supplies movement,
    /// collision and camera tracking; only its target search and appearance are replaced for this one flight.</summary>
    internal static class BrewFart
    {
        private const string Feature = "PossessableBrewFarts";
        private static readonly BrewFartCycle Cycle = new BrewFartCycle();
        private static ConfigEntry<KeyCode> _drinkKey;
        private static global::Abe _abe;
        private static global::PossessionJumpingBall _ball;
        private static GameObject _cloud, _bottle;
        private static Material _gasMaterial;
        private static Texture2D _gasTexture;
        private static readonly List<(Renderer Item, bool Enabled)> Hidden = new List<(Renderer, bool)>();
        private static readonly List<(Light Item, bool Enabled)> Lights = new List<(Light, bool)>();
        private static Vector3 _at;
        private static int _takeFrame;
        private static Quaternion? _armRotation;
        private static bool _installed;
        private static int _chantAction = -1;

        internal static bool UsingBall => _ball != null && Cycle.Phase == BrewFartPhase.Controlled;
        internal static string DrinkKey => _drinkKey == null ? "F1" : _drinkKey.Value.ToString().ToUpperInvariant();

        public static void Bind(ConfigFile config)
            => _drinkKey = config.Bind("BrewFarts", "DrinkKey", KeyCode.F1,
                "Drink one Brew bottle to produce a possessable gas cloud. Hold Chant to steer; release to explode.");

        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "IdleExecute"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeIdle)));
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "GamespeakFartExecute"),
                postfix: new HarmonyMethod(typeof(BrewFart), nameof(AfterFart)));
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "Reinit"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeBallStarts)),
                postfix: new HarmonyMethod(typeof(BrewFart), nameof(AfterBallStarts)));
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "PlayerExecute"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeBallMoves)));
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "PlayerExit"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeBallExits)));
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "RestoreState"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(ForgetAtLoad)));
            harmony.Patch(AccessTools.Method(typeof(global::App), "OnLevelLoaded"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(Reset)));
            _installed = true;
        }

        public static void Tick()
        {
            if (!_installed) return;
            try { Update(); }
            catch (Exception e)
            {
                // A failed effect/input lookup must never leave the player stuck inside a custom flight.
                _installed = false;
                Guard.Run(Feature, Reset);
                Probe.Note($"BREWFART disabled for this session after {e.GetType().Name}: {e.Message}");
            }
        }

        private static bool Playable()
        {
            var app = global::App.getInstance();
            return app != null && !app.IsLoading && !app.isInFrontEnd() && !app.IsMoviePlaying()
                && global::InventoryManager.Instance != null && global::App.abe != null;
        }

        private static bool Paused()
            => global::App.getInstance().IsPaused || Time.timeScale <= 0f || global::InventoryManager.Instance.IsOpen
               || global::OddInput.CurrentState == global::OddInput.State.Menu
               || global::OddInput.CurrentState == global::OddInput.State.Cutscene
               || global::OddInput.CurrentState == global::OddInput.State.Tutorial
               || global::OddInput.CurrentState == global::OddInput.State.Dialog;

        private static void Update()
        {
            if (!Playable()) { if (Cycle.Busy) Reset(); return; }
            var abe = global::App.abe;
            if (Cycle.Busy && (_abe == null || _abe != abe || !_abe.IsActiveAndAlive)) { Reset(); return; }
            if (Paused()) return;

            Cycle.Advance(Time.deltaTime);
            if (Input.GetKeyDown(_drinkKey.Value) && !Cycle.Busy)
            {
                var manager = global::InventoryManager.Instance;
                var allowed = abe.IsActiveAndAlive && global::App.Player == abe && abe.OnGround
                    && abe.ECurrentState == global::JAWStateMachine.SMStates.AbeIdle
                    && global::OddInput.CurrentState == global::OddInput.State.Abe;
                if (Cycle.Drink(allowed, manager.GetPickUpNumber(global::ItemID.BrewBottle)))
                {
                    _abe = abe;
                    try { MakeBottle(manager); }
                    catch { Reset(); throw; }
                    Probe.Note("BREWFART drinking one Brew bottle");
                }
            }
            if (!Cycle.Busy) return;
            if (Cycle.Phase == BrewFartPhase.Drinking)
            {
                if (abe.ECurrentState != global::JAWStateMachine.SMStates.AbeIdle || !abe.OnGround)
                { Reset(); return; }
                PoseDrink();
                if (Cycle.Elapsed < BrewFartCycle.DrinkSeconds) return;
                var manager = global::InventoryManager.Instance;
                if (manager.GetPickUpNumber(global::ItemID.BrewBottle) < 1) { Reset(); return; }
                manager.RemoveFromInventory(global::ItemID.BrewBottle, 1, false);
                Cycle.FinishDrink();
                DropBottle();
                abe.SetState(global::JAWStateMachine.SMStates.AbeGamespeakFart, false, false);
                return;
            }
            if (Cycle.Phase == BrewFartPhase.Farting)
            {
                // The native animation broadcasts its fart event at the correct animation frame.
                if (Cycle.Elapsed > 5f) { Probe.Note("BREWFART no fart animation event; cancelled"); Reset(); }
                return;
            }
            if (Cycle.Phase == BrewFartPhase.Waiting)
            {
                if (Cycle.Expired) { Reset(); return; }
            }
            else if (UsingBall)
            {
                if (!_ball.gameObject.activeInHierarchy || _ball.timedOut || global::App.Player != _ball)
                { Reset(); return; }
                _at = _ball.transform.position;
            }
            if (_cloud != null) _cloud.transform.position = _at;
        }

        private static bool BeforeIdle(global::Abe __instance)
            => __instance != _abe || Cycle.Phase != BrewFartPhase.Drinking;

        private static void AfterFart(global::Abe __instance)
        {
            if (__instance != _abe || Cycle.Phase != BrewFartPhase.Farting || !__instance.m_bFartMessageSent) return;
            try
            {
                _at = __instance.transform.position + Vector3.up * 0.9f - __instance.GetFlatDirection() * 0.5f;
                _cloud = MakeCloud(_at);
                Cycle.ReleaseCloud();
                Probe.Note("BREWFART cloud ready: hold Chant to possess it");
            }
            catch (Exception e)
            {
                _installed = false;
                Guard.Run(Feature, Reset);
                Probe.Note($"BREWFART cloud unavailable: {e.GetType().Name}: {e.Message}");
            }
        }

        private static void BeforeBallStarts(global::PossessionJumpingBall __instance, global::Character fromCharacter)
        {
            if (fromCharacter != _abe || _cloud == null || !Cycle.Possess()) return;
            _ball = __instance;
            _takeFrame = Time.frameCount;
        }

        private static void AfterBallStarts(global::PossessionJumpingBall __instance)
        {
            if (!UsingBall || __instance != _ball) return;
            Guard.Run(Feature, () =>
            {
                _ball.Teleport(_at, _ball.transform.rotation, true, false, true);
                Physics.SyncTransforms();
                foreach (var renderer in _ball.GetComponentsInChildren<Renderer>(true))
                {
                    Hidden.Add((renderer, renderer.enabled));
                    renderer.enabled = false;
                }
                foreach (var light in _ball.GetComponentsInChildren<Light>(true))
                {
                    Lights.Add((light, light.enabled));
                    light.enabled = false;
                }
                Probe.Note("BREWFART possessed: native ball movement, no slig target search");
            });
        }

        private static bool BeforeBallMoves(global::PossessionJumpingBall __instance)
        {
            if (!UsingBall || __instance != _ball) return true;
            try
            {
                if (Paused()) return false;
                if (_chantAction < 0) _chantAction = Rewired.ReInput.mapping.GetActionId("Chant");
                if (_chantAction < 0) throw new InvalidOperationException("Chant action not found");
                var held = global::OddInput.player.GetButton(_chantAction);
                if (Time.frameCount > _takeFrame + 1 && (!held || Cycle.Expired || global::OddInput.Cached.PossessionBall.Cancel))
                { Detonate(); return false; }
                __instance.UpdateSelfMotionDelta();
                __instance.HandleTouchingBoundaries();
                return false; // no native character/possessable search for a gas cloud
            }
            catch (Exception e)
            {
                Guard.Run(Feature, Reset);
                Probe.Note($"BREWFART flight cancelled: {e.GetType().Name}: {e.Message}");
                return false;
            }
        }

        private static void BeforeBallExits(global::PossessionJumpingBall __instance)
        {
            if (__instance == _ball) Guard.Run(Feature, () => Clear(false));
        }

        private static void Detonate()
        {
            var ball = _ball;
            var at = ball.transform.position;
            var source = _abe.gameObject;
            if (!Cycle.Detonate()) return;
            _ball = null; // native PlayerExit must not count this a second time
            RestoreBall();
            if (_cloud != null) Object.Destroy(_cloud);
            _cloud = null;
            _abe = null;
            ball.EndBallPossession(false);
            SpawnBlast(at, source);
            Probe.Note($"BREWFART detonated at {at}");
        }

        private static void Reset() => Clear(true);
        private static void ForgetAtLoad() => Guard.Run(Feature, () => Clear(false));

        private static void Clear(bool endFlight)
        {
            var ball = _ball;
            _ball = null;
            Cycle.Reset();
            RestoreBall();
            DropBottle();
            if (_cloud != null) Object.Destroy(_cloud);
            _cloud = null;
            _abe = null;
            if (endFlight && ball != null && ball.gameObject.activeInHierarchy && !ball.timedOut
                && global::App.getInstance() != null && !global::App.getInstance().IsLoading && global::App.Player == ball)
                ball.EndBallPossession(false);
        }

        private static void RestoreBall()
        {
            foreach (var (item, enabled) in Hidden) if (item != null) item.enabled = enabled;
            foreach (var (item, enabled) in Lights) if (item != null) item.enabled = enabled;
            Hidden.Clear(); Lights.Clear();
        }

        // A visual-only bottle. Its gameplay components never wake up and it cannot throw, spill or save itself.
        private static void MakeBottle(global::InventoryManager manager)
        {
            var definition = manager.GetItemDefinitionByItemID(global::ItemID.BrewBottle);
            if (definition == null || definition.prefab == null || _abe.m_LeftHand == null) return;
            var holder = new GameObject("Exoddus drink bottle holder");
            holder.SetActive(false);
            try
            {
                _bottle = Object.Instantiate(definition.prefab, holder.transform);
                for (var pass = 0; pass < 2; pass++)
                    foreach (var part in _bottle.GetComponentsInChildren<Component>(true).Reverse())
                    {
                        if (part == null) continue;
                        var type = part.GetIl2CppType().Name;
                        if (type == "Transform" || type == "MeshFilter" || type == "MeshRenderer" || type == "SkinnedMeshRenderer") continue;
                        Object.DestroyImmediate(part);
                    }
                _bottle.transform.SetParent(_abe.m_LeftHand, false);
                _bottle.transform.localPosition = Vector3.zero;
                _bottle.transform.localRotation = Quaternion.identity;
                foreach (var renderer in _bottle.GetComponentsInChildren<Renderer>(true)) renderer.enabled = true;
                _bottle.SetActive(true);
            }
            finally { Object.Destroy(holder); }
        }

        // A short procedural drinking gesture; the game contains no native Abe drinking state.
        private static void PoseDrink()
        {
            if (_abe.m_LeftArm == null || _abe.m_LeftHand == null || _abe.Head == null) return;
            var arm = _abe.m_LeftArm;
            if (!_armRotation.HasValue) _armRotation = arm.localRotation;
            var mouth = _abe.Head.position + _abe.transform.forward * 0.12f;
            var from = _abe.m_LeftHand.position - arm.position;
            var to = mouth - arm.position;
            var weight = Mathf.Clamp01(Cycle.Elapsed / 0.3f) * Mathf.Clamp01((BrewFartCycle.DrinkSeconds - Cycle.Elapsed) / 0.2f);
            arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), weight) * arm.rotation;
            if (_bottle != null) _bottle.transform.rotation = Quaternion.LookRotation(Vector3.up, _abe.transform.forward)
                * Quaternion.Euler(0f, 0f, -55f * weight);
        }

        private static void DropBottle()
        {
            if (_bottle != null) Object.Destroy(_bottle);
            _bottle = null;
            if (_armRotation.HasValue && _abe != null && _abe.m_LeftArm != null) _abe.m_LeftArm.localRotation = _armRotation.Value;
            _armRotation = null;
        }

        private static GameObject MakeCloud(Vector3 at)
        {
            var go = new GameObject("Exoddus possessable brew fart");
            try
            {
                go.transform.position = at;
                var system = go.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.loop = true;
                main.startLifetime = 1.2f;
                main.startSpeed = 0.1f;
                main.startSize = 0.65f;
                main.startColor = new Color(0.35f, 0.9f, 0.12f, 0.55f);
                // A new Unity particle system simulates in local space by default.
                main.maxParticles = 48;
                var emission = system.emission;
                emission.rateOverTime = 20f;
                var shape = system.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                go.transform.localScale = Vector3.one * 0.5f;
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = GasMaterial();
                renderer.maxParticleSize = 0.15f;
                system.Simulate(0.5f, true, true, true);
                system.Play(true);
                return go;
            }
            catch { Object.Destroy(go); throw; }
        }

        private static Material GasMaterial()
        {
            if (_gasMaterial != null) return _gasMaterial;
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("UI/Default");
            if (shader == null) throw new InvalidOperationException("No transparent gas shader available");
            _gasTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++)
            {
                var dx = (x - 15.5f) / 15.5f; var dy = (y - 15.5f) / 15.5f;
                var alpha = Mathf.Clamp01(1f - dx * dx - dy * dy);
                _gasTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
            }
            _gasTexture.Apply();
            _gasMaterial = new Material(shader);
            _gasMaterial.mainTexture = _gasTexture;
            return _gasMaterial;
        }

        private static void SpawnBlast(Vector3 at, GameObject source)
        {
            var manager = global::InventoryManager.Instance;
            var item = manager.GetItemDefinitionByItemID(global::ItemID.FizzyPow);
            var pickup = item == null || item.prefab == null ? null : item.prefab.GetComponentInChildren<global::ThrowablePickup>(true);
            var prefab = pickup == null ? null : pickup.spawnPrefabOnBreak;
            if (prefab == null)
            {
                var explosive = item == null || item.prefab == null ? null : item.prefab.GetComponentInChildren<global::Explosive>(true);
                prefab = explosive == null ? null : explosive.m_cExplosionEffectPrefab;
            }
            if (prefab == null)
                foreach (var mine in Object.FindObjectsOfType<global::FlyingMine>())
                    if (mine.m_cExplosionEffectPrefab != null) { prefab = mine.m_cExplosionEffectPrefab; break; }
            if (prefab == null) throw new InvalidOperationException("No native explosion prefab available");
            var holder = new GameObject("Exoddus gas blast holder");
            holder.SetActive(false);
            GameObject effect = null;
            try
            {
                effect = Object.Instantiate(prefab, holder.transform);
                var blast = effect.GetComponentInChildren<global::Explosion>(true);
                if (blast == null) throw new InvalidOperationException("Explosion prefab has no Explosion component");
                blast.explodeOnUnpool = false;
                blast.exploded = false;
                blast.isPooled = false;
                if (blast.particleSystems == null) blast.particleSystems = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<ParticleSystem>(blast.GetComponentsInChildren<ParticleSystem>(true).ToArray());
                blast.radius = 4f;
                blast.damage = Math.Max(100, blast.damage);
                blast.numberOfBlobs = 0;
                blast.addBrewToGrid = 0;
                blast.igniteBrewGrid = false;
                blast.igniteBurnables = false;
                effect.transform.SetParent(null, false);
                effect.transform.position = at;
                effect.SetActive(true);
                blast.Explode(source);
                ZapperOrbs.GasBlast(at, blast.radius);
                Object.Destroy(effect, 8f);
            }
            catch { if (effect != null) Object.Destroy(effect); throw; }
            finally { Object.Destroy(holder); }
        }
    }
}
