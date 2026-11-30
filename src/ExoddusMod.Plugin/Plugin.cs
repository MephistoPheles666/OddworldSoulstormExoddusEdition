using System;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using ExoddusMod.Core;
using HarmonyLib;

namespace ExoddusMod.Plugin
{
    [BepInPlugin(Guid, Name, Version)]
    public class ExoddusPlugin : BasePlugin
    {
        public const string Guid = "local.exoddusmod";
        public const string Name = "ExoddusMod";
        public const string Version = "0.1.0";

        public override void Load()
        {
            Log.LogInfo($"{Name} {Version} loaded");
            var folder = Path.GetDirectoryName(typeof(ExoddusPlugin).Assembly.Location) ?? "";
            var session = OpenSessionLog(folder);
            InstallProbes(folder, session);
            InstallTestKeys();
        }

        private SessionLog OpenSessionLog(string folder)
        {
            try
            {
                var session = SessionLog.Create(Path.Combine(folder, "logs"), DateTime.Now);
                Log.LogInfo($"Session log: {session.Path}");
                return session;
            }
            catch (Exception e)
            {
                Log.LogWarning($"No session log: {e.Message}");
                return null;
            }
        }

        private void InstallTestKeys()
        {
            try
            {
                AddComponent<TestKeys>();
            }
            catch (Exception e)
            {
                Log.LogError($"Test keys unavailable: {e}");
            }
        }

        private void InstallProbes(string folder, SessionLog session)
        {
            var path = Path.Combine(folder, "probes.txt");
            if (!File.Exists(path))
            {
                Log.LogWarning($"No probe list: {path}");
                return;
            }

            try
            {
                var targets = ProbeList.Parse(File.ReadAllLines(path), Log.LogWarning);
                Probe.Install(new Harmony(Guid), targets, Log, session);
            }
            catch (Exception e)
            {
                Log.LogError($"Probe setup failed: {e}");
            }
        }
    }
}
