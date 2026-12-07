using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OnTopReplica.AntiBrowserOcclusion;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    partial class RemoteForm {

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
            _tabAudio.Visible = false;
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

    }

}
