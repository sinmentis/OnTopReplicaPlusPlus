using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.Properties;
using OnTopReplica.Theming;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// One-time setup of the tab audio extension in a browser. Each step shows live whether it is
    /// done, from what the extension reports through <see cref="TabAudioBridge"/>.
    /// </summary>
    sealed class TabAudioSetupForm : Form {

        static TabAudioSetupForm _open;

        /// <summary>Shows the guide, for a given browser if known.</summary>
        public static void ShowGuide(IWin32Window owner, string browserPath) {
            if (_open == null || _open.IsDisposed) {
                _open = new TabAudioSetupForm();
                _open.Show(owner);
            }
            _open.SelectBrowser(browserPath);
            _open.Activate();
        }

        sealed class Step {
            public Label Title;
            public Label State;
            public Label Text;
            public FlowLayoutPanel Buttons;
        }

        const int ContentWidth = 470;

        readonly Label _intro;
        readonly Label _browserLabel;
        readonly ComboBox _browser;
        readonly Label _noBrowser;
        readonly Step _install, _devices, _shortcut;
        readonly Button _openExtensions, _openFolder, _openPermissions, _openShortcuts;
        readonly Label _ready;
        readonly Button _close;
        readonly Timer _poll;

        private TabAudioSetupForm() {
            Icon = Resources.new_flat_icon;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = new Font("Segoe UI", 9.75f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var layout = new FlowLayoutPanel {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(20, 16, 20, 16)
            };

            _intro = Wrapped(new Padding(0, 0, 0, 12));

            var browserRow = Row(new Padding(0, 0, 0, 6));
            _browserLabel = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 6, 0) };
            _browser = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
            foreach (var browser in TabAudioBrowsers.Installed())
                _browser.Items.Add(browser);
            _browser.SelectedIndexChanged += (s, e) => { Query(); RefreshState(); };
            browserRow.Controls.Add(_browserLabel);
            browserRow.Controls.Add(_browser);
            _noBrowser = Wrapped(new Padding(0, 0, 0, 6));
            _noBrowser.Visible = _browser.Items.Count == 0;

            _openExtensions = NewButton(() => TabAudioBrowsers.OpenUrl(Selected, TabAudioBrowsers.StoreUrl));
            _openFolder = NewButton(() => {
                CopyFolderPath();
                TabAudioBrowsers.OpenPage(Selected, TabAudioBrowsers.ExtensionsPage);
                Shell.Execute(TabAudioRegistration.ExtensionFolder);
            });
            _openPermissions = NewButton(() => TabAudioBrowsers.OpenPage(Selected,
                TabAudioBrowsers.PermissionsPage(TabAudioBridge.Instance?.StatusOf(Selected.Path)?.ExtensionId)));
            _openShortcuts = NewButton(() => TabAudioBrowsers.OpenPage(Selected, TabAudioBrowsers.ShortcutsPage));

            _install = NewStep(_openExtensions, _openFolder);
            _devices = NewStep(_openPermissions);
            _shortcut = NewStep(_openShortcuts);

            _ready = Wrapped(new Padding(0, 8, 0, 0));
            _ready.Font = new Font("Segoe UI Semibold", 9.75f);

            _close = new Button { AutoSize = true, MinimumSize = new Size(88, 30), Anchor = AnchorStyles.Right, Margin = new Padding(0, 14, 0, 0), DialogResult = DialogResult.OK };
            _close.Click += (s, e) => Close();
            var buttonRow = new Panel { Width = ContentWidth, Height = 0, AutoSize = true, Margin = new Padding(0) };
            buttonRow.Controls.Add(_close);
            CancelButton = _close;

            layout.Controls.Add(_intro);
            layout.Controls.Add(browserRow);
            layout.Controls.Add(_noBrowser);
            foreach (var step in new[] { _install, _devices, _shortcut }) {
                var header = Row(new Padding(0, 10, 0, 2));
                header.Controls.Add(step.Title);
                header.Controls.Add(step.State);
                layout.Controls.Add(header);
                layout.Controls.Add(step.Text);
                layout.Controls.Add(step.Buttons);
            }
            layout.Controls.Add(_ready);
            layout.Controls.Add(buttonRow);
            Controls.Add(layout);

            _poll = new Timer { Interval = 2000 };
            _poll.Tick += (s, e) => Query();

            ApplyStrings();
            if (_browser.Items.Count > 0)
                _browser.SelectedIndex = 0;
            Localization.LanguageChanged += Localization_LanguageChanged;
            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
            if (TabAudioBridge.Instance != null)
                TabAudioBridge.Instance.Changed += Bridge_Changed;
        }

        private TabAudioBrowsers.Browser Selected => _browser.SelectedItem as TabAudioBrowsers.Browser;

        private void SelectBrowser(string path) {
            var browser = TabAudioBrowsers.FromPath(path);
            if (browser == null)
                return;
            var match = _browser.Items.Cast<TabAudioBrowsers.Browser>().FirstOrDefault(b => b.Scheme == browser.Scheme);
            if (match == null) {
                _browser.Items.Add(browser);
                match = browser;
                _noBrowser.Visible = false;
            }
            _browser.SelectedItem = match;
        }

        private static Label Wrapped(Padding margin) {
            return new Label { AutoSize = true, MaximumSize = new Size(ContentWidth, 0), Margin = margin };
        }

        private static FlowLayoutPanel Row(Padding margin) {
            return new FlowLayoutPanel {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = margin
            };
        }

        private Button NewButton(Action action) {
            var button = new Button { AutoSize = true, MinimumSize = new Size(0, 30), Margin = new Padding(0, 4, 8, 0) };
            button.Click += (s, e) => {
                if (Selected != null)
                    action();
                _poll.Start();
            };
            return button;
        }

        private static Step NewStep(params Button[] buttons) {
            var step = new Step {
                Title = new Label { AutoSize = true, Font = new Font("Segoe UI Semibold", 10.5f), Margin = new Padding(0, 0, 10, 0) },
                State = new Label { AutoSize = true, Margin = new Padding(0, 2, 0, 0) },
                Text = Wrapped(new Padding(0, 0, 0, 0)),
                Buttons = Row(new Padding(0))
            };
            step.Buttons.Controls.AddRange(buttons);
            return step;
        }

        private static void CopyFolderPath() {
            try {
                Clipboard.SetText(TabAudioRegistration.ExtensionFolder);
            }
            catch (Exception ex) {
                Log.WriteException("Unable to copy the extension folder", ex);
            }
        }

        private static void Query() {
            TabAudioBridge.Instance?.RequestStatus();
        }

        private void RefreshState() {
            var browser = Selected;
            var status = browser == null ? null : TabAudioBridge.Instance?.StatusOf(browser.Path);

            bool installed = status != null;
            bool devices = installed && status.DevicesVisible;
            bool shortcut = installed && TabAudioBrowsers.ParseShortcut(status.Shortcut) != null;

            SetState(_install, installed, installed ? Strings.TabAudioStepDone : Strings.TabAudioStepWaiting);
            SetState(_devices, devices, devices ? Strings.TabAudioStepDone : installed ? Strings.TabAudioStepWaiting : Strings.TabAudioStepUnknown);
            SetState(_shortcut, shortcut, shortcut ? string.Format(Strings.TabAudioStepShortcut, status.Shortcut)
                : installed ? Strings.TabAudioStepWaiting : Strings.TabAudioStepUnknown);
            _ready.Visible = installed && devices && shortcut;

            //Keep asking while something is missing: the browser does not tell when a setting changes
            _poll.Enabled = browser != null && !_ready.Visible;
        }

        private void SetState(Step step, bool done, string text) {
            step.State.Text = (done ? "\u2714 " : "\u25CB ") + text;
            step.State.ForeColor = done ? Color.FromArgb(46, 164, 79) : (ThemeManager.IsDark ? Color.FromArgb(170, 170, 170) : SystemColors.GrayText);
        }

        private void ApplyStrings() {
            Text = Strings.TabAudioWizardTitle;
            _intro.Text = Strings.TabAudioWizardIntro;
            _browserLabel.Text = Strings.TabAudioWizardBrowser;
            _noBrowser.Text = Strings.TabAudioWizardNoBrowser;
            _install.Title.Text = Strings.TabAudioStep1Title;
            _install.Text.Text = Strings.TabAudioStep1Text;
            _openExtensions.Text = Strings.TabAudioStep1Button;
            _openFolder.Text = Strings.TabAudioStep1Folder;
            _devices.Title.Text = Strings.TabAudioStep2Title;
            _devices.Text.Text = Strings.TabAudioStep2Text;
            _openPermissions.Text = Strings.TabAudioStep2Button;
            _shortcut.Title.Text = Strings.TabAudioStep3Title;
            _shortcut.Text.Text = Strings.TabAudioStep3Text;
            _openShortcuts.Text = Strings.TabAudioStep3Button;
            _ready.Text = Strings.TabAudioWizardReady;
            _close.Text = Strings.MenuClose;
            RefreshState();
            if (IsHandleCreated)
                LayoutCloseButton();
        }

        private void LayoutCloseButton() {
            var row = _close.Parent;
            _close.Location = new Point(row.Width - _close.Width, _close.Margin.Top);
        }

        protected override void OnLoad(EventArgs e) {
            base.OnLoad(e);
            LayoutCloseButton();
            ThemeManager.ApplyTheme(this);
            RefreshState();
            Query();
        }

        protected override void OnActivated(EventArgs e) {
            base.OnActivated(e);
            //Back from the browser: the user may have just changed something there
            Query();
        }

        protected override void OnFormClosed(FormClosedEventArgs e) {
            _poll.Dispose();
            Localization.LanguageChanged -= Localization_LanguageChanged;
            ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
            if (TabAudioBridge.Instance != null)
                TabAudioBridge.Instance.Changed -= Bridge_Changed;
            if (_open == this)
                _open = null;
            base.OnFormClosed(e);
        }

        private void Bridge_Changed(object sender, EventArgs e) {
            RefreshState();
        }

        private void Localization_LanguageChanged(object sender, EventArgs e) {
            ApplyStrings();
        }

        private void ThemeManager_ThemeChanged(object sender, EventArgs e) {
            ThemeManager.ApplyTheme(this);
            RefreshState();
        }

    }

}
