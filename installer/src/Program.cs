using System;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyTitle("ExoddusMod Setup")]
[assembly: AssemblyProduct("ExoddusMod")]
[assembly: AssemblyDescription("Unofficial fan mod installer for Oddworld: Soulstorm Enhanced Edition")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace ExoddusSetup
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var assembly = Assembly.GetExecutingAssembly();
            using (var cover = assembly.GetManifestResourceStream("cover.jpg"))
            {
                var releasable = assembly.GetManifestResourceInfo("releasable") != null;
                var form = new MainForm(cover, releasable, GameLocator.Find(GameLocator.SteamRoots()));
                form.Shown += delegate { form.AskForTheGame(); };
                Application.Run(form);
            }
        }
    }
}
