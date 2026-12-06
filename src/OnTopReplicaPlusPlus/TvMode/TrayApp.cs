using System;
using System.Windows.Forms;
using OnTopReplica.Properties;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Tray application: owns the app's single window (the remote) and the tray icon.
    /// </summary>
    sealed class TrayApp : ApplicationContext {

        readonly NotifyIcon _icon;
        readonly ContextMenuStrip _menu;
        readonly ToolStripMenuItem _stopItem;
        readonly ToolStripMenuItem _openItem;
        readonly ToolStripMenuItem _exitItem;
        readonly RemoteForm _remote;

        bool _exiting;

        public TrayApp() {
            _remote = new RemoteForm();
            _remote.ExitRequested += (s, e) => Exit();
            _remote.CastingChanged += (s, e) => UpdateMenu();

            _openItem = new ToolStripMenuItem(null, null, (s, e) => _remote.ShowRemote()) {
                Font = new System.Drawing.Font(System.Drawing.SystemFonts.MenuFont, System.Drawing.FontStyle.Bold)
            };
            _stopItem = new ToolStripMenuItem(null, null, (s, e) => _remote.Stop());
            _exitItem = new ToolStripMenuItem(null, null, (s, e) => Exit());
            _menu = new ContextMenuStrip();
            _menu.Items.AddRange(new ToolStripItem[] { _openItem, _stopItem, new ToolStripSeparator(), _exitItem });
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

            _remote.ShowRemote();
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
            _exitItem.Text = Strings.TrayExit;
        }

        private void UpdateMenu() {
            _stopItem.Visible = _remote.IsActive;
        }

        private void Exit() {
            if (_exiting)
                return;
            _exiting = true;

            _remote.Stop();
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
