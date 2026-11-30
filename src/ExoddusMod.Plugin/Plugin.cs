using BepInEx;
using BepInEx.Unity.IL2CPP;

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
        }
    }
}
