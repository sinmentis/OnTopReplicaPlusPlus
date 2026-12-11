using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using OnTopReplica.Native;
using OnTopReplica.Properties;
using OnTopReplica.WindowSeekers;

namespace OnTopReplica.TvMode {

    partial class RemoteForm {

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
            var items = Screen.AllScreens.Select(screen => new DisplayItem { Screen = screen }).ToList();
            LabelDisplays(items);
            foreach (var item in items) {
                var screen = item.Screen;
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

        /// <summary>
        /// Names every screen the way people recognise it: the monitor's own name (from its EDID),
        /// its resolution and where it sits relative to the primary screen. Windows' display numbers
        /// are avoided because they rarely match what Settings shows.
        /// </summary>
        private static void LabelDisplays(IList<DisplayItem> items) {
            var names = DisplayNames.Query();
            var primary = Screen.PrimaryScreen?.Bounds ?? Rectangle.Empty;

            var titles = new List<string>();
            int unnamed = 0;
            foreach (var item in items) {
                names.TryGetValue(item.Screen.DeviceName, out var info);
                string title = info?.FriendlyName;
                if (string.IsNullOrWhiteSpace(title))
                    title = info?.Connection == DisplayConnection.Internal ? Strings.TvModeDisplayBuiltIn : Strings.TvModeDisplayItem + " " + (++unnamed);
                titles.Add(title.Trim());
            }

            for (int i = 0; i < items.Count; i++) {
                string title = titles[i];
                //Two identical monitors: tell them apart with a number
                if (titles.Count(t => string.Equals(t, title, StringComparison.CurrentCultureIgnoreCase)) > 1)
                    title += " " + (titles.Take(i + 1).Count(t => string.Equals(t, titles[i], StringComparison.CurrentCultureIgnoreCase)));

                var screen = items[i].Screen;
                var b = screen.Bounds;
                items[i].Title = title;
                items[i].Detail = string.Format("{0}×{1}  ·  {2}", b.Width, b.Height, PositionOf(b, primary, screen.Primary));
            }
        }

        private static string PositionOf(Rectangle bounds, Rectangle primary, bool isPrimary) {
            if (isPrimary || primary.IsEmpty)
                return Strings.TvModeDisplayPrimary;
            bool overlapsHorizontally = bounds.Left < primary.Right && bounds.Right > primary.Left;
            if (!overlapsHorizontally)
                return bounds.Left >= primary.Right ? Strings.TvModeDisplayRight : Strings.TvModeDisplayLeft;
            return bounds.Top >= primary.Bottom ? Strings.TvModeDisplayBelow : Strings.TvModeDisplayAbove;
        }

        /// <summary>
        /// Shows each screen's name on the screen itself, the chosen one outlined.
        /// A zero duration keeps the labels up until called again with a duration.
        /// </summary>
        private void IdentifyAllDisplays(int durationMs) {
            var selected = (_display.SelectedItem as DisplayItem)?.Screen?.DeviceName;
            _identifier.Show(_display.Items.Cast<DisplayItem>().Select(item => Label(item, item.Screen.DeviceName == selected)), durationMs);
        }

        /// <summary>Briefly shows the label of the chosen screen only.</summary>
        private void FlashSelectedDisplay() {
            if (_display.SelectedItem is DisplayItem item)
                _identifier.Show(new[] { Label(item, true) }, 1600);
        }

        private static DisplayIdentifier.ScreenLabel Label(DisplayItem item, bool selected) {
            return new DisplayIdentifier.ScreenLabel { Screen = item.Screen, Title = item.Title, Detail = item.Detail, Selected = selected };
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
            //While the list is open every label stays up; otherwise point out the chosen screen
            if (_display.DroppedDown)
                IdentifyAllDisplays(0);
            else
                FlashSelectedDisplay();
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
                bool wasUsingTabAudio = _session.UsesTabAudio;
                _session.SetAudioDevice(id);
                if (!_session.UsesTabAudio)
                    CancelTabAudioStart();
                else if (!wasUsingTabAudio)
                    _ = StartTabAudioAsync();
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

    }

}
