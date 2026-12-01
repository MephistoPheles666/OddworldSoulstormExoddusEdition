using System.Text.RegularExpressions;

namespace ExoddusMod.Core
{
    /// <summary>
    /// With one-tap actions on, the game's tips must not ask the player to hold a key for what one press now does.
    /// Only those actions are reworded; where holding really is needed (levers, talking to everyone) the words stay.
    /// </summary>
    public static class PromptWording
    {
        // "hold", then nothing but a key (an icon, [E], <b>E</b> or a short name), then one of the one-tap actions.
        private static readonly Regex HoldForOneTapAction = new Regex(
            @"\bhold\b(?=(?:\s|<[^>]*>|\[[^\]]*\])*(?:(?-i:[A-Z0-9]{1,6})(?:\s|<[^>]*>)+)?to\s+(?:continue|close|dismiss|tie|untie|pickpocket|heal|cure)\b)",
            RegexOptions.IgnoreCase);

        public static string OneTap(string text) => HoldForOneTapAction.Replace(text, match =>
        {
            var written = match.Value;
            if (written == written.ToUpperInvariant()) return "PRESS";
            return char.IsUpper(written[0]) ? "Press" : "press";
        });
    }
}
