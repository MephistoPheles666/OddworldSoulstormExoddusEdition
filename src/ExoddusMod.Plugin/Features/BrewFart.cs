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
    /// collision and camera tracking after the manually steered orb touches the cloud.</summary>
    internal static class BrewFart
    {
        private const string Feature = "PossessableBrewFarts";
        private static readonly BrewFartCycle Cycle = new BrewFartCycle();
        private static ConfigEntry<KeyCode> _drinkKey;
        private static global::Abe _abe;
        private static global::PossessionJumpingBall _ball, _manualBall;
        private static GameObject _cloud;
        private static BrewGasLook _gasLook;
        private static BrewDrink _drink;
        private static readonly GasMotion Motion = new GasMotion();
        private static readonly List<(Renderer Item, bool Enabled)> Hidden = new List<(Renderer, bool)>();
        private static readonly List<(Light Item, bool Enabled)> Lights = new List<(Light, bool)>();
        private static Vector3 _at;
        private static readonly GasDetonationHold Detonation = new GasDetonationHold();
        private static Vector3 _manualLast;
        private static bool _installed;
        private static int _chantAction = -1;
        private static GameObject _chargeActor;
        private static float _cloudAge;
        private static bool _earlyLaugh, _playingOwnLaugh;
        private static global::Abe _laughActor;
        private static float _laughTime, _laughAt, _laughSuppressUntil;

        internal static string DiagnosticState => Cycle.Phase.ToString();
        internal static bool UsingBall => _ball != null && Cycle.Phase == BrewFartPhase.Controlled;
        internal static string DrinkKey => _drinkKey == null ? "F1" : _drinkKey.Value.ToString().ToUpperInvariant();

        public static void Bind(ConfigFile config)
            => _drinkKey = config.Bind("BrewFarts", "DrinkKey", KeyCode.F1,
                "Drink one Brew bottle to produce a possessable gas cloud. Steer the possession orb into the cloud; hold Chant again to explode.");

        public static void Install(Harmony harmony)
        {
            var zap = new HarmonyMethod(typeof(BrewFart), nameof(BeforeGasDamage)) { priority = Priority.Last };
            harmony.Patch(AccessTools.Method(typeof(global::PossessionJumpingBall), "ReceiveDamage"), prefix: zap);
            GasMudokonReaction.Install(harmony);
            harmony.Patch(AccessTools.Method(typeof(global::AudioWrapper), "PostEvent", new[] { typeof(string), typeof(GameObject) }),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeAudioEvent)));
            harmony.Patch(AccessTools.Method(typeof(global::AimControllerBasic), "UpdateAim"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeNativeAim)));
            harmony.Patch(AccessTools.Method(typeof(global::Character), "OddLateUpdate"),
                postfix: new HarmonyMethod(typeof(BrewFart), nameof(AfterCharacterLateUpdate)));
            harmony.Patch(AccessTools.Method(typeof(global::Character), "OnAnimatorIK"),
                postfix: new HarmonyMethod(typeof(BrewFart), nameof(AfterAnimatorIK)));
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "IdleExecute"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeIdle)));
            harmony.Patch(AccessTools.Method(typeof(global::Abe), "SpeakLaugh"),
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(BeforeLaugh)));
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
                prefix: new HarmonyMethod(typeof(BrewFart), nameof(ResetAtLevel)));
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

            AdvanceFartLaugh(Time.deltaTime);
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
                    _laughActor = null;
                    _earlyLaugh = false;
                    try { _drink = new BrewDrink(abe, manager); }
                    catch (InvalidOperationException e)
                    {
                        Reset();
                        Probe.Note($"BREWFART drink setup cancelled; F1 remains available: {e.Message}");
                        return;
                    }
                    Probe.Note("BREWFART drinking one Brew bottle");
                }
            }
            if (!Cycle.Busy) return;
            if (Cycle.Phase == BrewFartPhase.Drinking)
            {
                if (abe.ECurrentState != global::JAWStateMachine.SMStates.AbeIdle || !abe.OnGround)
                { Reset(); return; }
                _drink?.Tick(Cycle.Elapsed);
                if (Cycle.Elapsed < BrewFartCycle.DrinkSeconds) return;
                var manager = global::InventoryManager.Instance;
                if (manager.GetPickUpNumber(global::ItemID.BrewBottle) < 1) { Reset(); return; }
                var before = manager.GetPickUpNumber(global::ItemID.BrewBottle);
                // Despite its name, RemoveFromInventory expects a SIGNED delta (positive routes to AddToInventory).
                manager.RemoveFromInventory(global::ItemID.BrewBottle, -1, false);
                var after = manager.GetPickUpNumber(global::ItemID.BrewBottle);
                Probe.Note($"BREWFART Brew consumed: {before} -> {after}");
                if (after != before - 1) throw new InvalidOperationException("Brew count did not decrease by one");
                Cycle.FinishDrink();
                StopDrink();
                abe.SetState(global::JAWStateMachine.SMStates.AbeGamespeakFart, false, false);
                StartFartLaugh(abe);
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
            if (_cloud != null)
            {
                // Only the look floats; collisions and the blast centre stay on the native ball.
                var t = Time.time;
                var bob = Vector3.up * (0.055f * Mathf.Sin(t * 2.3f) + 0.025f * Mathf.Sin(t * 4.1f));
                _cloud.transform.position = _at + bob;
                _cloudAge += Time.deltaTime;
                _gasLook?.Tick(t, GasWisp.Visibility(_cloudAge,
                    BrewFartCycle.WaitingSeconds - Cycle.Elapsed, Cycle.Phase == BrewFartPhase.Controlled));
            }
        }

        private static bool BeforeGasDamage(global::PossessionJumpingBall __instance, global::TakeDamageMessage __0)
        {
            if (!UsingBall || __instance != _ball || __0 == null || __0.Type != global::TakeDamageMessage.Types.Zap
                || __instance.timedOut || ZapperProof.Protected) return true;
            var handled = false;
            Guard.Run(Feature, () => { Detonate(); handled = true; Probe.Note("BREWFART detonated by zap at cloud position"); });
            return !handled;
        }

        private static void StartFartLaugh(global::Abe abe)
        {
            var controller = abe.animator.runtimeAnimatorController;
            var clip = controller == null ? null : controller.animationClips.FirstOrDefault(c => c != null
                && c.name.Equals("Abe_fart", StringComparison.OrdinalIgnoreCase));
            // Abe_fart's native fart sound is at 0.20446s; the following laugh clip emits its sound at time zero.
            var length = clip == null ? 1.35f : clip.length;
            _laughActor = abe; _laughTime = 0f; _earlyLaugh = false;
            _laughAt = GasLaughTiming.Start(length);
            _laughSuppressUntil = Time.time + length + 2.5f;
            Probe.Note($"BREWFART laugh schedule: fart clip={clip?.name ?? "fallback"}, length={length:F3}, laugh at={_laughAt:F3} (1s earlier)");
        }
        private static void AdvanceFartLaugh(float seconds)
        {
            if (_earlyLaugh || _laughActor == null || Time.time > _laughSuppressUntil) return;
            _laughTime += seconds;
            if (_laughTime < _laughAt || !_laughActor.IsActiveAndAlive) return;
            _earlyLaugh = true; _playingOwnLaugh = true;
            try
            {
                _laughActor.SpeakLaugh();
                Probe.Note($"BREWFART scheduled laugh started at {_laughTime:F3}");
            }
            finally { _playingOwnLaugh = false; }
        }
        private static bool BeforeAudioEvent(string __0, GameObject __1)
            => _playingOwnLaugh || _laughActor == null || Time.time > _laughSuppressUntil
                || !(string.Equals(__0, "Play_vox_abe_laugh", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(__0, "Play_vox_toby_laugh", StringComparison.OrdinalIgnoreCase))
                || __1 == null || __1.GetComponentInParent<global::Abe>() != _laughActor;
        private static bool BeforeLaugh(global::Abe __instance)
            => _playingOwnLaugh || __instance != _laughActor || Time.time > _laughSuppressUntil;

        private static bool BeforeNativeAim(global::AimControllerBasic __instance)
            => Cycle.Phase != BrewFartPhase.Drinking || __instance.m_Abe != _abe;

        private static bool BeforeIdle(global::Abe __instance)
            => __instance != _abe || Cycle.Phase != BrewFartPhase.Drinking;

        private static void AfterFart(global::Abe __instance)
        {
            if (__instance != _abe || Cycle.Phase != BrewFartPhase.Farting || !__instance.m_bFartMessageSent) return;
            try
            {
                _cloudAge = 0f;
                _at = __instance.transform.position + Vector3.up * 0.9f - __instance.GetFlatDirection() * 0.5f;
                _gasLook = BrewGasLook.Make(_at);
                _cloud = _gasLook.Root;
                Cycle.ReleaseCloud();
                Probe.Note("BREWFART cloud ready: steer the possession orb into it");
            }
            catch (Exception e)
            {
                _installed = false;
                Guard.Run(Feature, Reset);
                Probe.Note($"BREWFART cloud unavailable: {e.GetType().Name}: {e.Message}");
            }
        }

        internal static bool ManualCloudVisible(Camera camera)
        {
            if (Cycle.Phase != BrewFartPhase.Waiting || Cycle.Expired || _cloud == null || camera == null) return false;
            var seen = camera.WorldToViewportPoint(_at);
            return seen.z > 0f && seen.x >= 0f && seen.x <= 1f && seen.y >= 0f && seen.y <= 1f;
        }

        private static void BeforeBallStarts(global::PossessionJumpingBall __instance, global::Character fromCharacter)
        {
            if (Cycle.Phase != BrewFartPhase.Waiting || _cloud == null || fromCharacter != _abe) return;
            _manualBall = __instance;
        }

        private static void AfterBallStarts(global::PossessionJumpingBall __instance)
        {
            if (__instance == _manualBall) _manualLast = __instance.transform.position;
        }

        // The ball reaches the cloud through normal manual movement. Until contact, all native slig/Chi searches run.
        private static bool TryTakeCloud(global::PossessionJumpingBall ball)
        {
            if (ball != _manualBall || Cycle.Phase != BrewFartPhase.Waiting || _cloud == null) return false;
            var from = _manualLast;
            var to = ball.transform.position;
            _manualLast = to;
            if (ball.activationDelay > 0f || ball.characterHit != null || ball.possessableHit != null || Cycle.Expired) return false;
            var delta = to - from;
            if (delta.sqrMagnitude > 25f) return false; // a teleport is not manual flight through the cloud
            var t = delta.sqrMagnitude < 0.00001f ? 1f : Mathf.Clamp01(Vector3.Dot(_at - from, delta) / delta.sqrMagnitude);
            if (Vector3.Distance(from + delta * t, _at) > 0.45f || !Cycle.Possess()) return false;
            _ball = ball;
            _manualBall = null;
            Detonation.Reset();
            Motion.Reset();
            var capturedAt = ball.transform.position;
            CentreCloud(ball);
            _at = ball.transform.position;
            Probe.Note($"BREWFART lane centering: captured={capturedAt}, centred={_at}");
            foreach (var renderer in ball.GetComponentsInChildren<Renderer>(true))
            {
                Hidden.Add((renderer, renderer.enabled));
                renderer.enabled = false;
            }
            foreach (var light in ball.GetComponentsInChildren<Light>(true))
            {
                Lights.Add((light, light.enabled));
                light.enabled = false;
            }
            // Exact PlayerEnter event, resolved from the game's metadata. Stop only the orb's own loop on this actor.
            Guard.Run("BrewGasAudio", () =>
            {
                var result = global::AkSoundEngine.ExecuteActionOnEvent(4286797632u,
                    global::AkActionOnEventType.AkActionOnEventType_Stop, ball.gameObject, 80,
                    global::AkCurveInterpolation.AkCurveInterpolation_Linear);
                Probe.Note($"BREWFART spirit orb loop stop: {result}");
            });
            Probe.Note("BREWFART manually possessed on orb contact; spirit orb sound stopped");
            return true;
        }

        private static bool BeforeBallMoves(global::PossessionJumpingBall __instance)
        {
            if (!UsingBall)
            {
                if (__instance != _manualBall || Cycle.Phase != BrewFartPhase.Waiting) return true;
                var took = false;
                Guard.Run(Feature, () => { if (!Paused()) took = TryTakeCloud(__instance); });
                if (!took) return true;
            }
            if (__instance != _ball) return true;
            try
            {
                if (Paused()) return false;
                if (_chantAction < 0) _chantAction = Rewired.ReInput.mapping.GetActionId("Chant");
                if (_chantAction < 0) throw new InvalidOperationException("Chant action not found");
                CentreCloud(__instance);
                var held = global::OddInput.player.GetButton(_chantAction);
                if (Cycle.Expired) { Reset(); return false; }
                var explode = Detonation.Step(held, Time.deltaTime);
                UpdateChargeSound(Detonation.Charging, __instance.gameObject);
                if (explode) { Detonate(); return false; }
                var raw = global::OddInput.Cached.PossessionBall.Move;
                var eased = Motion.Step(new System.Numerics.Vector2(raw.x, raw.y), Time.deltaTime);
                global::OddInput.Cached.PossessionBall.Move = new Vector2(eased.X, eased.Y);
                try
                {
                    __instance.UpdateSelfMotionDelta(); // retain native path changes and navigation zones
                    var tangent = __instance.m_PathController.GetFlatDirection(false);
                    var camera = Camera.main;
                    if (camera != null && Vector3.Dot(tangent, camera.transform.right) < 0f) tangent = -tangent;
                    // Free vertical flight, with eased velocity, rather than inheriting the orb's axial speed gates.
                    __instance.SetSelfMotionDelta((tangent * eased.X + Vector3.up * eased.Y) * (3.2f * Time.deltaTime));
                    __instance.HandleTouchingBoundaries();
                }
                finally { global::OddInput.Cached.PossessionBall.Move = raw; }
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
            if (__instance == _manualBall) _manualBall = null;
            if (__instance == _ball) Guard.Run(Feature, () => Clear(false));
        }

        private static void Detonate()
        {
            StopChargeSound();
            var ball = _ball;
            var at = ball.transform.position;
            var source = _abe.gameObject;
            if (!Cycle.Detonate()) return;
            _ball = null; // native PlayerExit must not count this a second time
            RestoreBall();
            _gasLook?.Dispose();
            _gasLook = null;
            _cloud = null;
            Motion.Reset();
            _abe = null;
            ball.EndBallPossession(false);
            SpawnBlast(at, source);
            Probe.Note($"BREWFART detonated at {at}");
        }

        private static void ResetAtLevel() { GasMudokonReaction.Clear(); _laughActor = null; Clear(true); }
        private static void Reset() => Clear(true);
        private static void ForgetAtLoad() => Guard.Run(Feature, () => { GasMudokonReaction.Clear(); _laughActor = null; Clear(false); });

        private static void Clear(bool endFlight)
        {
            StopChargeSound();
            var ball = _ball;
            _ball = null;
            Cycle.Reset();
            _cloudAge = 0f;
            _manualBall = null;
            Detonation.Reset();
            RestoreBall();
            StopDrink();
            _gasLook?.Dispose();
            _gasLook = null;
            _cloud = null;
            Motion.Reset();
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

        private static void UpdateChargeSound(bool charging, GameObject actor)
        {
            if (!charging) { StopChargeSound(); return; }
            if (_chargeActor == actor) return;
            StopChargeSound();
            _chargeActor = actor;
            Guard.Run("BrewGasChargeSound", () =>
            {
                var played = global::AudioWrapper.PostEvent("Play_Abe_DePossess", actor);
                Probe.Note($"BREWFART chi depossession hum started: {played}");
            });
        }
        private static void StopChargeSound()
        {
            var actor = _chargeActor;
            _chargeActor = null;
            if (actor != null) Guard.Run("BrewGasChargeSound", () =>
                global::AudioWrapper.PostEvent("Stop_Abe_DePossess", actor));
        }
        private static void CentreCloud(global::PossessionJumpingBall ball)
        {
            var path = ball.m_PathController;
            if (path == null || path.curvedPath == null) return;
            var position = ball.transform.position;
            var centre = path.GetPathCenteredPosition();
            var tangent = path.GetFlatDirection(false);
            var point = GasMotion.CentreOnPath(new System.Numerics.Vector3(position.x, position.y, position.z),
                new System.Numerics.Vector3(centre.x, centre.y, centre.z), new System.Numerics.Vector3(tangent.x, tangent.y, tangent.z));
            var corrected = new Vector3(point.X, point.Y, point.Z);
            if ((corrected - position).sqrMagnitude > 0.0001f)
                ball.Teleport(corrected, ball.transform.rotation, true, false, true);
        }

        private static void AfterCharacterLateUpdate(global::Character __instance)
        {
            if (UsingBall && __instance == _ball)
                Guard.Run(Feature, () => { CentreCloud(_ball); _at = _ball.transform.position; });
            if (Cycle.Phase == BrewFartPhase.Drinking && __instance == _abe && _drink != null)
                Guard.Run(Feature, () => _drink.Pose(Cycle.Elapsed));
        }

        private static void AfterAnimatorIK(global::Character __instance, int nLayer)
        {
            if (__instance != _abe && !BrewDrink.NeedsRestore(__instance)) return;
            Guard.Run(Feature, () =>
            {
                BrewDrink.RestoreIK(__instance, nLayer);
                if (Cycle.Phase == BrewFartPhase.Drinking && _drink != null && __instance == _abe)
                    _drink.ApplyIK(__instance, nLayer, Cycle.Elapsed);
            });
        }

        private static void StopDrink()
        {
            _drink?.Dispose();
            _drink = null;
        }

        private static void SpawnBlast(Vector3 at, GameObject source)
        {
            var manager = global::InventoryManager.Instance;
            var item = manager.GetItemDefinitionByItemID(global::ItemID.FizzyPop);
            var pickup = item == null || item.prefab == null ? null : item.prefab.GetComponentInChildren<global::ThrowablePickup>(true);
            var prefab = pickup == null ? null : pickup.spawnPrefabOnBreak;
            if (prefab == null)
            {
                var explosive = item == null || item.prefab == null ? null : item.prefab.GetComponentInChildren<global::Explosive>(true);
                prefab = explosive == null ? null : explosive.m_cExplosionEffectPrefab;
            }
            if (prefab == null) throw new InvalidOperationException("No Fizzy Pop explosion prefab available");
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
                // Keep the Fizzy Pop prefab's own radius, damage, particles and sound.
                blast.numberOfBlobs = 0;
                blast.addBrewToGrid = 0;
                blast.igniteBrewGrid = false;
                blast.igniteBurnables = false;
                effect.transform.SetParent(null, false);
                effect.transform.position = at;
                effect.SetActive(true);
                GasMudokonReaction.Register(blast);
                blast.Explode(source);
                ZapperOrbs.GasBlast(at, blast.radius);
                FlyingMines.GasBlast(at, blast.radius);
                Object.Destroy(effect, 8f);
            }
            catch { if (effect != null) Object.Destroy(effect); throw; }
            finally { Object.Destroy(holder); }
        }
    }
}
