using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.Native;
using OnTopReplica.Properties;
using OnTopReplica.Theming;
using OnTopReplica.WindowSeekers;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// The TV remote: picks a window, a TV and its sound output, sends the window to the TV and
    /// then shows a live mirror of the TV that can be driven with the mouse and keyboard.
    /// </summary>
    sealed class RemoteForm : Form {

        sealed class DisplayItem {
            public Screen Screen;
            public string Text;
            public override string ToString() { return Text; }
        }

        sealed class AudioItem {
            public string Id;
            public string Text;
            public override string ToString() { return Text; }
        }

        //Setup view
        readonly TableLayoutPanel _setup;
        readonly ListView _windows;
        readonly ImageList _windowIcons;
        readonly Button _refresh;
        readonly ComboBox _display;
        readonly ComboBox _audio;
        readonly Label _hint;
        readonly Label _error;
        readonly Button _start;

        //Casting view
        readonly Panel _casting;
        readonly TableLayoutPanel _toolbar;
        readonly Label _castTitle;
        readonly ComboBox _castAudio;
        readonly CheckBox _onTop;
        readonly Button _more;
        readonly Button _stop;
        readonly TvMirror _mirror;
        readonly Label _castHint;
        readonly ContextMenuStrip _moreMenu;
        readonly ToolStripMenuItem _classicItem;
        readonly ToolStripMenuItem _exitItem;
        readonly Label _setupTitle;
        readonly Label _windowLabel;
        readonly Label _displayLabel;
        readonly Label _audioLabel;
        string _castWindowTitle;

        TvSession _session;
        bool _audioAvailable;
        string _audioUnavailableReason;
        bool _loading;
        bool _allowClose;
        Size _setupSize;
        IntPtr _lastWindow;

        public RemoteForm() {
            Icon = Resources.new_flat_icon;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = new Font("Segoe UI", 9.75f);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(380, 420);
            ClientSize = new Size(440, 560);
            KeyPreview = true;

            #region Setup view

            _setup = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                Padding = new Padding(18, 14, 18, 16)
            };
            _setup.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _setup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var title = _setupTitle = new Label {
                Font = new Font("Segoe UI Semibold", 15f),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 10)
            };

            var windowLabel = _windowLabel = SectionLabel(string.Empty);
            _refresh = new Button {
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0, 0, 0, 4)
            };
            _refresh.Click += (s, e) => LoadWindows();

            _windowIcons = new ImageList {
                ColorDepth = ColorDepth.Depth32Bit,
                ImageSize = new Size(LogicalToDeviceUnits(20), LogicalToDeviceUnits(20))
            };
            _windows = new ListView {
                Dock = DockStyle.Fill,
                View = View.Details,
                HeaderStyle = ColumnHeaderStyle.None,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                SmallImageList = _windowIcons,
                Margin = new Padding(0, 0, 0, 12)
            };
            _windows.Columns.Add(string.Empty);
            _windows.SizeChanged += (s, e) => FitWindowColumn();
            _windows.SelectedIndexChanged += (s, e) => UpdateSetupState();
            _windows.ItemActivate += (s, e) => StartCasting();

            _display = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 6) };
            _display.SelectedIndexChanged += Display_Changed;
            _audio = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 6) };
            _audio.SelectedIndexChanged += Audio_Changed;

            _hint = new Label {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 8, 0, 4)
            };
            _error = new Label {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Visible = false,
                Margin = new Padding(0, 4, 0, 4)
            };
            _start = new Button {
                Font = new Font("Segoe UI Semibold", 10.5f),
                Dock = DockStyle.Fill,
                Height = 40,
                Margin = new Padding(0, 10, 0, 0)
            };
            _start.Click += (s, e) => StartCasting();

            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(title, 0, 0);
            _setup.SetColumnSpan(title, 2);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(windowLabel, 0, 1);
            _setup.Controls.Add(_refresh, 1, 1);
            _setup.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _setup.Controls.Add(_windows, 0, 2);
            _setup.SetColumnSpan(_windows, 2);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_displayLabel = FieldLabel(string.Empty), 0, 3);
            _setup.Controls.Add(_display, 1, 3);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_audioLabel = FieldLabel(string.Empty), 0, 4);
            _setup.Controls.Add(_audio, 1, 4);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_hint, 0, 5);
            _setup.SetColumnSpan(_hint, 2);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_error, 0, 6);
            _setup.SetColumnSpan(_error, 2);
            _setup.RowStyles.Add(new RowStyle(SizeType.Absolute, 52f));
            _setup.Controls.Add(_start, 0, 7);
            _setup.SetColumnSpan(_start, 2);

            #endregion

            #region Casting view

            _casting = new Panel { Dock = DockStyle.Fill, Visible = false };

            _toolbar = new TableLayoutPanel {
                Dock = DockStyle.Top,
                ColumnCount = 5,
                RowCount = 1,
                AutoSize = true,
                Padding = new Padding(10, 6, 8, 6)
            };
            _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            for (int i = 0; i < 4; i++)
                _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _castTitle = new Label {
                AutoSize = false,
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI Semibold", 9.75f),
                Margin = new Padding(0, 0, 8, 0)
            };
            _castAudio = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };
            _castAudio.SelectedIndexChanged += CastAudio_Changed;
            _onTop = new CheckBox { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };
            _onTop.CheckedChanged += (s, e) => TopMost = _onTop.Checked && IsCasting;
            _more = new Button { Text = "⋯", Width = 34, AutoSize = false, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };
            _stop = new Button { AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            _stop.Click += (s, e) => StopCasting(null);

            _toolbar.Controls.Add(_castTitle, 0, 0);
            _toolbar.Controls.Add(_castAudio, 1, 0);
            _toolbar.Controls.Add(_onTop, 2, 0);
            _toolbar.Controls.Add(_more, 3, 0);
            _toolbar.Controls.Add(_stop, 4, 0);

            _mirror = new TvMirror { Dock = DockStyle.Fill };

            _castHint = new Label {
                Dock = DockStyle.Bottom,
                AutoSize = false,
                AutoEllipsis = true,
                Height = 26,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8.75f)
            };

            _casting.Controls.Add(_mirror);
            _casting.Controls.Add(_castHint);
            _casting.Controls.Add(_toolbar);

            _moreMenu = new ContextMenuStrip();
            _classicItem = new ToolStripMenuItem(null, null, (s, a) => ClassicRequested?.Invoke(this, EventArgs.Empty));
            _exitItem = new ToolStripMenuItem(null, null, (s, a) => ExitRequested?.Invoke(this, EventArgs.Empty));
            _moreMenu.Items.AddRange(new ToolStripItem[] { _classicItem, new ToolStripSeparator(), _exitItem });
            _more.Click += (s, e) => _moreMenu.Show(_more, new Point(0, _more.Height));

            #endregion

            Controls.Add(_setup);
            Controls.Add(_casting);

            ApplyStrings();

            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
            Localization.LanguageChanged += Localization_LanguageChanged;
        }

        /// <summary>Raised when the user asks for the classic clone window.</summary>
        public event EventHandler ClassicRequested;

        /// <summary>Raised when the user asks to quit the application.</summary>
        public event EventHandler ExitRequested;

        /// <summary>Raised when casting starts or stops.</summary>
        public event EventHandler CastingChanged;

        public bool IsCasting {
            get { return _session != null && _session.IsActive; }
        }

        /// <summary>Lets the form close for real (instead of hiding to the tray).</summary>
        public void AllowClose() {
            _allowClose = true;
        }

        /// <summary>Brings the remote to front, refreshing the lists if not casting.</summary>
        public void ShowRemote() {
            if (!Visible)
                Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            if (!IsCasting)
                ReloadLists();
            Activate();
        }

        protected override void WndProc(ref Message m) {
            if (m.Msg == (int)SingleInstance.ShowMessage && SingleInstance.ShowMessage != 0) {
                ShowRemote();
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnLoad(EventArgs e) {
            base.OnLoad(e);

            ApplyTheme();
            ReloadLists();
        }

        protected override void OnFormClosing(FormClosingEventArgs e) {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing) {
                //Lives in the tray: closing just hides the remote (casting keeps going)
                e.Cancel = true;
                Hide();
                return;
            }

            StopCasting(null);
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
                Localization.LanguageChanged -= Localization_LanguageChanged;
                _session?.Dispose();
                _moreMenu.Dispose();
                _windowIcons.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Theme

        private void ThemeManager_ThemeChanged(object sender, EventArgs e) {
            ApplyTheme();
        }

        private void ApplyTheme() {
            ThemeManager.ApplyTheme(this);
            ThemeManager.ApplyMenuRenderer(_moreMenu);

            var accent = ThemeManager.AccentColor;
            _start.FlatStyle = FlatStyle.Flat;
            _start.FlatAppearance.BorderSize = 0;
            _start.BackColor = accent;
            _start.ForeColor = Color.White;
            _start.FlatAppearance.MouseOverBackColor = ControlPaint.Light(accent, 0.15f);
            _start.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(accent, 0.05f);

            var muted = ThemeManager.IsDark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(96, 96, 96);
            _hint.ForeColor = muted;
            _castHint.ForeColor = muted;
            _error.ForeColor = ThemeManager.IsDark ? Color.FromArgb(255, 153, 164) : Color.FromArgb(196, 43, 28);

            _setup.BackColor = ThemeManager.WindowBackground;
            _casting.BackColor = ThemeManager.WindowBackground;
            _toolbar.BackColor = ThemeManager.SurfaceBackground;
            _castHint.BackColor = ThemeManager.WindowBackground;
            _windows.BackColor = ThemeManager.InputBackground;
            _windows.ForeColor = ThemeManager.InputText;
            _windows.BorderStyle = ThemeManager.IsDark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
            _mirror.BackColor = ThemeManager.IsDark ? Color.FromArgb(20, 20, 20) : Color.FromArgb(40, 40, 40);
            _mirror.Invalidate();

            UpdateSetupState();
        }

        private static Label SectionLabel(string text) {
            return new Label {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
                Font = new Font("Segoe UI Semibold", 9.75f),
                Margin = new Padding(0, 0, 12, 6)
            };
        }

        private static Label FieldLabel(string text) {
            return new Label {
                Text = text,
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 3, 14, 6)
            };
        }

        #endregion

        #region Language

        private void Localization_LanguageChanged(object sender, EventArgs e) {
            SuspendLayout();
            ApplyStrings();

            //Item texts depend on the language too: rename them in place, keeping the selections
            _loading = true;
            for (int i = 0; i < _display.Items.Count; i++) {
                var item = (DisplayItem)_display.Items[i];
                item.Text = DisplayText(item.Screen, i + 1);
                _display.Items[i] = item;
            }
            foreach (var combo in new[] { _audio, _castAudio }) {
                if (combo.Items.Count == 0)
                    continue;
                var none = (AudioItem)combo.Items[0];
                none.Text = Strings.TvModeAudioNone;
                combo.Items[0] = none;
            }
            _loading = false;

            if (IsCasting)
                ShowCastAudioError();
            else
                UpdateSetupState();
            ResumeLayout(true);
        }

        /// <summary>Assigns every fixed string of the remote in the current interface language.</summary>
        private void ApplyStrings() {
            Text = Strings.TvModeTitle;
            _setupTitle.Text = Strings.TvModeTitle;
            _windowLabel.Text = Strings.TvModeWindow;
            _refresh.Text = Strings.TvModeRefresh;
            _displayLabel.Text = Strings.TvModeDisplay;
            _audioLabel.Text = Strings.TvModeAudioDevice;
            _hint.Text = Strings.TvModeHint;
            _start.Text = Strings.TvModeStart;
            _onTop.Text = Strings.TvModeOnTop;
            _stop.Text = Strings.TvModeStop;
            _castHint.Text = Strings.TvModeMirrorHint;
            _classicItem.Text = Strings.TrayClassic;
            _exitItem.Text = Strings.TrayExit;
            if (_castWindowTitle != null)
                _castTitle.Text = string.Format(Strings.TvModeCasting, _castWindowTitle);
        }

        #endregion

        #region Lists

        private void ReloadLists() {
            LoadWindows();
            LoadDisplays();
            LoadAudioDevices();
            SelectSavedAudioDevice();
            UpdateSetupState();
        }

        private void LoadWindows() {
            var selected = (_windows.SelectedItems.Count > 0 ? (WindowHandle)_windows.SelectedItems[0].Tag : null)?.Handle ?? _lastWindow;
            int ownPid = Process.GetCurrentProcess().Id;

            var seeker = new TaskWindowSeeker { OwnerHandle = Handle, SkipNotVisibleWindows = true };
            seeker.Refresh();

            _windows.BeginUpdate();
            _windows.Items.Clear();
            _windowIcons.Images.Clear();
            foreach (var window in seeker.Windows) {
                if (TvModeMethods.GetWindowProcessId(window.Handle) == ownPid)
                    continue;

                int image = -1;
                try {
                    var icon = window.Icon;
                    if (icon != null) {
                        _windowIcons.Images.Add(icon);
                        image = _windowIcons.Images.Count - 1;
                    }
                }
                catch (Exception) {
                }

                var item = new ListViewItem(window.Title, image) { Tag = window };
                _windows.Items.Add(item);
                if (window.Handle == selected)
                    item.Selected = true;
            }
            _windows.EndUpdate();
            FitWindowColumn();

            if (_windows.SelectedItems.Count > 0)
                _windows.SelectedItems[0].EnsureVisible();
            UpdateSetupState();
        }

        private void FitWindowColumn() {
            if (_windows.Columns.Count > 0)
                _windows.Columns[0].Width = Math.Max(50, _windows.ClientSize.Width - 4);
        }

        private void LoadDisplays() {
            var previous = SelectedDisplay?.DeviceName;
            var formScreen = Screen.FromControl(this);
            DisplayItem preferred = null, fallback = null, keep = null;

            _loading = true;
            _display.Items.Clear();
            int index = 1;
            foreach (var screen in Screen.AllScreens) {
                var item = new DisplayItem { Screen = screen, Text = DisplayText(screen, index++) };
                _display.Items.Add(item);

                bool hostsForm = screen.DeviceName == formScreen.DeviceName;
                if (screen.DeviceName == previous)
                    keep = item;
                if (preferred == null && !screen.Primary && !hostsForm)
                    preferred = item;
                if (fallback == null && !hostsForm)
                    fallback = item;
            }

            var selected = keep ?? preferred ?? fallback;
            if (selected != null)
                _display.SelectedItem = selected;
            else if (_display.Items.Count > 0)
                _display.SelectedIndex = 0;
            _loading = false;
        }

        private static string DisplayText(Screen screen, int index) {
            var b = screen.Bounds;
            return string.Format("{0} {1}  ·  {2}×{3}{4}", Strings.TvModeDisplayItem, index, b.Width, b.Height,
                screen.Primary ? "  ·  " + Strings.TvModeDisplayPrimary : string.Empty);
        }

        private void LoadAudioDevices() {
            var items = new List<AudioItem> { new AudioItem { Id = string.Empty, Text = Strings.TvModeAudioNone } };

            _audioAvailable = AudioInterop.IsPerAppRoutingAvailable(out var error);
            _audioUnavailableReason = error;
            if (_audioAvailable) {
                try {
                    items.AddRange(AudioInterop.GetRenderEndpoints()
                        .OrderBy(ep => ep.Name, StringComparer.CurrentCultureIgnoreCase)
                        .Select(ep => new AudioItem { Id = ep.Id, Text = ep.Name }));
                }
                catch (Exception ex) {
                    Log.WriteException("Unable to enumerate audio devices", ex);
                    _audioAvailable = false;
                    _audioUnavailableReason = ex.Message;
                }
            }
            else {
                Log.Write("Per-app audio routing unavailable: {0}", error);
            }

            _loading = true;
            foreach (var combo in new[] { _audio, _castAudio }) {
                combo.Items.Clear();
                combo.Items.AddRange(items.ToArray());
                combo.SelectedIndex = 0;
                combo.Enabled = _audioAvailable;
            }
            _loading = false;
        }

        private void SelectSavedAudioDevice() {
            var display = SelectedDisplay;
            if (display == null || !_audioAvailable)
                return;

            var saved = Settings.Default.GetTvAudioDevice(display.DeviceName) ?? string.Empty;
            SelectAudio(_audio, saved);
        }

        private void SelectAudio(ComboBox combo, string id) {
            var item = combo.Items.Cast<AudioItem>().FirstOrDefault(i => i.Id == (id ?? string.Empty));
            _loading = true;
            combo.SelectedItem = item ?? combo.Items[0];
            _loading = false;
        }

        private Screen SelectedDisplay {
            get { return (_display.SelectedItem as DisplayItem)?.Screen; }
        }

        private static string AudioIdOf(ComboBox combo) {
            var id = (combo.SelectedItem as AudioItem)?.Id;
            return string.IsNullOrEmpty(id) ? null : id;
        }

        private void Display_Changed(object sender, EventArgs e) {
            if (_loading)
                return;
            SelectSavedAudioDevice();
            UpdateSetupState();
        }

        private void Audio_Changed(object sender, EventArgs e) {
            if (_loading || SelectedDisplay == null)
                return;

            //Remember the choice per display, including an explicit "do not change"
            Settings.Default.SetTvAudioDevice(SelectedDisplay.DeviceName, AudioIdOf(_audio) ?? string.Empty);
        }

        private void CastAudio_Changed(object sender, EventArgs e) {
            if (_loading || _session == null)
                return;

            var id = AudioIdOf(_castAudio);
            Settings.Default.SetTvAudioDevice(_session.TvScreen.DeviceName, id ?? string.Empty);
            try {
                _session.SetAudioDevice(id);
                ShowCastAudioError();
            }
            catch (Exception ex) {
                Log.WriteException("Unable to switch TV audio", ex);
                _castHint.Text = Strings.TvModeErrorAudio + " " + ex.Message;
            }
        }

        #endregion

        #region State

        private void UpdateSetupState() {
            if (IsCasting)
                return;

            string error = null;
            if (Screen.AllScreens.Length < 2)
                error = Strings.TvModeErrorOneScreen;
            else if (_windows.Items.Count == 0)
                error = Strings.TvModeNoWindows;
            else if (!_audioAvailable && _audioUnavailableReason != null && _error.Tag == null)
                error = Strings.TvModeErrorAudioUnavailable;

            if (_error.Tag is string pinned)
                error = pinned;

            _error.Text = error ?? string.Empty;
            _error.Visible = error != null;
            _start.Enabled = Screen.AllScreens.Length >= 2 && _windows.SelectedItems.Count > 0 && SelectedDisplay != null;
            _start.BackColor = _start.Enabled ? ThemeManager.AccentColor : (ThemeManager.IsDark ? Color.FromArgb(60, 60, 60) : Color.FromArgb(200, 200, 200));
        }

        /// <summary>Shows a message in the setup view until the next attempt.</summary>
        private void PinError(string message) {
            _error.Tag = message;
            UpdateSetupState();
        }

        private void StartCasting() {
            if (IsCasting)
                return;

            PinError(null);
            var window = _windows.SelectedItems.Count > 0 ? (WindowHandle)_windows.SelectedItems[0].Tag : null;
            var display = SelectedDisplay;
            if (window == null) {
                PinError(Strings.TvModeErrorNoWindow);
                return;
            }
            if (display == null || Screen.AllScreens.Length < 2) {
                PinError(Strings.TvModeErrorOneScreen);
                return;
            }
            if (!TvModeMethods.IsWindow(window.Handle)) {
                LoadWindows();
                PinError(Strings.TvModeErrorNoWindow);
                return;
            }

            _lastWindow = window.Handle;
            var audioId = AudioIdOf(_audio);

            _setupSize = Size;
            ShowCastingView(window, display);

            var session = new TvSession(window, display, this, _mirror);
            try {
                session.Start(audioId);
            }
            catch (Exception ex) {
                Log.WriteException("Unable to start the TV session", ex);
                session.Dispose();
                ShowSetupView();
                PinError(Strings.TvModeErrorStart + " " + ex.Message);
                return;
            }

            _session = session;
            _session.Ended += Session_Ended;
            _session.AudioFailed += (s, e) => ShowCastAudioError();

            SelectAudio(_castAudio, audioId);
            ShowCastAudioError();
            TopMost = _onTop.Checked;
            CastingChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Stops casting and goes back to the setup view, optionally explaining why.</summary>
        public void StopCasting(string reason) {
            if (_session == null)
                return;

            var session = _session;
            _session = null;
            session.Ended -= Session_Ended;
            session.Dispose();

            TopMost = false;
            ShowSetupView();
            PinError(reason);
            ReloadLists();
            CastingChanged?.Invoke(this, EventArgs.Empty);
        }

        private void Session_Ended(object sender, EventArgs e) {
            StopCasting(Strings.TvModeEnded);
            ShowRemote();
        }

        private void ShowCastAudioError() {
            if (_session == null)
                return;

            _castHint.Text = _session.AudioError != null
                ? Strings.TvModeErrorAudio + " " + _session.AudioError
                : Strings.TvModeMirrorHint;
            if (_session.AudioError != null)
                SelectAudio(_castAudio, null);
        }

        private void ShowCastingView(WindowHandle window, Screen tv) {
            SuspendLayout();
            _castWindowTitle = window.Title;
            _castTitle.Text = string.Format(Strings.TvModeCasting, window.Title);
            _castHint.Text = Strings.TvModeMirrorHint;
            _onTop.Checked = true;
            _setup.Visible = false;
            _casting.Visible = true;
            MinimumSize = new Size(LogicalToDeviceUnits(480), LogicalToDeviceUnits(300));
            ResumeLayout(true);

            //Mirror sized to the TV's aspect ratio, on the screen hosting the remote (never the TV)
            var home = Screen.AllScreens.FirstOrDefault(s => s.DeviceName != tv.DeviceName && s.Bounds.Contains(Bounds.Location))
                ?? Screen.AllScreens.FirstOrDefault(s => s.Primary && s.DeviceName != tv.DeviceName)
                ?? Screen.AllScreens.First(s => s.DeviceName != tv.DeviceName);
            var area = home.WorkingArea;
            int chrome = Height - ClientSize.Height;
            int extraHeight = _toolbar.Height + _castHint.Height;
            int width = Math.Min(LogicalToDeviceUnits(760), area.Width * 2 / 3);
            int height = width * tv.Bounds.Height / Math.Max(1, tv.Bounds.Width) + extraHeight + chrome;
            if (height > area.Height * 3 / 4) {
                height = area.Height * 3 / 4;
                width = (height - extraHeight - chrome) * tv.Bounds.Width / Math.Max(1, tv.Bounds.Height) + (Width - ClientSize.Width);
            }
            Bounds = new Rectangle(area.Right - width - LogicalToDeviceUnits(24), area.Bottom - height - LogicalToDeviceUnits(24), width, height);
        }

        private void ShowSetupView() {
            SuspendLayout();
            _casting.Visible = false;
            _setup.Visible = true;
            MinimumSize = new Size(LogicalToDeviceUnits(380), LogicalToDeviceUnits(420));
            if (!_setupSize.IsEmpty)
                Size = _setupSize;
            ResumeLayout(true);
        }

        #endregion

    }

}
