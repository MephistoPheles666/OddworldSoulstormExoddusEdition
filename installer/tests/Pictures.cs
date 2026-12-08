using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using ExoddusSetup;

// Draws each page to a picture from a window placed off screen, so the layout can be looked at.
internal sealed class Pictures
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        foreach (var language in new[] { "hu-HU", "en-US" })
        {
            System.Threading.Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(language);
            using (var cover = File.OpenRead(args[0]))
            using (var form = new MainForm(cover, args[2] == "True", @"C:\Program Files (x86)\Steam\steamapps\common\Oddworld Soulstorm"))
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-4000, -4000);
                form.ShowInTaskbar = false;
                ShowWindow(form.Handle, 4);   // shown without being activated
                form.Visible = true;
                foreach (MainForm.Page page in Enum.GetValues(typeof(MainForm.Page)))
                {
                    form.Show(page);
                    Application.DoEvents();
                    using (var picture = new Bitmap(form.Width, form.Height))
                    {
                        form.DrawToBitmap(picture, new Rectangle(0, 0, form.Width, form.Height));
                        picture.Save(Path.Combine(args[1], language.Substring(0, 2) + "-" + page + ".png"), ImageFormat.Png);
                    }
                }
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr window, int command);
}
