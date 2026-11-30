using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using ExoddusMod.Core;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;

namespace ExoddusMod.Plugin
{
    /// <summary>Read-only call logging: one shared prefix on every listed game method.</summary>
    internal static class Probe
    {
        private static readonly CallGate Gate = new CallGate(20, 2.0);
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static readonly object Sync = new object();
        private static ManualLogSource _log;
        private static SessionLog _session;

        /// <summary>Set up logging first, so that features can log even when no probes are installed.</summary>
        public static void Attach(ManualLogSource log, SessionLog session)
        {
            _log = log;
            _session = session;
        }

        public static void Install(Harmony harmony, IReadOnlyList<ProbeTarget> targets, ManualLogSource log)
        {
            var prefix = new HarmonyMethod(typeof(Probe).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic));
            var gameAssembly = typeof(global::FlyingMine).Assembly;
            var hooked = 0;

            foreach (var target in targets)
            {
                var name = $"{target.TypeName}.{target.MethodName}";
                try
                {
                    var type = ProbeList.TypeNameCandidates(target.TypeName)
                        .Select(candidate => gameAssembly.GetType(candidate))
                        .FirstOrDefault(found => found != null);
                    if (type == null) { log.LogWarning($"Probe skipped, type not found: {name}"); continue; }

                    var methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
                                                  | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .Where(m => m.Name == target.MethodName && !m.IsGenericMethodDefinition && !m.IsAbstract)
                        .ToArray();
                    if (methods.Length == 0) { log.LogWarning($"Probe skipped, method not found: {name}"); continue; }

                    // Logged before patching: if patching crashes the game, the last line names the culprit.
                    Note($"Hooking {name} ({methods.Length})");
                    var patched = 0;
                    foreach (var method in methods)
                    {
                        try { harmony.Patch(method, prefix: prefix); patched++; }
                        catch (Exception e) { log.LogWarning($"Probe failed: {name}: {e.GetType().Name}: {e.Message}"); }
                    }
                    if (patched > 0) hooked++;
                }
                catch (Exception e)
                {
                    log.LogWarning($"Probe failed: {name}: {e.GetType().Name}: {e.Message}");
                }
            }

            Note($"hooked {hooked}/{targets.Count}");
        }

        /// <summary>Writes to the BepInEx log (overwritten every launch) and to this session's own file.</summary>
        public static void Note(string line)
        {
            _log?.LogInfo(line);
            _session?.WriteLine(line);
        }

        // Must never change the game: no ref parameters, no return value, every exception swallowed.
        private static void Prefix(MethodBase __originalMethod, object __instance, object[] __args)
        {
            try
            {
                var name = $"{__originalMethod.DeclaringType?.Name}.{__originalMethod.Name}";
                var now = Clock.Elapsed.TotalSeconds;
                var instance = Describe(__instance);
                var first = __args == null || __args.Length == 0 ? "" : Describe(__args[0]);
                var key = ProbeKey.For(name, __originalMethod.GetParameters().Length, instance, first);
                int suppressed;
                lock (Sync)
                {
                    if (!Gate.ShouldLog(key, now, out suppressed)) return;
                }

                var args = __args == null ? "" : string.Join(", ", __args.Select(Describe));
                Note(string.Format(CultureInfo.InvariantCulture, "PROBE {0:F2} {1} obj={2} args=[{3}] (+{4})",
                    now, name, instance, args, suppressed));
            }
            catch (Exception e)
            {
                try { _log.LogWarning($"Probe logging error: {e.GetType().Name}: {e.Message}"); }
                catch { /* logging must not take the game down */ }
            }
        }

        // Position matters for the findings: it tells background and foreground platforms apart.
        private static string DescribeComponent(UnityEngine.Component component)
        {
            var p = component.transform.position;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1}@({2:F1},{3:F1},{4:F1})",
                component.GetIl2CppType().Name, component.gameObject.name, p.x, p.y, p.z);
        }

        private static string Describe(object value)
        {
            try
            {
                switch (value)
                {
                    case null:
                        return "null";
                    case global::TakeDamageMessage damage:
                        return $"{value.GetType().Name}(damage={damage.Type}, shootZ={damage.IsShootZ})";
                    case UnityEngine.Component component:
                        return DescribeComponent(component);
                    case UnityEngine.Vector3 v:
                        return string.Format(CultureInfo.InvariantCulture, "({0:F2},{1:F2},{2:F2})", v.x, v.y, v.z);
                    case string or bool or int or float or double or Enum:
                        return Convert.ToString(value, CultureInfo.InvariantCulture);
                    case Il2CppObjectBase proxy:
                        // Interface-typed values (IDamageReceiver and the like): look up what is really behind them.
                        var behind = proxy.TryCast<UnityEngine.Component>();
                        return behind == null ? value.GetType().Name : DescribeComponent(behind);
                    default:
                        return value.GetType().Name;
                }
            }
            catch (Exception e)
            {
                return $"<{e.GetType().Name}>";
            }
        }
    }
}
