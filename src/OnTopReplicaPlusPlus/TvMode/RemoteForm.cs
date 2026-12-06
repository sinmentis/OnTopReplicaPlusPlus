using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.AntiBrowserOcclusion;
using OnTopReplica.Native;
using OnTopReplica.Properties;
using OnTopReplica.Theming;
using OnTopReplica.WindowSeekers;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// The app's only window. Picks a window and where to show it: on another screen (TV) with its
    /// sound, driven through a live mirror; or in a small always-on-top window on this screen (PiP),
    /// optionally cropped to an area or taking turns between several windows.
    /// </summary>
    sealed class RemoteForm : Form {

        sealed class DisplayItem {
            public Screen Screen;
            public bool IsPip;
            public string Text;
            public override string ToString() { return Text; }
        }

        sealed class AudioItem {
            public string Id;
            public string Text;
            public override string ToString() { return Text; }
        }

        sealed class GroupEntry {
            public WindowHandle Window;
            public DateTime LastActivated;
        }

        const int HotKeyRemoteId = 1;
        const int HotKeyPipId = 2;

        static readonly byte[] OpacityLevels = { 255, 191, 127, 63 };

        //Setup view
        readonly TableLayoutPanel _setup;
        readonly Label _setupTitle;
        readonly Button _setupMore;
        readonly Label _windowLabel;
        readonly ListView _windows;
        readonly ImageList _windowIcons;
        readonly Button _refresh;
        readonly Label _displayLabel;
        readonly ComboBox _display;
        readonly Label _audioLabel;
        readonly ComboBox _audio;
        readonly Label _hint;
        readonly Label _error;
        readonly Button _start;

        //Casting / PiP view
        readonly Panel _casting;
        readonly TableLayoutPanel _toolbar;
        readonly Label _castTitle;
        readonly ComboBox _castAudio;
        readonly CheckBox _onTop;
        readonly Button _more;
        readonly Button _stop;
        readonly TvMirror _mirror;
        readonly ThumbnailPanel _thumb;
        readonly Label _castHint;

        //"⋯" menu
        readonly ContextMenuStrip _moreMenu;
        readonly ToolStripMenuItem _opacityItem;
        readonly ToolStripMenuItem[] _opacityItems;
        readonly ToolStripSeparator _regionSeparator;
        readonly ToolStripMenuItem _regionItem;
        readonly ToolStripMenuItem _wholeItem;
        readonly ToolStripSeparator _opacitySeparator;
        readonly ToolStripMenuItem _settingsItem;
        readonly ToolStripMenuItem _aboutItem;
        readonly ToolStripMenuItem _exitItem;

        readonly Timer _pipTimer;

        TvSession _session;
        string _castWindowTitle;

        bool _pipActive;
        WindowHandle _pipWindow;
        readonly List<GroupEntry> _pipGroup = new List<GroupEntry>();

        bool _audioAvailable;
        string _audioUnavailableReason;
        bool _loading;
        bool _allowClose;
        bool _preferPip;
        Size _setupSize;
        HashSet<IntPtr> _lastWindows = new HashSet<IntPtr>();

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

            var header = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 10)
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _setupTitle = new Label {
                Font = new Font("Segoe UI Semibold", 15f),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty
            };
            _setupMore = new Button { Text = "⋯", Width = 34, AutoSize = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            header.Controls.Add(_setupTitle, 0, 0);
            header.Controls.Add(_setupMore, 1, 0);

            _windowLabel = SectionLabel();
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
            _windows.ItemActivate += (s, e) => StartSelected();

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
            _start.Click += (s, e) => StartSelected();

            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(header, 0, 0);
            _setup.SetColumnSpan(header, 2);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_windowLabel, 0, 1);
            _setup.Controls.Add(_refresh, 1, 1);
            _setup.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            _setup.Controls.Add(_windows, 0, 2);
            _setup.SetColumnSpan(_windows, 2);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_displayLabel = FieldLabel(), 0, 3);
            _setup.Controls.Add(_display, 1, 3);
            _setup.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(_audioLabel = FieldLabel(), 0, 4);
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

            #region Casting / PiP view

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
            _onTop.CheckedChanged += (s, e) => TopMost = _onTop.Checked && IsActive;
            _more = new Button { Text = "⋯", Width = 34, AutoSize = false, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };
            _stop = new Button { AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            _stop.Click += (s, e) => Stop();

            _toolbar.Controls.Add(_castTitle, 0, 0);
            _toolbar.Controls.Add(_castAudio, 1, 0);
            _toolbar.Controls.Add(_onTop, 2, 0);
            _toolbar.Controls.Add(_more, 3, 0);
            _toolbar.Controls.Add(_stop, 4, 0);

            _mirror = new TvMirror { Dock = DockStyle.Fill };

            _thumb = new ThumbnailPanel { Dock = DockStyle.Fill, Visible = false, ReportThumbnailClicks = true };
            _thumb.CloneClick += Thumb_CloneClick;
            _thumb.RegionDrawn += Thumb_RegionDrawn;

            _castHint = new Label {
                Dock = DockStyle.Bottom,
                AutoSize = false,
                AutoEllipsis = true,
                Height = 26,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8.75f)
            };

            _casting.Controls.Add(_mirror);
            _casting.Controls.Add(_thumb);
            _casting.Controls.Add(_castHint);
            _casting.Controls.Add(_toolbar);

            #endregion

            #region Menu

            _opacityItems = OpacityLevels.Select(level => new ToolStripMenuItem(null, null, (s, a) => SetOpacity(level)) { Tag = level }).ToArray();
            _opacityItem = new ToolStripMenuItem();
            _opacityItem.DropDownItems.AddRange(_opacityItems);
            _opacitySeparator = new ToolStripSeparator();
            _regionItem = new ToolStripMenuItem(null, null, (s, a) => BeginRegionSelection());
            _wholeItem = new ToolStripMenuItem(null, null, (s, a) => ShowWholeWindow());
            _regionSeparator = new ToolStripSeparator();
            _settingsItem = new ToolStripMenuItem(null, null, (s, a) => OpenSettings());
            _aboutItem = new ToolStripMenuItem(null, null, (s, a) => OpenAbout());
            _exitItem = new ToolStripMenuItem(null, null, (s, a) => ExitRequested?.Invoke(this, EventArgs.Empty));

            _moreMenu = new ContextMenuStrip();
            _moreMenu.Items.AddRange(new ToolStripItem[] {
                _opacityItem, _opacitySeparator,
                _regionItem, _wholeItem, _regionSeparator,
                _settingsItem, _aboutItem, new ToolStripSeparator(), _exitItem
            });
            _moreMenu.Opening += MoreMenu_Opening;
            _more.Click += (s, e) => _moreMenu.Show(_more, new Point(0, _more.Height));
            _setupMore.Click += (s, e) => _moreMenu.Show(_setupMore, new Point(_setupMore.Width - _moreMenu.Width, _setupMore.Height));

            #endregion

            _pipTimer = new Timer { Interval = 1000 };
            _pipTimer.Tick += PipTimer_Tick;

            Controls.Add(_setup);
            Controls.Add(_casting);

            ApplyStrings();

            ThemeManager.ThemeChanged += ThemeManager_ThemeChanged;
            Localization.LanguageChanged += Localization_LanguageChanged;
        }

        /// <summary>Raised when the user asks to quit the application.</summary>
        public event EventHandler ExitRequested;

        /// <summary>Raised when casting or the small window starts or stops.</summary>
        public event EventHandler CastingChanged;

        /// <summary>True while a window is shown on the TV.</summary>
        public bool IsCasting {
            get { return _session != null && _session.IsActive; }
        }

        /// <summary>True while a window is shown on the TV or in the small window.</summary>
        public bool IsActive {
            get { return IsCasting || _pipActive; }
        }

        /// <summary>Lets the form close for real (instead of hiding to the tray).</summary>
        public void AllowClose() {
            _allowClose = true;
        }

        /// <summary>Brings the window to front, refreshing the lists if idle.</summary>
        public void ShowRemote() {
            if (!Visible)
                Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            if (!IsActive)
                ReloadLists();
            Activate();
        }

        /// <summary>Stops whatever is being shown and goes back to the setup view.</summary>
        public void Stop() {
            StopCasting(null);
            StopPip(null);
        }

        #region Window messages, hotkeys

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            HookMethods.RegisterShellHookWindow(Handle);
            RefreshHotKeys();
        }

        protected override void OnHandleDestroyed(EventArgs e) {
            SuspendHotKeys();
            HookMethods.DeregisterShellHookWindow(Handle);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m) {
            if (m.Msg == (int)SingleInstance.ShowMessage && SingleInstance.ShowMessage != 0) {
                ShowRemote();
                return;
            }
            if (m.Msg == HotKeyMethods.WM_HOTKEY) {
                HandleHotKey(m.WParam.ToInt32());
                return;
            }
            if (HookMethods.WM_SHELLHOOKMESSAGE != 0 && m.Msg == HookMethods.WM_SHELLHOOKMESSAGE) {
                int code = (int)m.WParam.ToInt64();
                if (code == HookMethods.HSHELL_WINDOWACTIVATED || code == HookMethods.HSHELL_RUDEAPPACTIVATED)
                    GroupWindowActivated(m.LParam);
            }
            base.WndProc(ref m);
        }

        /// <summary>Unregisters the global shortcuts (while they are being edited).</summary>
        public void SuspendHotKeys() {
            if (!IsHandleCreated)
                return;
            HotKeyMethods.UnregisterHotKey(Handle, HotKeyRemoteId);
            HotKeyMethods.UnregisterHotKey(Handle, HotKeyPipId);
        }

        /// <summary>Registers the global shortcuts from the settings.</summary>
        public void RefreshHotKeys() {
            if (!IsHandleCreated)
                return;
            SuspendHotKeys();
            RegisterHotKey(HotKeyRemoteId, Settings.Default.HotKeyShowHide);
            RegisterHotKey(HotKeyPipId, Settings.Default.HotKeyCloneCurrent);
        }

        private void RegisterHotKey(int id, string spec) {
            if (string.IsNullOrWhiteSpace(spec))
                return;
            try {
                HotKeyMethods.TranslateStringToKeyValues(spec, out int modifiers, out int key);
                if (!HotKeyMethods.RegisterHotKey(Handle, id, modifiers, key))
                    Log.Write("Unable to register hotkey {0} (already in use?)", spec);
            }
            catch (ArgumentException ex) {
                Log.WriteException("Invalid hotkey " + spec, ex);
            }
        }

        private void HandleHotKey(int id) {
            if (id == HotKeyRemoteId) {
                if (Visible && ContainsFocus && WindowState != FormWindowState.Minimized)
                    Hide();
                else
                    ShowRemote();
            }
            else if (id == HotKeyPipId) {
                if (IsCasting)
                    return;
                var window = Win32Helper.GetCurrentForegroundWindow();
                if (window == null || window.Handle == IntPtr.Zero)
                    return;
                if (TvModeMethods.GetWindowProcessId(window.Handle) == Process.GetCurrentProcess().Id)
                    return;

                if (!Visible)
                    Show();
                if (_pipActive)
                    ShowPipGroup(new[] { window });
                else
                    StartPip(new[] { window });
            }
        }

        #endregion

        protected override void OnLoad(EventArgs e) {
            base.OnLoad(e);

            ApplyTheme();
            ReloadLists();
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape && _thumb.DrawMouseRegions) {
                EndRegionSelection();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnFormClosing(FormClosingEventArgs e) {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing) {
                //Lives in the tray: closing just hides the window (casting and PiP keep going)
                e.Cancel = true;
                Hide();
                return;
            }

            Stop();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                ThemeManager.ThemeChanged -= ThemeManager_ThemeChanged;
                Localization.LanguageChanged -= Localization_LanguageChanged;
                _session?.Dispose();
                _pipTimer.Dispose();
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
            _thumb.SetPlaceholderForeColor(muted);

            UpdateSetupState();
        }

        private static Label SectionLabel() {
            return new Label {
                AutoSize = true,
                Anchor = AnchorStyles.Left | AnchorStyles.Bottom,
                Font = new Font("Segoe UI Semibold", 9.75f),
                Margin = new Padding(0, 0, 12, 6)
            };
        }

        private static Label FieldLabel() {
            return new Label {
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
                item.Text = item.IsPip ? Strings.PipTarget : DisplayText(item.Screen, i + 1);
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

        /// <summary>Assigns every fixed string in the current interface language.</summary>
        private void ApplyStrings() {
            Text = "OnTopReplicaPlusPlus";
            _setupTitle.Text = Strings.SetupTitle;
            _windowLabel.Text = Strings.TvModeWindow;
            _refresh.Text = Strings.TvModeRefresh;
            _displayLabel.Text = Strings.TvModeTarget;
            _audioLabel.Text = Strings.TvModeAudioDevice;
            _onTop.Text = Strings.TvModeOnTop;
            _stop.Text = Strings.TrayStop;
            _opacityItem.Text = Strings.MenuOpacity;
            _opacityItems[0].Text = Strings.MenuOp100;
            _opacityItems[1].Text = Strings.MenuOp75;
            _opacityItems[2].Text = Strings.MenuOp50;
            _opacityItems[3].Text = Strings.MenuOp25;
            _regionItem.Text = Strings.MenuSelectRegion;
            _wholeItem.Text = Strings.MenuWholeWindow;
            _settingsItem.Text = Strings.MenuSettings;
            _aboutItem.Text = Strings.MenuAbout;
            _exitItem.Text = Strings.TrayExit;

            if (_pipActive) {
                UpdatePipTitle();
                _castHint.Text = _thumb.DrawMouseRegions ? Strings.PipRegionHint : Strings.PipViewHint;
            }
            else {
                _castHint.Text = Strings.TvModeMirrorHint;
                if (_castWindowTitle != null)
                    _castTitle.Text = string.Format(Strings.TvModeCasting, _castWindowTitle);
            }
        }

        #endregion

        #region Lists

        private void ReloadLists() {
            LoadWindows();
            LoadDisplays();
            LoadAudioDevices();
            SelectSavedAudioDevice();
            ApplyTarget();
        }

        private void LoadWindows() {
            var selected = _windows.SelectedItems.Count > 0
                ? new HashSet<IntPtr>(SelectedWindows.Select(w => w.Handle))
                : _lastWindows;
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
                if (selected.Contains(window.Handle) && (_windows.MultiSelect || _windows.SelectedItems.Count == 0))
                    item.Selected = true;
            }
            _windows.EndUpdate();
            FitWindowColumn();

            if (_windows.SelectedItems.Count > 0)
                _windows.SelectedItems[0].EnsureVisible();
            UpdateSetupState();
        }

        private List<WindowHandle> SelectedWindows {
            get { return _windows.SelectedItems.Cast<ListViewItem>().Select(i => (WindowHandle)i.Tag).ToList(); }
        }

        private void FitWindowColumn() {
            if (_windows.Columns.Count > 0)
                _windows.Columns[0].Width = Math.Max(50, _windows.ClientSize.Width - 4);
        }

        private void LoadDisplays() {
            var previous = _display.SelectedItem as DisplayItem;
            bool keepPip = previous?.IsPip ?? _preferPip;
            var previousName = previous?.Screen?.DeviceName;
            var formScreen = Screen.FromControl(this);
            DisplayItem preferred = null, fallback = null, keep = null;

            _loading = true;
            _display.Items.Clear();
            int index = 1;
            foreach (var screen in Screen.AllScreens) {
                var item = new DisplayItem { Screen = screen, Text = DisplayText(screen, index++) };
                _display.Items.Add(item);

                bool hostsForm = screen.DeviceName == formScreen.DeviceName;
                if (screen.DeviceName == previousName)
                    keep = item;
                if (preferred == null && !screen.Primary && !hostsForm)
                    preferred = item;
                if (fallback == null && !hostsForm)
                    fallback = item;
            }
            var pip = new DisplayItem { IsPip = true, Text = Strings.PipTarget };
            _display.Items.Add(pip);

            _display.SelectedItem = keepPip ? pip : (keep ?? preferred ?? fallback ?? pip);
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

        /// <summary>The TV screen chosen in the setup view, or null when the small window is chosen.</summary>
        private Screen SelectedDisplay {
            get { return (_display.SelectedItem as DisplayItem)?.Screen; }
        }

        private bool PipSelected {
            get { return (_display.SelectedItem as DisplayItem)?.IsPip ?? false; }
        }

        private static string AudioIdOf(ComboBox combo) {
            var id = (combo.SelectedItem as AudioItem)?.Id;
            return string.IsNullOrEmpty(id) ? null : id;
        }

        private void Display_Changed(object sender, EventArgs e) {
            if (_loading)
                return;
            _preferPip = PipSelected;
            SelectSavedAudioDevice();
            ApplyTarget();
        }

        /// <summary>Adapts the setup view to the chosen target (TV or small window).</summary>
        private void ApplyTarget() {
            bool pip = PipSelected;
            if (!pip && _windows.SelectedItems.Count > 1) {
                var first = _windows.SelectedItems[0];
                foreach (ListViewItem item in _windows.SelectedItems.Cast<ListViewItem>().ToList())
                    item.Selected = item == first;
            }
            _windows.MultiSelect = pip;
            _audio.Enabled = _audioAvailable && !pip;
            _audioLabel.Enabled = !pip;
            _hint.Text = pip ? Strings.PipHint : Strings.TvModeHint;
            _start.Text = pip ? Strings.PipStart : Strings.TvModeStart;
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

        #region Setup state

        private void UpdateSetupState() {
            if (IsActive)
                return;

            bool pip = PipSelected;
            bool oneScreen = Screen.AllScreens.Length < 2;

            string error = null;
            if (!pip && oneScreen)
                error = Strings.TvModeErrorOneScreen;
            else if (_windows.Items.Count == 0)
                error = Strings.TvModeNoWindows;
            else if (!pip && !_audioAvailable && _audioUnavailableReason != null && _error.Tag == null)
                error = Strings.TvModeErrorAudioUnavailable;

            if (_error.Tag is string pinned)
                error = pinned;

            _error.Text = error ?? string.Empty;
            _error.Visible = error != null;
            _start.Enabled = _windows.SelectedItems.Count > 0 && (pip || (!oneScreen && SelectedDisplay != null));
            _start.BackColor = _start.Enabled ? ThemeManager.AccentColor : (ThemeManager.IsDark ? Color.FromArgb(60, 60, 60) : Color.FromArgb(200, 200, 200));
        }

        /// <summary>Shows a message in the setup view until the next attempt.</summary>
        private void PinError(string message) {
            _error.Tag = message;
            UpdateSetupState();
        }

        private void StartSelected() {
            if (IsActive)
                return;

            PinError(null);
            var windows = SelectedWindows;
            if (windows.Count == 0) {
                PinError(Strings.TvModeErrorNoWindow);
                return;
            }
            if (windows.Any(w => !TvModeMethods.IsWindow(w.Handle))) {
                LoadWindows();
                PinError(Strings.TvModeErrorNoWindow);
                return;
            }
            _lastWindows = new HashSet<IntPtr>(windows.Select(w => w.Handle));

            if (PipSelected)
                StartPip(windows);
            else
                StartCasting(windows[0]);
        }

        private void ShowSetupView() {
            SuspendLayout();
            Opacity = 1;
            TopMost = false;
            _casting.Visible = false;
            _setup.Visible = true;
            MinimumSize = new Size(LogicalToDeviceUnits(380), LogicalToDeviceUnits(420));
            if (!_setupSize.IsEmpty)
                Size = _setupSize;
            ResumeLayout(true);
        }

        private void RememberSetupSize() {
            if (_setup.Visible)
                _setupSize = Size;
        }

        private void ApplySavedOpacity() {
            Opacity = Settings.Default.Opacity / 255.0;
        }

        #endregion

        #region TV casting

        private void StartCasting(WindowHandle window) {
            var display = SelectedDisplay;
            if (display == null || Screen.AllScreens.Length < 2) {
                PinError(Strings.TvModeErrorOneScreen);
                return;
            }

            var audioId = AudioIdOf(_audio);

            RememberSetupSize();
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
            ApplySavedOpacity();
            CastingChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Stops casting to the TV and goes back to the setup view, optionally explaining why.</summary>
        public void StopCasting(string reason) {
            if (_session == null)
                return;

            var session = _session;
            _session = null;
            _castWindowTitle = null;
            session.Ended -= Session_Ended;
            session.Dispose();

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
            _castAudio.Visible = true;
            _thumb.Visible = false;
            _mirror.Visible = true;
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

        #endregion

        #region Small window (PiP)

        private void StartPip(IEnumerable<WindowHandle> windows) {
            if (IsCasting)
                return;

            var list = windows.Where(w => w != null && TvModeMethods.IsWindow(w.Handle)).ToList();
            if (list.Count == 0)
                return;

            PinError(null);
            RememberSetupSize();
            _pipActive = true;

            SuspendLayout();
            _castWindowTitle = null;
            _castAudio.Visible = false;
            _mirror.Visible = false;
            _thumb.Visible = true;
            _onTop.Checked = true;
            _setup.Visible = false;
            _casting.Visible = true;
            MinimumSize = new Size(LogicalToDeviceUnits(260), LogicalToDeviceUnits(180));
            _castHint.Text = Strings.PipViewHint;
            ResumeLayout(true);

            ShowPipGroup(list);
            FitPipSize(true);

            TopMost = _onTop.Checked;
            ApplySavedOpacity();
            AntiOcclusionTracker.Start();
            _pipTimer.Start();
            CastingChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Replaces the windows taking turns in the small window and shows the first one.</summary>
        private void ShowPipGroup(IEnumerable<WindowHandle> windows) {
            var now = DateTime.Now;
            _pipGroup.Clear();
            _pipGroup.AddRange(windows.Select(w => new GroupEntry { Window = w, LastActivated = now }));
            _pipWindow = null;
            ShowPipWindow(_pipGroup[0].Window);
        }

        private void ShowPipWindow(WindowHandle window) {
            if (_pipWindow != null && _pipWindow.Handle == window.Handle)
                return;

            _pipWindow = window;
            if (_thumb.DrawMouseRegions)
                EndRegionSelection();
            try {
                _thumb.SetThumbnailHandle(window, null);
            }
            catch (Exception ex) {
                Log.WriteException("Unable to show the window in the small window", ex);
            }
            UpdatePipTitle();
            if (_pipActive && _casting.Visible)
                FitPipSize(false);
        }

        private void UpdatePipTitle() {
            if (_pipWindow == null)
                return;
            _castTitle.Text = _pipGroup.Count > 1
                ? string.Format(Strings.PipGroupShowing, _pipWindow.Title, _pipGroup.Count)
                : string.Format(Strings.PipShowing, _pipWindow.Title);
        }

        /// <summary>Stops the small window and goes back to the setup view, optionally explaining why.</summary>
        private void StopPip(string reason) {
            if (!_pipActive)
                return;

            _pipActive = false;
            _pipTimer.Stop();
            AntiOcclusionTracker.Stop();
            if (_thumb.DrawMouseRegions)
                _thumb.DrawMouseRegions = false;
            _thumb.UnsetThumbnail();
            _pipWindow = null;
            _pipGroup.Clear();

            ShowSetupView();
            PinError(reason);
            ReloadLists();
            CastingChanged?.Invoke(this, EventArgs.Empty);
        }

        private void PipTimer_Tick(object sender, EventArgs e) {
            if (!_pipActive)
                return;

            int removed = _pipGroup.RemoveAll(g => !TvModeMethods.IsWindow(g.Window.Handle));
            if (_pipGroup.Count == 0) {
                StopPip(Strings.PipEnded);
                ShowRemote();
                return;
            }
            if (removed == 0)
                return;

            if (!_pipGroup.Any(g => g.Window.Handle == _pipWindow?.Handle))
                ShowPipWindow(_pipGroup.OrderBy(g => g.LastActivated).First().Window);
            else
                UpdatePipTitle();
        }

        /// <summary>Group mode: always shows the window of the group that was used least recently.</summary>
        private void GroupWindowActivated(IntPtr hwnd) {
            if (!_pipActive || _pipGroup.Count < 2)
                return;

            var entry = _pipGroup.FirstOrDefault(g => g.Window.Handle == hwnd);
            if (entry == null)
                return;

            entry.LastActivated = DateTime.Now;
            ShowPipWindow(_pipGroup.OrderBy(g => g.LastActivated).First().Window);
        }

        private void Thumb_CloneClick(object sender, CloneClickEventArgs e) {
            if (!e.IsDoubleClick || _pipWindow == null)
                return;

            if (VirtualMouseMethods.IsIconic(_pipWindow.Handle))
                TvModeMethods.ShowWindow(_pipWindow.Handle, TvModeMethods.SW_RESTORE);
            WindowManagerMethods.SetForegroundWindow(_pipWindow.Handle);
        }

        /// <summary>Sizes the small window to the shown picture; on start, places it at the bottom right.</summary>
        private void FitPipSize(bool place) {
            var source = _thumb.IsShowingThumbnail ? _thumb.ThumbnailPixelSize : Size.Empty;
            if (source.Width <= 0 || source.Height <= 0)
                source = new Size(16, 9);

            var area = Screen.FromControl(this).WorkingArea;
            int chromeWidth = Width - ClientSize.Width;
            int chromeHeight = Height - ClientSize.Height;
            int extraHeight = _toolbar.Height + _castHint.Height;

            int pictureWidth = Math.Min(LogicalToDeviceUnits(480), area.Width / 2);
            int pictureHeight = pictureWidth * source.Height / source.Width;
            int maxPictureHeight = area.Height * 2 / 3 - extraHeight - chromeHeight;
            if (pictureHeight > maxPictureHeight) {
                pictureHeight = Math.Max(LogicalToDeviceUnits(80), maxPictureHeight);
                pictureWidth = pictureHeight * source.Width / source.Height;
            }

            int width = Math.Max(MinimumSize.Width, pictureWidth + chromeWidth);
            int height = Math.Max(MinimumSize.Height, pictureHeight + extraHeight + chromeHeight);

            int right = place ? area.Right - LogicalToDeviceUnits(24) : Right;
            int bottom = place ? area.Bottom - LogicalToDeviceUnits(24) : Bottom;
            int x = Math.Max(area.Left, Math.Min(right, area.Right) - width);
            int y = Math.Max(area.Top, Math.Min(bottom, area.Bottom) - height);
            Bounds = new Rectangle(x, y, width, height);
        }

        private void BeginRegionSelection() {
            if (!_pipActive)
                return;
            _thumb.DrawMouseRegions = true;
            _castHint.Text = Strings.PipRegionHint;
        }

        private void EndRegionSelection() {
            _thumb.DrawMouseRegions = false;
            _castHint.Text = Strings.PipViewHint;
        }

        private void Thumb_RegionDrawn(object sender, ThumbnailRegion region) {
            EndRegionSelection();
            _thumb.SelectedRegion = region;
            FitPipSize(false);
        }

        private void ShowWholeWindow() {
            if (!_pipActive)
                return;
            if (_thumb.DrawMouseRegions)
                EndRegionSelection();
            _thumb.SelectedRegion = null;
            FitPipSize(false);
        }

        #endregion

        #region Menu actions

        private void MoreMenu_Opening(object sender, System.ComponentModel.CancelEventArgs e) {
            bool active = IsActive;
            _opacityItem.Visible = active;
            _opacitySeparator.Visible = active;
            _regionItem.Visible = _pipActive;
            _wholeItem.Visible = _pipActive;
            _wholeItem.Enabled = _thumb.SelectedRegion != null;
            _regionSeparator.Visible = _pipActive;
            foreach (var item in _opacityItems)
                item.Checked = (byte)item.Tag == Settings.Default.Opacity;
        }

        private void SetOpacity(byte level) {
            Settings.Default.Opacity = level;
            if (IsActive)
                ApplySavedOpacity();
        }

        private void OpenSettings() {
            SuspendHotKeys();
            try {
                using (var form = new SettingsForm()) {
                    form.ShowDialog(this);
                    Settings.Default.HotKeyShowHide = form.RemoteHotKey ?? string.Empty;
                    Settings.Default.HotKeyCloneCurrent = form.PipHotKey ?? string.Empty;
                }
            }
            finally {
                RefreshHotKeys();
            }
        }

        private void OpenAbout() {
            using (var form = new AboutForm())
                form.ShowDialog(this);
        }

        #endregion

    }

}
