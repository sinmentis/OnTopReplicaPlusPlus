using System;
using System.Windows.Forms;
using OnTopReplica.Properties;
using OnTopReplica.StartupOptions;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Tray application: owns the TV remote and, on demand, the classic clone window.
    /// The application menu lives here and in the remote's toolbar, never over the mirror.
    /// </summary>
    sealed class TrayApp : ApplicationContext {

        readonly NotifyIcon _icon;
        readonly ContextMenuStrip _menu;
        readonly ToolStripMenuItem _stopItem;
        readonly ToolStripMenuItem _openItem;
        readonly ToolStripMenuItem _classicItem;
        readonly ToolStripMenuItem _exitItem;
        readonly RemoteForm _remote;
        readonly Func<Options, MainForm> _createClassic;

        MainForm _classic;
        bool _exiting;

        public TrayApp(Options startupOptions, bool openClassic, Func<Options, MainForm> createClassic) {
            _createClassic = createClassic;

            _remote = new RemoteForm();
            _remote.ClassicRequested += (s, e) => OpenClassic(null);
            _remote.ExitRequested += (s, e) => Exit();
            _remote.CastingChanged += (s, e) => UpdateMenu();

            _openItem = new ToolStripMenuItem(null, null, (s, e) => _remote.ShowRemote()) {
                Font = new System.Drawing.Font(System.Drawing.SystemFonts.MenuFont, System.Drawing.FontStyle.Bold)
            };
            _stopItem = new ToolStripMenuItem(null, null, (s, e) => _remote.StopCasting(null));
            _classicItem = new ToolStripMenuItem(null, null, (s, e) => OpenClassic(null));
            _exitItem = new ToolStripMenuItem(null, null, (s, e) => Exit());
            _menu = new ContextMenuStrip();
            _menu.Items.AddRange(new ToolStripItem[] {
                _openItem, _stopItem, new ToolStripSeparator(), _classicItem, new ToolStripSeparator(), _exitItem
            });
            ThemeManager.ApplyMenuRenderer(_menu);
            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;

            _icon = new NotifyIcon {
                Icon = Resources.new_flat_icon,
                ContextMenuStrip = _menu,
                Visible = true
            };
            _icon.MouseClick += (s, e) => {
                if (e.Button == MouseButtons.Left)
                    _remote.ShowRemote();
            };

            ApplyStrings();
            Localization.LanguageChanged += Localization_LanguageChanged;
            UpdateMenu();

            if (openClassic)
                OpenClassic(startupOptions);
            else
                _remote.ShowRemote();

            //Created even when hidden: the update manager marshals through it
            _remote.CreateControl();
            var _ = _remote.Handle;
        }

        /// <summary>The form update checks marshal through.</summary>
        public Form UpdateHost {
            get { return _remote; }
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e) {
            ThemeManager.ApplyMenuRenderer(_menu);
        }

        private void Localization_LanguageChanged(object sender, EventArgs e) {
            ApplyStrings();
        }

        private void ApplyStrings() {
            _icon.Text = Strings.TrayTooltip;
            _openItem.Text = Strings.TrayOpenRemote;
            _stopItem.Text = Strings.TrayStop;
            _classicItem.Text = Strings.TrayClassic;
            _exitItem.Text = Strings.TrayExit;
        }

        private void UpdateMenu() {
            _stopItem.Visible = _remote.IsCasting;
        }

        private void OpenClassic(Options options) {
            if (_classic != null && !_classic.IsDisposed) {
                _classic.EnsureMainFormVisible();
                return;
            }

            _classic = _createClassic(options);
            _classic.FormClosed += (s, e) => {
                Program.PersistMainFormState((MainForm)s);
                _classic = null;
            };
            _classic.Show();
        }

        private void Exit() {
            if (_exiting)
                return;
            _exiting = true;

            _remote.StopCasting(null);
            if (_classic != null && !_classic.IsDisposed)
                _classic.Close();

            _remote.AllowClose();
            _remote.Close();
            ExitThread();
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
                Localization.LanguageChanged -= Localization_LanguageChanged;
                _icon.Visible = false;
                _icon.Dispose();
                _menu.Dispose();
                _remote.Dispose();
            }
            base.Dispose(disposing);
        }

    }

}
