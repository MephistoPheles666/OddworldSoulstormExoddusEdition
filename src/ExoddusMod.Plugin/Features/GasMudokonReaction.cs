using System.Collections.Generic;
using ExoddusMod.Core;
using HarmonyLib;
using UnityEngine;
namespace ExoddusMod.Plugin.Features
{
    internal static class GasMudokonReaction
    {
        private sealed class Blast { public global::Explosion Effect; public float Until; }
        private static readonly Dictionary<int, Blast> Blasts = new Dictionary<int, Blast>();
        private static readonly Dictionary<int, GasRecovery> Pending = new Dictionary<int, GasRecovery>();
        public static void Install(Harmony harmony)
        {
            harmony.Patch(AccessTools.Method(typeof(global::Explosion), "HitExplosionReceiver"),
                postfix: new HarmonyMethod(typeof(GasMudokonReaction), nameof(AfterGasHit)));
            harmony.Patch(AccessTools.Method(typeof(global::MudokonSlave), "OddUpdate"),
                postfix: new HarmonyMethod(typeof(GasMudokonReaction), nameof(AfterMudUpdate)));
        }
        public static void Register(global::Explosion explosion)
        {
            foreach (var id in new List<int>(Blasts.Keys))
                if (Blasts[id].Effect == null || Blasts[id].Until < Time.time) Blasts.Remove(id);
            Blasts[explosion.GetInstanceID()] = new Blast { Effect = explosion, Until = Time.time + 8f };
        }
        public static void Clear() { Blasts.Clear(); Pending.Clear(); }
        private static void AfterGasHit(global::Explosion __instance, global::IExplosionReceiver __0)
        {
            if (Blasts.Count == 0 || !Blasts.TryGetValue(__instance.GetInstanceID(), out var blast)
                || blast.Effect != __instance || blast.Until < Time.time) return;
            Guard.Run("BrewGasReaction", () =>
            {
                var mud = __0 == null ? null : __0.TryCast<global::MudokonSlave>();
                if (mud == null || !mud.IsActiveAndAlive) return;
                var id = mud.GetInstanceID();
                if (!Pending.ContainsKey(id)) Pending[id] = new GasRecovery();
                Pending[id].Step(0f, true, Down(mud), mud.OnGround);
                Probe.Note($"BREWFART Mudokon hit: {mud.name}, state={mud.ECurrentState}; waiting for recovery");
            });
        }
        private static bool Down(global::MudokonSlave mud)
        {
            var state = mud.ECurrentState.ToString();
            return mud.IsStunned || mud.m_bIsRecovering || state.Contains("Fall") || state.Contains("GetUp") || state.Contains("Stun");
        }
        private static void AfterMudUpdate(global::MudokonSlave __instance)
        {
            if (Pending.Count == 0 || !Pending.TryGetValue(__instance.GetInstanceID(), out var recovery)) return;
            Guard.Run("BrewGasReaction", () =>
            {
                var speak = recovery.Step(Time.deltaTime, __instance.IsActiveAndAlive, Down(__instance), __instance.OnGround);
                if (recovery.Finished) Pending.Remove(__instance.GetInstanceID());
                if (speak) GasComplaint.Play(__instance);
            });
        }
    }
}
