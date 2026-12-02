using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace ExoddusMod.Core
{
    public readonly record struct HelpLine(string Key, string Text);

    /// <summary>The state of the mod's switches and cheats right now.</summary>
    public readonly record struct ModStatus(float Speed, bool Invincible, bool OneTap, bool SkipAny, bool Hud,
        bool KeepItems = false);

    /// <summary>What is switched on, for the short list at the top of the screen during play.</summary>
    public static class HudText
    {
        public static IReadOnlyList<string> Active(ModStatus status)
        {
            var active = new List<string>();
            if (!status.Hud) return active;
            if (status.Speed != 1f) active.Add($"SPEED x{status.Speed}");
            if (status.Invincible) active.Add("INVINCIBLE");
            if (status.OneTap) active.Add("ONE-TAP ACTIONS");
            if (status.SkipAny) active.Add("SKIP ANY CUTSCENE");
            if (status.KeepItems) active.Add("99 STACKS, ITEMS KEPT");
            return active;
        }
    }

    /// <summary>The on-screen list of what the mod adds. Written in English, like the game's own menus.</summary>
    public static class HelpText
    {
        public const string Title = "MOD CONTROLS";

        // Colours picked to sit with the game's menus: gold for keys (as in its counters), muted grey for text.
        private const string TitleColour = "#FFFFFF";
        private const string KeyColour = "#F2C43C";
        private const string TextColour = "#A8A8A8";

        public static IReadOnlyList<HelpLine> Lines(bool skip, bool tap, bool mines, bool auto, ModStatus status,
            bool keys = false, bool orbs = false, bool items = false, bool gas = false, string drinkKey = "F1", bool backgroundWalk = false)
        {
            var lines = new List<HelpLine>();
            if (gas) lines.Add(new HelpLine(drinkKey, "Drink Brew; orb into gas, hold Chant: boom"));
            if (tap) lines.Add(new HelpLine("F2", $"One-tap actions: {OnOff(status.OneTap)}"));
            if (skip) lines.Add(new HelpLine("F3", $"Skip any cutscene: {OnOff(status.SkipAny)}"));
            lines.Add(new HelpLine("F4", $"Show mod info: {OnOff(status.Hud)}"));
            if (items) lines.Add(new HelpLine("F5", $"99 per stack, keep items: {OnOff(status.KeepItems)}"));
            lines.Add(new HelpLine("F6", "Give all items (x10)"));
            lines.Add(new HelpLine("F7", $"Invincible, zapper-proof: {OnOff(status.Invincible)}"));
            lines.Add(new HelpLine("F8 / F9", "Previous / next checkpoint"));
            lines.Add(new HelpLine("F10", $"Game speed: x{status.Speed} (x1/x2/x5/x10)"));
            if (skip) lines.Add(new HelpLine("SPACE", "Skip cutscene or video (one tap)"));
            if (tap) lines.Add(new HelpLine("ONE TAP", "Tie, pickpocket, untie, heal, close help"));
            if (mines) lines.Add(new HelpLine("FLYING MINES", "Explode when hit by throws or shots"));
            if (orbs) lines.Add(new HelpLine("ZAPPER ORBS", "Explosives, flames, brew + flare, your slig"));
            if (auto)
            {
                if (backgroundWalk) lines.Add(new HelpLine("A / D", "Background slig: walk on safe platforms"));
                lines.Add(new HelpLine("CHANT", "Steer orb; auto: background sligs only"));
                lines.Add(new HelpLine("RMB / S+RMB", "Distant slig: aim aside / near platform"));
            }
            if (keys) lines.Add(new HelpLine("PROMPTS", "Keyboard keys while you use the keyboard"));
            return lines;
        }

        /// <summary>
        /// The menus carry the full list for as long as their own first page is up; F4 hides it together with the
        /// list at the top of the screen.
        /// </summary>
        public static bool ShownInMenu(bool menuRoot, ModStatus status) => menuRoot && status.Hud;

        /// <summary>Two columns for the low, wide space on the main menu; the first takes the odd line.</summary>
        public static (IReadOnlyList<HelpLine> First, IReadOnlyList<HelpLine> Second) Columns(IReadOnlyList<HelpLine> lines)
        {
            var half = (lines.Count + 1) / 2;
            return (lines.Take(half).ToList(), lines.Skip(half).ToList());
        }

        /// <summary>TextMeshPro rich text: the title, then one entry per line.</summary>
        public static string Render(string title, IEnumerable<HelpLine> lines)
        {
            var rows = new[] { $"<color={TitleColour}>{title}</color>" }.Concat(lines.Select(line =>
                $"<color={KeyColour}>{line.Key}</color><indent=32%><color={TextColour}>{line.Text}</color></indent>"));
            return string.Join("\n", rows);
        }

        /// <summary>The same text without its colours, for the black copies that outline it.</summary>
        public static string Plain(string rendered) => Regex.Replace(rendered, "</?color[^>]*>", "");

        private static string OnOff(bool value) => value ? "ON" : "OFF";
    }
}
