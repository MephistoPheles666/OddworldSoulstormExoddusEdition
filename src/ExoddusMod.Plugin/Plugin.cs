using System;
using System.IO;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using ExoddusMod.Core;
using ExoddusMod.Plugin.Features;
using HarmonyLib;

namespace ExoddusMod.Plugin
{
    [BepInPlugin(Guid, Name, Version)]
    public class ExoddusPlugin : BasePlugin
    {
        public const string Guid = "local.exoddusmod";
        public const string Name = "ExoddusMod";
        public const string Version = "1.0.0";

        public override void Load()
        {
            Log.LogInfo($"{Name} {Version} loaded");
            var folder = Path.GetDirectoryName(typeof(ExoddusPlugin).Assembly.Location) ?? "";
            // For finding faults only: a session file, notes in the BepInEx log and the read-only call probes.
            var logging = Config.Bind("Diagnostics", "Logging", false,
                "Write detailed diagnostic logs. Only needed to investigate a problem.").Value;
            Probe.Attach(logging ? Log : null, logging ? OpenSessionLog(folder) : null);
            Toggles.Bind(Config);
            BrewFart.Bind(Config);
            DistantSligWalk.Bind(Config);
            DistantSligCamera.Bind(Config);
            MovementWatch.Bind(Config);
            InstallFeatures();
            if (logging) InstallProbes(folder);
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
                AddComponent<AimMarker>();
                AddComponent<CheatHud>();
                if (KeyboardPromptIcons.Installed) AddComponent<KeyboardPictures>();
            }
            catch (Exception e)
            {
                Log.LogError($"Test keys unavailable: {e}");
            }
        }

        private void InstallFeatures()
        {
            var harmony = new Harmony(Guid + ".features");
            var skip = Feature(harmony, "SkipAnyCutscene", "Every cutscene and video can be skipped with one tap of Space.",
                CutsceneSkip.Install);
            var tap = Feature(harmony, "TapInsteadOfHold", "One tap for tying, pickpocketing, untying, healing and for closing help windows.",
                TapInsteadOfHold.Install);
            var mines = Feature(harmony, "MinesExplodeOnAnyHit", "Flying mines explode when hit by any thrown object or by gunfire.",
                FlyingMines.Install);
            var auto = Feature(harmony, "AutoPossession", "Chanting possesses the nearest slig visible on screen, on any platform.",
                AutoPossession.Install);

            Feature(harmony, "ZapperProof", "With F7 invincibility on, zapper orbs and Greeters cannot harm you.",
                ZapperProof.Install);
            var orbs = Feature(harmony, "ZapperOrbsDestructible",
                "Zapper orbs can be destroyed with thrown explosives, other blasts, bullets and the flamethrower.",
                ZapperOrbs.Install);
            var items = Feature(harmony, "BigStacksAndKeptItems",
                "Up to 99 of an item, and Abe keeps what he carries from level to level.", ItemKeeper.Install);
            var keys = Feature(harmony, "KeyboardPrompts", "Tooltips show keyboard keys while you use the keyboard.",
                KeyboardPromptIcons.Install);

            var gas = Feature(harmony, "PossessableBrewFarts", "Drink Brew, steer the orb into its gas cloud and hold Chant again to detonate it.", BrewFart.Install);

            // The help lists only what is really running, with the state the switches are in now.
            MenuHelp.Lines = () => HelpText.Lines(skip, tap, mines, auto, Toggles.Status(), keys, orbs, items, gas, BrewFart.DrinkKey, DistantSligWalk.Enabled);
            Feature(harmony, "MenuHelp", "Lists the mod's controls on the main menu and the pause menu.", MenuHelp.Install);
        }

        // Each feature installs on its own: a failure in one leaves the others working.
        private bool Feature(Harmony harmony, string key, string description, Action<Harmony> install)
        {
            try
            {
                if (!Config.Bind("Features", key, true, description).Value)
                {
                    Probe.Note($"FEATURE {key}: off in config");
                    return false;
                }
                install(harmony);
                Probe.Note($"FEATURE {key}: installed");
                return true;
            }
            catch (Exception e)
            {
                Log.LogError($"FEATURE {key} failed to install: {e}");
                return false;
            }
        }

        private void InstallProbes(string folder)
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
                Probe.Install(new Harmony(Guid), targets, Log);
            }
            catch (Exception e)
            {
                Log.LogError($"Probe setup failed: {e}");
            }
        }
    }
}
