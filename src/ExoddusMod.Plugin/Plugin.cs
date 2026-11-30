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
            InstallProbes();
        }

        private void InstallProbes()
        {
            var path = Path.Combine(Path.GetDirectoryName(typeof(ExoddusPlugin).Assembly.Location) ?? "", "probes.txt");
            if (!File.Exists(path))
            {
                Log.LogWarning($"No probe list: {path}");
                return;
            }

            try
            {
                var targets = ProbeList.Parse(File.ReadAllLines(path), Log.LogWarning);
                Probe.Install(new Harmony(Guid), targets, Log);
            }
            catch (Exception e)
            {
                Log.LogError($"Probe setup failed: {e}");
            }
        }
    }
}
