using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    partial class RemoteForm {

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
            if (TabAudioBridge.Instance != null) {
                TabAudioBridge.Instance.Changed += TabAudio_Changed;
                TabAudioBridge.Instance.RequestStatus();
            }
            _tabAudioPending = false;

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
            if (TabAudioBridge.Instance != null)
                TabAudioBridge.Instance.Changed -= TabAudio_Changed;
            session.Dispose();
            _tabAudio.Visible = false;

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

            UpdateTabAudioButton();
            _castHint.Text = _session.AudioError != null
                ? Strings.TvModeErrorAudio + " " + _session.AudioError
                : TabAudioHint() ?? Strings.TvModeMirrorHint;
            if (_session.AudioError != null)
                SelectAudio(_castAudio, null);
        }

        /// <summary>Hint about the browser extension's tab audio, when relevant to the cast window.</summary>
        private string TabAudioHint() {
            var bridge = TabAudioBridge.Instance;
            if (bridge == null)
                return null;

            if (bridge.CapturingBrowsers.Count > 0)
                return string.Format(Strings.TabAudioActive, bridge.CaptureTitle ?? "");
            if (!_tabAudio.Visible)
                return null;
            if (_tabAudioPending)
                return Strings.TabAudioNoResponse;
            return TabAudioReady() ? Strings.TabAudioReady : Strings.TabAudioNeedsSetup;
        }

        /// <summary>Path of the cast window's executable when it is a browser the extension supports.</summary>
        private string CastBrowserPath() {
            if (_session == null)
                return null;
            var path = TvModeMethods.GetProcessImagePath(TvModeMethods.GetWindowProcessId(_session.Window.Handle));
            return TabAudioBrowsers.FromPath(path) != null ? path : null;
        }

        /// <summary>Whether WindowRelay can start the tab capture itself, by pressing the extension shortcut.</summary>
        private bool TabAudioReady() {
            var status = TabAudioBridge.Instance?.StatusOf(CastBrowserPath());
            return status != null && status.DevicesVisible && TabAudioBrowsers.ParseShortcut(status.Shortcut) != null;
        }

        private void UpdateTabAudioButton() {
            var bridge = TabAudioBridge.Instance;
            bool capturing = bridge != null && bridge.CapturingBrowsers.Count > 0;
            //Only useful when the browser's sound goes to the TV (or a tab already does)
            bool relevant = bridge != null && CastBrowserPath() != null && !string.IsNullOrEmpty(_session?.AudioDeviceId);
            _tabAudio.Visible = !_pipActive && (capturing || relevant);
            _tabAudio.Text = capturing ? Strings.TabAudioStopTab
                : TabAudioReady() ? Strings.TabAudioSendTab
                : Strings.TabAudioSetUp;
        }

        bool _tabAudioPending;

        private async void TabAudio_Click(object sender, EventArgs e) {
            var bridge = TabAudioBridge.Instance;
            if (bridge == null || _session == null)
                return;

            if (bridge.CapturingBrowsers.Count > 0) {
                bridge.StopCapture();
                return;
            }
            if (!TabAudioReady()) {
                TabAudioSetupForm.ShowGuide(this, CastBrowserPath());
                return;
            }

            //The browser only lets the extension capture a tab after a user gesture: its shortcut is one
            var shortcut = bridge.StatusOf(CastBrowserPath()).Shortcut;
            var window = _session.Window.Handle;
            _tabAudio.Enabled = false;
            try {
                bool pressed = await TabAudioBrowsers.PressShortcut(window, shortcut);
                for (int i = 0; pressed && i < 30 && bridge.CapturingBrowsers.Count == 0 && _session != null; i++)
                    await System.Threading.Tasks.Task.Delay(100);
                if (_session == null)
                    return;
                Activate();
                _tabAudioPending = bridge.CapturingBrowsers.Count == 0;
                ShowCastAudioError();
            }
            finally {
                _tabAudio.Enabled = true;
            }
        }

        private void TabAudio_Changed(object sender, EventArgs e) {
            if (TabAudioBridge.Instance?.CapturingBrowsers.Count > 0)
                _tabAudioPending = false;
            ShowCastAudioError();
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

    }

}
