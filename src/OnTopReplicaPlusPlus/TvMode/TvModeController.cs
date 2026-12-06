using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Runs TV mode: content placed on the TV display, live preview with input forwarding on the
    /// main screen, the content's audio routed to the TV endpoint and the cursor kept off the TV.
    /// </summary>
    sealed class TvModeController : IDisposable {

        const int TickInterval = 250;
        const int AudioSyncTicks = 4;

        readonly MainForm _form;
        readonly Timer _timer;

        AudioRouter _audio;
        bool _previousClickForwarding;
        int _ticks;
        bool _stopping;

        public TvModeController(MainForm form) {
            _form = form ?? throw new ArgumentNullException(nameof(form));
            _timer = new Timer { Interval = TickInterval };
            _timer.Tick += Timer_Tick;

            //Windows persists per-app routing: applications left on the TV output by a crash are
            //restored as soon as they run again
            _pendingTimer = new Timer { Interval = PendingRestoreInterval };
            _pendingTimer.Tick += PendingTimer_Tick;
            _pendingTimer.Start();
        }

        const int PendingRestoreInterval = 5000;
        readonly Timer _pendingTimer;

        private void PendingTimer_Tick(object sender, EventArgs e) {
            if (!IsActive && Properties.Settings.Default.TvPendingAudioResets.Count > 0)
                AudioRouter.RestorePending();
        }

        /// <summary>Raised when TV mode starts or stops.</summary>
        public event EventHandler StateChanged;

        public bool IsActive {
            get { return Source != null; }
        }

        /// <summary>Content currently sent to the TV, or null.</summary>
        public TvSource Source { get; private set; }

        /// <summary>Last audio routing error of the current session, or null.</summary>
        public string AudioError { get; private set; }

        /// <summary>
        /// Starts TV mode.
        /// </summary>
        /// <param name="source">Content to send to the TV.</param>
        /// <param name="audioDeviceId">Render endpoint ID of the TV, or null to leave audio untouched.</param>
        public void Start(TvSource source, string audioDeviceId) {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            Stop();

            source.PlaceOnTv();
            Source = source;
            AudioError = null;

            try {
                KeepFormOffTv();
                source.ShowPreview(_form);

                _previousClickForwarding = _form.ThumbnailPanel.ReportThumbnailClicks;
                _form.ThumbnailPanel.ReportThumbnailClicks = true;

                if (!string.IsNullOrEmpty(audioDeviceId)) {
                    _audio = new AudioRouter(audioDeviceId);
                    SyncAudio();
                }

                ClipCursorOffTv();
                _ticks = 0;
                _timer.Start();
            }
            catch {
                Stop();
                throw;
            }

            Log.Write("TV mode started on {0}", source.TvScreen.DeviceName);
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Stops TV mode, restoring window placement, audio routing and cursor.
        /// </summary>
        public void Stop() {
            if (Source == null || _stopping)
                return;
            _stopping = true;

            try {
                _timer.Stop();
                TvModeMethods.ReleaseCursorClip();

                if (_audio != null) {
                    _audio.RestoreAll();
                    _audio = null;
                }

                try {
                    Source.RestorePlacement();
                }
                catch (Exception ex) {
                    Log.WriteException("Unable to restore TV source placement", ex);
                }

                if (!_form.IsDisposed)
                    _form.ThumbnailPanel.ReportThumbnailClicks = _previousClickForwarding;

                Log.Write("TV mode stopped");
            }
            finally {
                Source = null;
                _stopping = false;
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void Timer_Tick(object sender, EventArgs e) {
            if (Source == null)
                return;

            if (!Source.IsAlive || !Screen.AllScreens.Any(Source.IsTvScreen)) {
                Stop();
                return;
            }

            //Other applications (and some system events) reset the clip rectangle
            ClipCursorOffTv();

            if (++_ticks % AudioSyncTicks == 0)
                SyncAudio();
        }

        private void SyncAudio() {
            if (_audio == null)
                return;

            try {
                _audio.Sync(Source.GetAudioProcessIds());
            }
            catch (Exception ex) {
                Log.WriteException("TV mode audio routing failed", ex);
                AudioError = ex.Message;
                _audio.RestoreAll();
                _audio = null;
                StateChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Moves the main form to a non-TV screen if it is on the TV.
        /// </summary>
        private void KeepFormOffTv() {
            if (!Source.IsTvScreen(Screen.FromControl(_form)))
                return;

            var target = Screen.AllScreens.FirstOrDefault(s => s.Primary && !Source.IsTvScreen(s))
                ?? Screen.AllScreens.FirstOrDefault(s => !Source.IsTvScreen(s));
            if (target == null)
                return;

            if (_form.WindowState != FormWindowState.Normal)
                _form.WindowState = FormWindowState.Normal;

            var area = target.WorkingArea;
            var size = new Size(Math.Min(_form.Width, area.Width), Math.Min(_form.Height, area.Height));
            _form.Bounds = new Rectangle(
                area.Left + (area.Width - size.Width) / 2,
                area.Top + (area.Height - size.Height) / 2,
                size.Width, size.Height);
        }

        private void ClipCursorOffTv() {
            var clip = GetCursorArea();
            if (clip.IsEmpty)
                return;

            var rect = new NRectangle(clip);
            TvModeMethods.ClipCursor(ref rect);
        }

        /// <summary>
        /// Gets the rectangle the cursor is confined to: all non-TV screens if their bounding box
        /// does not overlap the TV, otherwise the single non-TV screen in use.
        /// </summary>
        private Rectangle GetCursorArea() {
            var tv = Source.TvScreen.Bounds;
            var others = Screen.AllScreens.Where(s => !Source.IsTvScreen(s)).ToList();
            if (others.Count == 0)
                return Rectangle.Empty;

            var union = others.Select(s => s.Bounds).Aggregate(Rectangle.Union);
            if (!union.IntersectsWith(tv))
                return union;

            var cursorScreen = others.FirstOrDefault(s => s.Bounds.Contains(Cursor.Position));
            return (cursorScreen ?? others.OrderByDescending(s => s.Bounds.Width * s.Bounds.Height).First()).Bounds;
        }

        public void Dispose() {
            Stop();
            _timer.Dispose();
            _pendingTimer.Dispose();
        }

    }

}
