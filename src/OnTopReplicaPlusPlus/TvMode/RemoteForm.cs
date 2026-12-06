using System;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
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
        readonly PictureBox _appIcon;
        readonly Wordmark _setupTitle;
        readonly FluentButton _setupMore;
        readonly Label _windowLabel;
        readonly WindowList _windows;
        readonly WindowListFrame _windowsFrame;
        readonly FluentButton _refresh;
        readonly Label _targetLabel;
        readonly TargetCard _tvCard;
        readonly TargetCard _pipCard;
        readonly TableLayoutPanel _tvFields;
        readonly Label _displayLabel;
        readonly ComboBox _display;
        readonly Label _audioLabel;
        readonly ComboBox _audio;
        readonly Label _hint;
        readonly Label _error;
        readonly FluentButton _start;

        //Casting / PiP view
        readonly HitTransparentPanel _casting;
        readonly TableLayoutPanel _toolbar;
        readonly Label _castTitle;
        readonly ComboBox _castAudio;
        readonly CheckBox _onTop;
        readonly FluentButton _more;
        readonly FluentButton _stop;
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

        //Small window: notices closed windows and title changes of the windows shown
        readonly WinEventWatcher _pipWatcher = new WinEventWatcher(50, 0, new uint[,] {
            { WinEventWatcher.EVENT_OBJECT_DESTROY, WinEventWatcher.EVENT_OBJECT_DESTROY },
            { WinEventWatcher.EVENT_OBJECT_NAMECHANGE, WinEventWatcher.EVENT_OBJECT_NAMECHANGE }
        });
        IDisposable _audioWatcher;
        Timer _deviceRefreshTimer;
        readonly Timer _overlayTimer;
        PipOverlay _overlay;
        bool _chromeless;
        DateTime _overlayGraceUntil;

        TvSession _session;
        string _castWindowTitle;

        bool _pipActive;
        WindowHandle _pipWindow;
        readonly List<GroupEntry> _pipGroup = new List<GroupEntry>();

        bool _audioAvailable;
        string _audioUnavailableReason;
        bool _loading;
        bool _allowClose;
        bool _pipChosen;
        Rectangle _setupBounds;
        HashSet<IntPtr> _lastWindows = new HashSet<IntPtr>();
        readonly List<WindowEntry> _allWindows = new List<WindowEntry>();
        readonly Dictionary<IntPtr, Bitmap> _iconCache = new Dictionary<IntPtr, Bitmap>();
        readonly Dictionary<uint, string> _sourceCache = new Dictionary<uint, string>();
        readonly Timer _listRefreshTimer;

        public RemoteForm() {
            SuspendLayout();
            Icon = Resources.new_flat_icon;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96f, 96f);
            Font = new Font("Segoe UI", 9.75f);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(400, 600);
            ClientSize = new Size(460, 680);
            KeyPreview = true;

            #region Setup view

            _setup = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                Padding = new Padding(20, 14, 20, 18)
            };
            _setup.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            //Header: app icon, wordmark, "more" menu
            var header = Row(3, new Padding(0, 0, 0, 14));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _appIcon = new PictureBox {
                Size = new Size(28, 28),
                SizeMode = PictureBoxSizeMode.Zoom,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 0, 10, 0)
            };
            try {
                using (var icon = new Icon(Resources.new_flat_icon, 64, 64))
                    _appIcon.Image = icon.ToBitmap();
            }
            catch (Exception) {
            }
            _setupTitle = new Wordmark {
                Font = new Font("Segoe UI Semibold", 13f),
                Anchor = AnchorStyles.Left,
                Margin = Padding.Empty
            };
            _setupMore = new FluentButton { Kind = FluentButtonKind.Subtle, Glyph = FluentGlyph.More, Size = new Size(32, 32), Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            header.Controls.Add(_appIcon, 0, 0);
            header.Controls.Add(_setupTitle, 1, 0);
            header.Controls.Add(_setupMore, 2, 0);

            //Step 1: the window
            var windowHeader = Row(2, new Padding(0, 0, 0, 6));
            windowHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            windowHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _windowLabel = SectionLabel();
            _refresh = new FluentButton { Kind = FluentButtonKind.Subtle, Glyph = FluentGlyph.Refresh, Size = new Size(32, 32), Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            _refresh.Click += (s, e) => LoadWindows();
            windowHeader.Controls.Add(_windowLabel, 0, 0);
            windowHeader.Controls.Add(_refresh, 1, 0);

            _windows = new WindowList { SelectionMode = SelectionMode.One };
            _windows.SelectedIndexChanged += (s, e) => UpdateSetupState();
            _windows.MouseDoubleClick += (s, e) => {
                if (e.Button == MouseButtons.Left && _windows.IndexFromPoint(e.Location) >= 0)
                    StartSelected();
            };
            _windows.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter) {
                    e.Handled = true;
                    StartSelected();
                }
            };
            _windowsFrame = new WindowListFrame(_windows) {
                Dock = DockStyle.Fill,
                MinimumSize = new Size(0, 140),
                Margin = new Padding(0, 0, 0, 18)
            };
            _windowsFrame.SearchChanged += (s, e) => ApplyWindowFilter();
            _listRefreshTimer = new Timer { Interval = 400 };
            _listRefreshTimer.Tick += (s, e) => {
                _listRefreshTimer.Stop();
                if (Visible && !IsActive)
                    LoadWindows();
            };

            //Step 2: where to show it
            _targetLabel = SectionLabel();
            _targetLabel.Margin = new Padding(0, 0, 0, 8);
            var cards = Row(2, new Padding(0, 0, 0, 10));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _tvCard = new TargetCard(TargetCard.Art.Tv) { Dock = DockStyle.Fill, Height = 150, Margin = new Padding(0, 0, 5, 0) };
            _pipCard = new TargetCard(TargetCard.Art.Pip) { Dock = DockStyle.Fill, Height = 150, Margin = new Padding(5, 0, 0, 0) };
            _tvCard.Picked += (s, e) => ChooseTarget(false);
            _pipCard.Picked += (s, e) => ChooseTarget(true);
            cards.Controls.Add(_tvCard, 0, 0);
            cards.Controls.Add(_pipCard, 1, 0);

            //TV options: which screen, which sound output
            _tvFields = Row(2, new Padding(0, 0, 0, 2));
            _tvFields.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _tvFields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            _display = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 6) };
            _display.SelectedIndexChanged += Display_Changed;
            _audio = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, Margin = new Padding(0, 3, 0, 6) };
            _audio.SelectedIndexChanged += Audio_Changed;
            _tvFields.Controls.Add(_displayLabel = FieldLabel(), 0, 0);
            _tvFields.Controls.Add(_display, 1, 0);
            _tvFields.Controls.Add(_audioLabel = FieldLabel(), 0, 1);
            _tvFields.Controls.Add(_audio, 1, 1);

            _hint = new Label {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 8.75f),
                Margin = new Padding(0, 4, 0, 4)
            };
            _error = new Label {
                AutoSize = true,
                Dock = DockStyle.Fill,
                Visible = false,
                Margin = new Padding(0, 4, 0, 4)
            };
            _start = new FluentButton {
                Kind = FluentButtonKind.Accent,
                Font = new Font("Segoe UI Semibold", 10.5f),
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 10, 0, 0)
            };
            _start.Click += (s, e) => StartSelected();

            AddSetupRow(header);
            AddSetupRow(windowHeader);
            AddSetupRow(_windowsFrame, new RowStyle(SizeType.Percent, 100f));
            AddSetupRow(_targetLabel);
            AddSetupRow(cards, new RowStyle(SizeType.Absolute, 160f));
            AddSetupRow(_tvFields);
            AddSetupRow(_hint);
            AddSetupRow(_error);
            AddSetupRow(_start, new RowStyle(SizeType.Absolute, 54f));

            #endregion

            #region Casting / PiP view

            _casting = new HitTransparentPanel { Dock = DockStyle.Fill, Visible = false };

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
            _onTop.CheckedChanged += (s, e) => {
                TopMost = _onTop.Checked && IsActive;
                UpdateOverlayPin();
            };
            _more = new FluentButton { Kind = FluentButtonKind.Subtle, Glyph = FluentGlyph.More, Size = new Size(32, 32), Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };
            _stop = new FluentButton { Kind = FluentButtonKind.Standard, Glyph = FluentGlyph.Stop, AutoSize = true, Anchor = AnchorStyles.Left, Margin = Padding.Empty };
            _stop.Click += (s, e) => Stop();

            _toolbar.Controls.Add(_castTitle, 0, 0);
            _toolbar.Controls.Add(_castAudio, 1, 0);
            _toolbar.Controls.Add(_onTop, 2, 0);
            _toolbar.Controls.Add(_more, 3, 0);
            _toolbar.Controls.Add(_stop, 4, 0);

            _mirror = new TvMirror { Dock = DockStyle.Fill };

            _thumb = new ThumbnailPanel { Dock = DockStyle.Fill, Visible = false };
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

            _pipWatcher.Changed += (s, e) => PipWindowsChanged();
            //Displays and audio devices come and go: refresh the lists (coalesced) when they do
            _deviceRefreshTimer = new Timer { Interval = 300 };
            _deviceRefreshTimer.Tick += (s, e) => {
                _deviceRefreshTimer.Stop();
                RefreshDevices();
            };
            SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
            _overlayTimer = new Timer { Interval = 150 };
            _overlayTimer.Tick += (s, e) => UpdateOverlayVisibility();

            Controls.Add(_setup);
            Controls.Add(_casting);
            //Scales every logical size above to the screen DPI
            ResumeLayout(false);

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
            if (_chromeless && ChromelessWndProc(ref m))
                return;
            if (HookMethods.WM_SHELLHOOKMESSAGE != 0 && m.Msg == HookMethods.WM_SHELLHOOKMESSAGE) {
                int code = (int)m.WParam.ToInt64();
                if (code == HookMethods.HSHELL_WINDOWACTIVATED || code == HookMethods.HSHELL_RUDEAPPACTIVATED)
                    GroupWindowActivated(m.LParam);
                else if (code == HookMethods.HSHELL_WINDOWCREATED || code == HookMethods.HSHELL_WINDOWDESTROYED || code == HookMethods.HSHELL_REDRAW)
                    ScheduleWindowListRefresh();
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

            try {
                _audioWatcher = AudioInterop.WatchEndpoints(ScheduleDeviceRefresh);
            }
            catch (Exception ex) {
                Log.WriteException("Unable to watch audio devices", ex);
            }
        }

        protected override void OnActivated(EventArgs e) {
            base.OnActivated(e);
            //Coming back to the app: the open windows may have changed meanwhile
            ScheduleWindowListRefresh();
        }

        protected override void OnKeyDown(KeyEventArgs e) {
            if (e.KeyCode == Keys.Escape && _thumb.DrawMouseRegions) {
                EndRegionSelection();
                e.Handled = true;
                return;
            }
            if (e.KeyData == (Keys.Control | Keys.F) && _setup.Visible) {
                _windowsFrame.FocusSearch();
                e.Handled = e.SuppressKeyPress = true;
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
                SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
                _audioWatcher?.Dispose();
                _pipWatcher.Dispose();
                _deviceRefreshTimer.Dispose();
                _overlayTimer.Dispose();
                _overlay?.Dispose();
                _moreMenu.Dispose();
                _listRefreshTimer.Dispose();
                foreach (var icon in _iconCache.Values)
                    icon?.Dispose();
                _iconCache.Clear();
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

            var muted = Fluent.SecondaryText;
            _hint.ForeColor = muted;
            _castHint.ForeColor = muted;
            _error.ForeColor = Fluent.ErrorText;
            _windowLabel.ForeColor = muted;
            _targetLabel.ForeColor = muted;
            _setupTitle.ForeColor = ThemeManager.TextColor;

            //The whole setup view sits on the window background (no grey bands behind the rows)
            SetBackground(_setup, ThemeManager.WindowBackground);
            _windowsFrame.ApplyTheme();
            _casting.BackColor = ThemeManager.WindowBackground;
            _toolbar.BackColor = ThemeManager.SurfaceBackground;
            _castHint.BackColor = ThemeManager.WindowBackground;
            _stop.GlyphColor = ThemeManager.IsDark ? Color.FromArgb(255, 153, 164) : Color.FromArgb(196, 43, 28);
            _mirror.BackColor = ThemeManager.IsDark ? Color.FromArgb(20, 20, 20) : Color.FromArgb(40, 40, 40);
            _mirror.Invalidate();
            _thumb.SetPlaceholderForeColor(muted);
            _overlay?.ApplyTheme();

            UpdateSetupState();
            Invalidate(true);
        }

        private static void SetBackground(Control root, Color color) {
            foreach (Control child in root.Controls) {
                if (child is TableLayoutPanel || child is Label || child is PictureBox)
                    child.BackColor = child is Label ? Color.Transparent : color;
                if (child is TableLayoutPanel)
                    SetBackground(child, color);
            }
            root.BackColor = color;
        }

        private static TableLayoutPanel Row(int columns, Padding margin) {
            return new TableLayoutPanel {
                Dock = DockStyle.Fill,
                ColumnCount = columns,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = margin,
                Padding = Padding.Empty
            };
        }

        private void AddSetupRow(Control control, RowStyle style = null) {
            _setup.RowStyles.Add(style ?? new RowStyle(SizeType.AutoSize));
            _setup.Controls.Add(control, 0, _setup.RowStyles.Count - 1);
        }

        private static Label SectionLabel() {
            return new Label {
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI Semibold", 9f),
                Margin = Padding.Empty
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

        /// <summary>Assigns every fixed string in the current interface language.</summary>
        private void ApplyStrings() {
            Text = "OnTopReplicaPlusPlus";
            _setupMore.Tip = Strings.SetupMore;
            _more.Tip = Strings.SetupMore;
            _windowLabel.Text = Strings.SetupPickWindow;
            _windowsFrame.EmptyText = _allWindows.Count == 0 ? Strings.TvModeNoWindows : Strings.SetupNoMatches;
            _windowsFrame.SearchPlaceholder = Strings.SetupSearch;
            _refresh.Tip = Strings.TvModeRefresh;
            _targetLabel.Text = Strings.SetupPickTarget;
            _tvCard.Text = Strings.TargetTvTitle;
            _tvCard.Description = Strings.TargetTvDesc;
            _tvCard.UnavailableText = Strings.TargetNeedsScreen;
            _pipCard.Text = Strings.TargetPipTitle;
            _pipCard.Description = Strings.TargetPipDesc;
            _displayLabel.Text = Strings.TvModeScreen;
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

            if (_overlay != null) {
                _overlay.PinButton.Tip = Strings.PipPin;
                _overlay.MoreButton.Tip = Strings.SetupMore;
                _overlay.CloseButton.Tip = Strings.PipClose;
            }
            if (_pipActive) {
                UpdatePipTitle();
                if (_thumb.DrawMouseRegions)
                    _overlay.Hint = Strings.PipRegionHint;
                else if (!string.IsNullOrEmpty(_overlay.Hint))
                    _overlay.Hint = Strings.PipViewHint;
            }
            else {
                _castHint.Text = Strings.TvModeMirrorHint;
                if (_castWindowTitle != null)
                    _castTitle.Text = string.Format(Strings.TvModeCasting, _castWindowTitle);
            }
        }

        #endregion

        #region Lists

        private void SystemEvents_DisplaySettingsChanged(object sender, EventArgs e) {
            ScheduleDeviceRefresh();
        }

        /// <summary>Thread-safe: asks for the display and audio lists to be reloaded shortly.</summary>
        private void ScheduleDeviceRefresh() {
            if (IsDisposed || !IsHandleCreated)
                return;
            try {
                BeginInvoke((Action)(() => {
                    if (IsDisposed)
                        return;
                    _deviceRefreshTimer.Stop();
                    _deviceRefreshTimer.Start();
                }));
            }
            catch (InvalidOperationException) {
                //Handle destroyed meanwhile
            }
        }

        /// <summary>Reloads displays and audio devices, keeping the current choices when they still exist.</summary>
        private void RefreshDevices() {
            var audio = (_audio.SelectedItem as AudioItem)?.Id;
            var castAudio = (_castAudio.SelectedItem as AudioItem)?.Id;
            LoadDisplays();
            LoadAudioDevices();
            SelectAudio(_audio, audio);
            SelectAudio(_castAudio, castAudio);
            ApplyTarget();
        }

        private void ReloadLists() {
            LoadWindows();
            LoadDisplays();
            LoadAudioDevices();
            SelectSavedAudioDevice();
            ApplyTarget();
        }

        /// <summary>
        /// Re-lists the windows. Enumeration is quick; icons and program names (which need to talk to
        /// other processes) come from caches or are loaded in the background and painted in when ready.
        /// </summary>
        private void LoadWindows() {
            _listRefreshTimer.Stop();
            var selected = _windows.SelectedIndices.Count > 0
                ? new HashSet<IntPtr>(SelectedWindows.Select(w => w.Handle))
                : _lastWindows;
            int ownPid = Environment.ProcessId;

            var seeker = new TaskWindowSeeker { OwnerHandle = Handle, SkipNotVisibleWindows = true };
            seeker.Refresh();

            _allWindows.Clear();
            var alive = new HashSet<IntPtr>();
            var pids = new HashSet<uint>();
            var pending = new List<WindowEntry>();
            foreach (var window in seeker.Windows) {
                uint pid = (uint)TvModeMethods.GetWindowProcessId(window.Handle);
                if (pid == ownPid)
                    continue;

                var entry = new WindowEntry { Window = window, Pid = pid };
                bool hasIcon = _iconCache.TryGetValue(window.Handle, out entry.Icon);
                bool hasSource = _sourceCache.TryGetValue(pid, out entry.Source);
                if (!hasIcon || !hasSource)
                    pending.Add(entry);
                _allWindows.Add(entry);
                alive.Add(window.Handle);
                pids.Add(pid);
            }

            //Forget closed windows and exited processes
            foreach (var gone in _iconCache.Keys.Where(h => !alive.Contains(h)).ToList()) {
                _iconCache[gone]?.Dispose();
                _iconCache.Remove(gone);
            }
            foreach (var gone in _sourceCache.Keys.Where(p => !pids.Contains(p)).ToList())
                _sourceCache.Remove(gone);

            ApplyWindowFilter(selected, true);
            if (pending.Count > 0)
                LoadWindowDetailsAsync(pending);
        }

        /// <summary>Fills the list with the windows matching the search, keeping the selection and scroll position.</summary>
        private void ApplyWindowFilter(ICollection<IntPtr> selected = null, bool keepScroll = false) {
            selected ??= new HashSet<IntPtr>(SelectedWindows.Select(w => w.Handle));
            var query = _windowsFrame.SearchText;
            int top = _windows.TopIndex;

            _windows.BeginUpdate();
            _windows.Items.Clear();
            foreach (var entry in _allWindows) {
                if (!entry.Matches(query))
                    continue;
                int index = _windows.Items.Add(entry);
                if (selected.Contains(entry.Window.Handle) && (_windows.SelectionMode != SelectionMode.One || _windows.SelectedIndices.Count == 0))
                    _windows.SetSelected(index, true);
            }
            if (keepScroll && _windows.Items.Count > 0)
                _windows.TopIndex = Math.Min(top, _windows.Items.Count - 1);
            _windows.EndUpdate();

            _windowsFrame.EmptyText = _allWindows.Count == 0 ? Strings.TvModeNoWindows : Strings.SetupNoMatches;
            _windowsFrame.UpdateEmptyState(_allWindows.Count > 0);

            if (_windows.SelectedIndices.Count > 0) {
                int first = _windows.SelectedIndices[0];
                int visible = Math.Max(1, _windows.ClientSize.Height / Math.Max(1, _windows.ItemHeight));
                if (first < _windows.TopIndex || first >= _windows.TopIndex + visible)
                    _windows.TopIndex = Math.Max(0, first - visible / 2);
            }
            UpdateSetupState();
        }

        private async void LoadWindowDetailsAsync(List<WindowEntry> entries) {
            var work = entries.Select(e => (e.Window, e.Pid, NeedIcon: e.Icon == null && !_iconCache.ContainsKey(e.Window.Handle),
                NeedSource: !_sourceCache.ContainsKey(e.Pid))).ToList();

            var results = await Task.Run(() => {
                var names = new Dictionary<uint, string>();
                var icons = new List<(IntPtr Handle, Bitmap Icon)>();
                foreach (var item in work) {
                    if (item.NeedIcon)
                        icons.Add((item.Window.Handle, item.Window.CreateIconBitmap()));
                    if (item.NeedSource && !names.ContainsKey(item.Pid))
                        names[item.Pid] = SourceName(item.Pid);
                }
                return (icons, names);
            });

            //Keep only what still belongs to a listed window (the list may have been refreshed meanwhile)
            var listed = new HashSet<IntPtr>(_allWindows.Select(e => e.Window.Handle));
            foreach (var (handle, icon) in results.icons) {
                if (IsDisposed || !listed.Contains(handle) || _iconCache.ContainsKey(handle))
                    icon?.Dispose();
                else
                    _iconCache[handle] = icon;
            }
            if (IsDisposed)
                return;
            foreach (var pair in results.names)
                _sourceCache[pair.Key] = pair.Value;

            foreach (var entry in _allWindows) {
                if (entry.Icon == null)
                    _iconCache.TryGetValue(entry.Window.Handle, out entry.Icon);
                if (entry.Source == null)
                    _sourceCache.TryGetValue(entry.Pid, out entry.Source);
            }
            if (_windowsFrame.SearchText.Length > 0)
                ApplyWindowFilter();
            else
                _windows.Invalidate();
        }

        /// <summary>Friendly name of the program owning a window (e.g. "Google Chrome").</summary>
        private static string SourceName(uint pid) {
            try {
                using (var process = Process.GetProcessById((int)pid)) {
                    var name = process.ProcessName;
                    try {
                        var description = process.MainModule?.FileVersionInfo.FileDescription;
                        if (!string.IsNullOrWhiteSpace(description))
                            name = description.Trim();
                    }
                    catch (Exception) {
                        //Elevated or protected processes: keep the process name
                    }
                    return name;
                }
            }
            catch (Exception) {
                return null;
            }
        }

        /// <summary>Re-lists the windows shortly after windows open or close, while the setup view is on screen.</summary>
        private void ScheduleWindowListRefresh() {
            if (!Visible || IsActive || WindowState == FormWindowState.Minimized)
                return;
            _listRefreshTimer.Stop();
            _listRefreshTimer.Start();
        }

        private List<WindowHandle> SelectedWindows {
            get { return _windows.SelectedItems.Cast<WindowEntry>().Select(e => e.Window).ToList(); }
        }

        private void LoadDisplays() {
            var previousName = (_display.SelectedItem as DisplayItem)?.Screen?.DeviceName;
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
            _display.SelectedItem = keep ?? preferred ?? fallback ?? (_display.Items.Count > 0 ? _display.Items[0] : null);
            _loading = false;

            //Only one screen: the TV is not an option
            bool tvAvailable = Screen.AllScreens.Length > 1;
            _tvCard.Available = tvAvailable;
            if (!tvAvailable)
                _pipChosen = true;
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
            get { return _pipChosen ? null : (_display.SelectedItem as DisplayItem)?.Screen; }
        }

        private bool PipSelected {
            get { return _pipChosen; }
        }

        private void ChooseTarget(bool pip) {
            if (!pip && Screen.AllScreens.Length < 2)
                return;
            _pipChosen = pip;
            if (!pip)
                SelectSavedAudioDevice();
            ApplyTarget();
        }

        private static string AudioIdOf(ComboBox combo) {
            var id = (combo.SelectedItem as AudioItem)?.Id;
            return string.IsNullOrEmpty(id) ? null : id;
        }

        private void Display_Changed(object sender, EventArgs e) {
            if (_loading)
                return;
            SelectSavedAudioDevice();
            ApplyTarget();
        }

        /// <summary>Adapts the setup view to the chosen target (TV or small window).</summary>
        private void ApplyTarget() {
            bool pip = PipSelected;
            SuspendLayout();
            if (!pip && _windows.SelectedIndices.Count > 1) {
                int first = _windows.SelectedIndices[0];
                _windows.SelectionMode = SelectionMode.One;
                _windows.SelectedIndex = first;
            }
            else {
                _windows.SelectionMode = pip ? SelectionMode.MultiExtended : SelectionMode.One;
            }
            _tvCard.Selected = !pip;
            _pipCard.Selected = pip;
            _tvFields.Visible = !pip;
            _audio.Enabled = _audioAvailable && !pip;
            _hint.Text = pip ? Strings.PipHint : Strings.TvModeHint;
            ResumeLayout(true);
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
            else if (!pip && !_audioAvailable && _audioUnavailableReason != null && _error.Tag == null)
                error = Strings.TvModeErrorAudioUnavailable;

            if (_error.Tag is string pinned)
                error = pinned;

            _error.Text = error ?? string.Empty;
            _error.Visible = error != null;
            bool hasWindow = _windows.SelectedIndices.Count > 0;
            _start.Enabled = hasWindow && (pip || (!oneScreen && SelectedDisplay != null));
            _start.Text = !hasWindow ? Strings.SetupPickWindowFirst : pip ? Strings.PipStart : Strings.TvModeStart;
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
            MinimumSize = new Size(LogicalToDeviceUnits(400), LogicalToDeviceUnits(600));
            if (!_setupBounds.IsEmpty) {
                //Back where the setup view was, kept on screen (the screens may have changed meanwhile)
                var area = Screen.FromRectangle(_setupBounds).WorkingArea;
                var bounds = _setupBounds;
                bounds.Width = Math.Min(bounds.Width, area.Width);
                bounds.Height = Math.Min(bounds.Height, area.Height);
                bounds.X = Math.Max(area.Left, Math.Min(bounds.X, area.Right - bounds.Width));
                bounds.Y = Math.Max(area.Top, Math.Min(bounds.Y, area.Bottom - bounds.Height));
                Bounds = bounds;
            }
            ResumeLayout(true);
        }

        private void RememberSetupSize() {
            if (_setup.Visible)
                _setupBounds = Bounds;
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
            SetChromeless(false);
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
            SetChromeless(true);
            MinimumSize = new Size(LogicalToDeviceUnits(200), LogicalToDeviceUnits(120));
            ResumeLayout(true);

            ShowPipGroup(list);
            FitPipSize(true);

            TopMost = _onTop.Checked;
            ApplySavedOpacity();
            AntiOcclusionTracker.Start();
            _pipWatcher.Start();

            //First look: the toolbar shows with a hint on how to use the borderless window
            EnsureOverlay();
            _overlay.Hint = Strings.PipViewHint;
            _overlayGraceUntil = DateTime.Now.AddSeconds(4);
            ShowOverlay();
            _overlayTimer.Start();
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
            //Read live: the title changes (e.g. the next video) while the window is shown
            string windowTitle = WindowMethods.GetWindowText(_pipWindow.Handle) ?? _pipWindow.Title;
            string title = _pipGroup.Count > 1
                ? string.Format(Strings.PipGroupShowing, windowTitle, _pipGroup.Count)
                : windowTitle;
            if (_castTitle.Text != title)
                _castTitle.Text = title;
            if (_overlay != null && _overlay.Title != title)
                _overlay.Title = title;
        }

        /// <summary>Stops the small window and goes back to the setup view, optionally explaining why.</summary>
        private void StopPip(string reason) {
            if (!_pipActive)
                return;

            _pipActive = false;
            _pipWatcher.Stop();
            _overlayTimer.Stop();
            _overlay?.Hide();
            SetChromeless(false);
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

        private void PipWindowsChanged() {
            if (!_pipActive)
                return;

            _pipGroup.RemoveAll(g => !TvModeMethods.IsWindow(g.Window.Handle));
            if (_pipGroup.Count == 0) {
                StopPip(Strings.PipEnded);
                ShowRemote();
                return;
            }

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

        /// <summary>Brings the window shown in the small window to the front.</summary>
        private void FocusPipSource() {
            if (_pipWindow == null)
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
            int extraHeight = _chromeless ? 0 : _toolbar.Height + _castHint.Height;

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
            EnsureOverlay();
            _overlay.Hint = Strings.PipRegionHint;
            ShowOverlay();
        }

        private void EndRegionSelection() {
            _thumb.DrawMouseRegions = false;
            if (_overlay != null)
                _overlay.Hint = null;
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

        #region Borderless small window

        /// <summary>
        /// Borderless small window: the whole picture moves the window, the edges resize it, and a
        /// floating toolbar (<see cref="PipOverlay"/>) appears while the pointer is over it.
        /// </summary>
        private void SetChromeless(bool on) {
            if (_chromeless == on)
                return;

            _chromeless = on;
            _casting.PassThrough = on;
            _toolbar.Visible = !on;
            _castHint.Visible = !on;
            MaximizeBox = !on;
            if (IsHandleCreated) {
                //Recomputes the frame (WM_NCCALCSIZE) so the title bar appears or disappears now
                TvModeMethods.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0,
                    TvModeMethods.SWP_FRAMECHANGED | TvModeMethods.SWP_NOMOVE | TvModeMethods.SWP_NOSIZE |
                    TvModeMethods.SWP_NOZORDER | TvModeMethods.SWP_NOACTIVATE | TvModeMethods.SWP_NOOWNERZORDER);
                UpdateBounds();
            }
        }

        /// <summary>Handles the non-client messages of the borderless small window; true when handled.</summary>
        private bool ChromelessWndProc(ref Message m) {
            switch (m.Msg) {
                case WM.NCCALCSIZE:
                    if (m.WParam != IntPtr.Zero) {
                        //The client area covers the whole window: no title bar or borders
                        m.Result = IntPtr.Zero;
                        return true;
                    }
                    return false;

                case WM.NCHITTEST:
                    m.Result = new IntPtr(ChromelessHitTest(m.LParam));
                    return true;

                case WM.NCLBUTTONDBLCLK:
                    FocusPipSource();
                    return true;

                case WM.NCRBUTTONUP:
                    _moreMenu.Show(Cursor.Position);
                    return true;

                case WM.NCMOUSEMOVE:
                    ShowOverlay();
                    return false;
            }
            return false;
        }

        private int ChromelessHitTest(IntPtr lParam) {
            long value = lParam.ToInt64();
            var point = new Point((short)(value & 0xFFFF), (short)((value >> 16) & 0xFFFF));
            int edge = LogicalToDeviceUnits(6);
            var bounds = Bounds;
            bool left = point.X < bounds.Left + edge;
            bool right = point.X >= bounds.Right - edge;
            bool top = point.Y < bounds.Top + edge;
            bool bottom = point.Y >= bounds.Bottom - edge;

            if (top && left) return HT.TOPLEFT;
            if (top && right) return HT.TOPRIGHT;
            if (bottom && left) return HT.BOTTOMLEFT;
            if (bottom && right) return HT.BOTTOMRIGHT;
            if (left) return HT.LEFT;
            if (right) return HT.RIGHT;
            if (top) return HT.TOP;
            if (bottom) return HT.BOTTOM;
            return HT.CAPTION;
        }

        private void EnsureOverlay() {
            if (_overlay != null)
                return;

            _overlay = new PipOverlay(this);
            _overlay.PinButton.Click += (s, e) => _onTop.Checked = !_onTop.Checked;
            _overlay.MoreButton.Click += (s, e) => _moreMenu.Show(_overlay.MoreButton, new Point(0, _overlay.MoreButton.Height));
            _overlay.CloseButton.Click += (s, e) => Stop();
            _overlay.TitleDoubleClick += (s, e) => FocusPipSource();
            LocationChanged += (s, e) => PlaceOverlay();
            SizeChanged += (s, e) => PlaceOverlay();
            ApplyStrings();
            UpdatePipTitle();
            UpdateOverlayPin();
        }

        private void ShowOverlay() {
            if (_overlay == null || !_pipActive || !Visible || WindowState == FormWindowState.Minimized)
                return;
            _overlay.TopMost = TopMost;
            _overlay.PlaceOver(this);
            if (!_overlay.Visible)
                _overlay.Show(this);
        }

        private void PlaceOverlay() {
            if (_overlay != null && _overlay.Visible)
                _overlay.PlaceOver(this);
        }

        private void UpdateOverlayPin() {
            if (_overlay == null)
                return;
            _overlay.Pinned = _onTop.Checked;
            _overlay.TopMost = TopMost;
        }

        /// <summary>Hides the floating toolbar once the pointer has left both it and the small window.</summary>
        private void UpdateOverlayVisibility() {
            if (_overlay == null || !_overlay.Visible)
                return;

            if (!Visible || WindowState == FormWindowState.Minimized) {
                _overlay.Hide();
                return;
            }

            var cursor = Cursor.Position;
            bool keep = DateTime.Now < _overlayGraceUntil
                || _moreMenu.Visible
                || _thumb.DrawMouseRegions
                || Bounds.Contains(cursor)
                || _overlay.Bounds.Contains(cursor);
            if (keep)
                return;

            _overlay.Hide();
            //The first-look hint is shown only until the toolbar hides for the first time
            _overlay.Hint = null;
        }

        /// <summary>Panel that can let the mouse fall through to the window below it (the form).</summary>
        sealed class HitTransparentPanel : Panel {

            public bool PassThrough { get; set; }

            protected override void WndProc(ref Message m) {
                if (PassThrough && m.Msg == WM.NCHITTEST) {
                    m.Result = new IntPtr(HT.TRANSPARENT);
                    return;
                }
                base.WndProc(ref m);
            }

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
