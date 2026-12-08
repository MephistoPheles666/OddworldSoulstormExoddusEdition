using System;
using System.Globalization;
using BepInEx.Configuration;
using ExoddusMod.Core;
using ExoddusMod.Plugin.Features;
using UnityEngine;

namespace ExoddusMod.Plugin
{
    /// <summary>Samples after the game update. No hooks, input consumption or writes to Abe/Animator/physics.</summary>
    internal static class MovementWatch
    {
        private static ConfigEntry<bool> _enabled;
        private static readonly MovementTrace Trace = new MovementTrace();
        private static global::Abe _actor;
        private static int _jump = -1;
        private static bool _failed;
        public static void Bind(ConfigFile config)
        {
            _enabled = config.Bind("Diagnostics", "AbeMovement", false,
                "Read-only MOVE log: mapped jump input, state changes, takeoff/landing, height, velocity and slow frames. Disable to stop movement tracing.");
            Probe.Note($"MOVE observer enabled={_enabled.Value}; airborne samples <=7/s, ground movement <=2/s plus input/state events");
        }
        public static void Tick()
        {
            if (_failed || _enabled == null) return;
            try { Sample(); }
            catch (Exception e)
            {
                _failed = true; Trace.Reset(); _actor = null;
                Probe.Note($"MOVE observer disabled after {e.GetType().Name}: {e.Message}");
            }
        }
        private static void Sample()
        {
            var app = global::App.getInstance();
            var abe = global::App.abe;
            var active = _enabled.Value && app != null && !app.IsLoading && !app.isInFrontEnd()
                && !app.IsPaused && !app.IsMoviePlaying() && Time.timeScale > 0f && abe != null
                && abe.IsActiveAndAlive && global::App.Player == abe
                && global::OddInput.CurrentState == global::OddInput.State.Abe
                && global::InventoryManager.Instance != null && !global::InventoryManager.Instance.IsOpen;
            if (!active)
            {
                if (_actor != null) Probe.Note("MOVE suspended: pause, possession, loading, menu or inactive Abe");
                _actor = null; Trace.Reset(); return;
            }
            if (_actor != abe) { _actor = abe; Trace.Reset(); }
            if (_jump < 0 && Rewired.ReInput.isReady) _jump = Rewired.ReInput.mapping.GetActionId("Jump");
            var player = global::OddInput.player;
            var held = _jump >= 0 && player != null && player.GetButton(_jump);
            var pressed = _jump >= 0 && player != null && player.GetButtonDown(_jump);
            var position = abe.transform.position;
            var frame = new MovementFrame(Time.realtimeSinceStartup,
                new System.Numerics.Vector3(position.x, position.y, position.z), (int)abe.ECurrentState,
                abe.OnGround, held, pressed, Time.deltaTime, Time.unscaledDeltaTime);
            var events = Trace.Step(frame);
            if (events == MovementEvent.None) return;
            var animation = abe.animator;
            var state = animation.GetCurrentAnimatorStateInfo(0);
            var velocity = Trace.Velocity;
            Probe.Note(string.Format(CultureInfo.InvariantCulture,
                "MOVE {0:F3} {1} state={2} ground={3} jump={4}/{5} action={6} space={7} pos=({8:F3},{9:F3},{10:F3}) v=({11:F2},{12:F2},{13:F2}) height={14:F3} range={15:F3} airReal={16:F3} dt={17:F4} realDt={18:F4} scale={19:F2} speedKey={20:F0} anim={21}/{22:F3} transition={23} animSpeed={24:F2} brew={25}",
                frame.Time, events, abe.ECurrentState, frame.Grounded, held, pressed, _jump,
                Input.GetKey(KeyCode.Space), position.x, position.y, position.z,
                velocity.X, velocity.Y, velocity.Z, Trace.Height, Trace.Distance, Trace.AirSeconds,
                frame.GameDelta, frame.RealDelta, Time.timeScale, TestKeys.CurrentSpeed,
                state.fullPathHash, state.normalizedTime, animation.IsInTransition(0), animation.speed, BrewFart.DiagnosticState));
        }
    }
}
