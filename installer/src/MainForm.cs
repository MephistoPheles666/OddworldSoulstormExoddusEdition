using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace ExoddusSetup
{
    /// <summary>One window, four pages: the start, the terms, the uninstall question and the outcome.</summary>
    public sealed class MainForm : Form
    {
        public enum Page { Start, Terms, Uninstall, Result }

        private const int Wide = 760, Tall = 640, CoverTall = 428, Edge = 16;

        private readonly PictureBox _cover = new PictureBox();
        private readonly Panel _start = new Panel(), _terms = new Panel(), _uninstall = new Panel(), _result = new Panel();
        private readonly ComboBox _language = new ComboBox();
        private readonly Label _languageLabel = new Label(), _folderLabel = new Label(), _devBuild = new Label(),
            _termsTitle = new Label(), _uninstallText = new Label(), _resultText = new Label();
        private readonly TextBox _folder = new TextBox(), _termsText = new TextBox();
        private readonly Button _browse = new Button(), _next = new Button(), _back = new Button(), _install = new Button(),
            _back2 = new Button(), _remove = new Button(), _close = new Button();
        private readonly RadioButton _installChoice = new RadioButton(), _uninstallChoice = new RadioButton();
        private readonly CheckBox _accept = new CheckBox();
        private readonly bool _releasable;
        private Texts _t;

        public MainForm(Stream cover, bool releasable, string gameFolder)
        {
            _releasable = releasable;
            _t = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "hu" ? Texts.Hungarian : Texts.English;

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(Wide, Tall);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.75f);
            BackColor = Color.FromArgb(24, 22, 24);
            ForeColor = Color.Gainsboro;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            _cover.SetBounds(0, 0, Wide, CoverTall);
            _cover.SizeMode = PictureBoxSizeMode.Zoom;
            if (cover != null) _cover.Image = new Bitmap(cover);
            Controls.Add(_cover);

            BuildStart();
            BuildTerms();
            BuildUninstall();
            BuildResult();
            ResumeLayout(false);

            _folder.Text = gameFolder ?? "";
            Apply();
            Show(Page.Start);
        }

        private static void Place(Control control, int x, int y, int width, int height, Panel on)
        {
            control.SetBounds(x, y, width, height);
            on.Controls.Add(control);
        }

        private static void Style(Button button, int x, int y, Panel on)
        {
            Place(button, x, y, 120, 32, on);
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Color.FromArgb(70, 52, 30);
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderColor = Color.FromArgb(190, 140, 60);
        }

        private void Add(Panel panel, int top)
        {
            panel.SetBounds(0, top, Wide, Tall - top);
            Controls.Add(panel);
        }

        private void BuildStart()
        {
            Add(_start, CoverTall);
            Place(_folderLabel, Edge, 14, 400, 20, _start);
            Place(_folder, Edge, 38, 600, 26, _start);
            _folder.ReadOnly = true;
            Style(_browse, 624, 35, _start);
            Place(_installChoice, Edge, 76, 340, 24, _start);
            Place(_uninstallChoice, Edge, 102, 340, 24, _start);
            _installChoice.Checked = true;
            Place(_devBuild, Edge, 134, 600, 20, _start);
            _devBuild.ForeColor = Color.Orange;
            Place(_languageLabel, Edge, 171, 62, 20, _start);
            Place(_language, 80, 167, 130, 26, _start);
            _language.DropDownStyle = ComboBoxStyle.DropDownList;
            _language.Items.AddRange(new object[] { "Magyar", "English" });
            _language.SelectedIndex = _t == Texts.Hungarian ? 0 : 1;
            _language.SelectedIndexChanged += delegate
            {
                _t = _language.SelectedIndex == 0 ? Texts.Hungarian : Texts.English;
                Apply();
            };
            Style(_next, 624, 164, _start);
            _browse.Click += delegate { Browse(); };
            _next.Click += delegate { Next(); };
        }

        private void BuildTerms()
        {
            Add(_terms, 0);
            Place(_termsTitle, Edge, 14, 700, 28, _terms);
            _termsTitle.Font = new Font("Segoe UI", 13f, FontStyle.Bold);
            Place(_termsText, Edge, 50, Wide - 2 * Edge, 500, _terms);
            _termsText.Multiline = true;
            _termsText.ReadOnly = true;
            _termsText.ScrollBars = ScrollBars.Vertical;
            _termsText.BackColor = Color.FromArgb(36, 33, 36);
            _termsText.ForeColor = Color.Gainsboro;
            Place(_accept, Edge, 560, 500, 24, _terms);
            Style(_back, Edge, 592, _terms);
            Style(_install, 624, 592, _terms);
            _accept.CheckedChanged += delegate { _install.Enabled = _accept.Checked; };
            _back.Click += delegate { Show(Page.Start); };
            _install.Click += delegate { Run(true); };
        }

        private void BuildUninstall()
        {
            Add(_uninstall, CoverTall);
            Place(_uninstallText, Edge, 12, Wide - 2 * Edge, 145, _uninstall);
            Style(_back2, Edge, 164, _uninstall);
            Style(_remove, 624, 164, _uninstall);
            _back2.Click += delegate { Show(Page.Start); };
            _remove.Click += delegate { Run(false); };
        }

        private void BuildResult()
        {
            Add(_result, CoverTall);
            Place(_resultText, Edge, 12, Wide - 2 * Edge, 145, _result);
            Style(_close, 624, 164, _result);
            _close.Click += delegate { Close(); };
        }

        private void Apply()
        {
            Text = _t.Window;
            _languageLabel.Text = _t.Language;
            _folderLabel.Text = _t.GameFolder;
            _browse.Text = _t.Browse;
            _installChoice.Text = _t.Install;
            _uninstallChoice.Text = _t.Uninstall;
            _next.Text = _t.Next;
            _devBuild.Text = _releasable ? "" : _t.DevBuild;
            _termsTitle.Text = _t.TermsTitle;
            _termsText.Text = _t.Terms.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _accept.Text = _t.Accept;
            _back.Text = _t.Back;
            _back2.Text = _t.Back;
            _install.Text = _t.DoInstall;
            _uninstallText.Text = _t.UninstallInfo;
            _remove.Text = _t.DoUninstall;
            _close.Text = _t.Close;
        }

        public void Show(Page page)
        {
            _cover.Visible = page != Page.Terms;
            _start.Visible = page == Page.Start;
            _terms.Visible = page == Page.Terms;
            _uninstall.Visible = page == Page.Uninstall;
            _result.Visible = page == Page.Result;
            if (page == Page.Terms)
            {
                _accept.Checked = false;
                _install.Enabled = false;
                _termsText.Select(0, 0);
            }
        }

        /// <summary>Asks for the folder when the search found nothing.</summary>
        public void AskForTheGame()
        {
            if (GameLocator.IsGameFolder(_folder.Text)) return;
            MessageBox.Show(this, _t.NotFound, _t.Window, MessageBoxButtons.OK, MessageBoxIcon.Information);
            Browse();
        }

        private void Browse()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = _t.PickTitle;
                dialog.Filter = _t.PickFilter;
                dialog.CheckFileExists = true;
                if (Directory.Exists(_folder.Text)) dialog.InitialDirectory = _folder.Text;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var folder = Path.GetDirectoryName(dialog.FileName);
                if (GameLocator.IsGameFolder(folder)) _folder.Text = folder;
                else Warn(_t.NotTheGame);
            }
        }

        private void Warn(string text)
        {
            MessageBox.Show(this, text, _t.Window, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private bool Ready()
        {
            if (!GameLocator.IsGameFolder(_folder.Text)) { Warn(_t.NotFoundShort); return false; }
            if (Process.GetProcessesByName("soulstorm").Length > 0) { Warn(_t.GameRunning); return false; }
            return true;
        }

        private void Next()
        {
            if (Ready()) Show(_installChoice.Checked ? Page.Terms : Page.Uninstall);
        }

        private void Run(bool install)
        {
            if (!Ready()) return;
            try
            {
                Cursor = Cursors.WaitCursor;
                var setup = new Installer(_folder.Text, install ? ReadPayload() : new Dictionary<string, byte[]>());
                var keepForeign = false;
                if (install && setup.State() == LoaderState.Foreign)
                {
                    if (MessageBox.Show(this, _t.ForeignLoader, _t.Window, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    keepForeign = true;
                }

                var backups = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "ExoddusMod mentés-másolatok");
                var copy = SaveBackup.Run(SaveBackup.DefaultSaveFolder(), backups, DateTime.Now);

                string outcome;
                if (install)
                {
                    setup.Install(keepForeign);
                    outcome = keepForeign ? _t.InstallDoneKeptLoader : _t.InstallDone;
                }
                else
                {
                    var result = setup.Uninstall();
                    outcome = result == UninstallResult.Everything ? _t.RemovedEverything
                        : result == UninstallResult.ModOnly ? _t.RemovedModOnly : _t.NotInstalled;
                }
                _resultText.Text = outcome + "\n\n" + (copy == null ? _t.NoSaves : _t.Backup + copy);
                Show(Page.Result);
            }
            catch (UnauthorizedAccessException e)
            {
                OfferAdministrator(e);
            }
            catch (Exception e)
            {
                Warn(_t.Failed + e.Message);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void OfferAdministrator(Exception e)
        {
            if (MessageBox.Show(this, _t.NeedAdmin, _t.Window, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                Warn(_t.Failed + e.Message);
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true, Verb = "runas" });
                Close();
            }
            catch (Exception again)
            {
                Warn(_t.Failed + again.Message);
            }
        }

        private static IDictionary<string, byte[]> ReadPayload()
        {
            using (var zip = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            {
                if (zip == null) throw new InvalidOperationException("The installer has no package inside.");
                return Payload.Read(zip);
            }
        }
    }
}
