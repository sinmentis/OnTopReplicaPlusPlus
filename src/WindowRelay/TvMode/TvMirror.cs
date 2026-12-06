using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using OnTopReplica.Native;
using WindowsFormsAero.Dwm;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Live mirror of everything shown on the TV display.
    /// </summary>
    /// <remarks>
    /// DWM thumbnails only exist per window, so the mirror registers one thumbnail for every
    /// top-level window on the TV, in z-order. This includes popups such as context menus,
    /// drop-downs and tooltips, which a single-window clone would miss. The mouse cursor is
    /// never part of a thumbnail.
    /// </remarks>
    sealed class TvMirror : Control {

        sealed class Entry {
            public IntPtr Window;
            public Thumbnail Thumbnail;
        }

        readonly List<Entry> _entries = new List<Entry>();
        //Re-syncs when windows change (about one frame later), with a slow safety net
        readonly WinEventWatcher _watcher = new WinEventWatcher(16, 1000);
        readonly int _ownProcessId = Process.GetCurrentProcess().Id;
        Screen _tv;

        public TvMirror() {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(16, 16, 16);
            _watcher.Changed += (s, e) => Sync();
        }

        /// <summary>Gets or sets the mirrored display. Null stops mirroring.</summary>
        public Screen TvScreen {
            get { return _tv; }
            set {
                _tv = value;
                ClearThumbnails();
                if (_tv != null) {
                    Sync();
                    _watcher.Start();
                }
                else {
                    _watcher.Stop();
                }
                Invalidate();
            }
        }

        /// <summary>
        /// Gets the area of the control (client coordinates) showing the TV, letterboxed to its aspect ratio.
        /// </summary>
        public Rectangle TvArea {
            get {
                if (_tv == null)
                    return Rectangle.Empty;

                var fit = _tv.Bounds.Size.Fit(ClientSize);
                return new Rectangle((ClientSize.Width - fit.Width) / 2, (ClientSize.Height - fit.Height) / 2, fit.Width, fit.Height);
            }
        }

        /// <summary>Maps a point of the control (client coordinates) to a TV screen point.</summary>
        public Point ClientToTv(PointF client) {
            var area = TvArea;
            var tv = _tv.Bounds;
            double x = tv.Left + (client.X - area.Left) * tv.Width / (double)area.Width;
            double y = tv.Top + (client.Y - area.Top) * tv.Height / (double)area.Height;
            return new Point(
                (int)Math.Round(Math.Max(tv.Left, Math.Min(tv.Right - 1, x))),
                (int)Math.Round(Math.Max(tv.Top, Math.Min(tv.Bottom - 1, y))));
        }

        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(BackColor);
            if (_tv != null)
                e.Graphics.FillRectangle(Brushes.Black, TvArea);
        }

        protected override void OnSizeChanged(EventArgs e) {
            base.OnSizeChanged(e);
            if (_tv != null)
                UpdateThumbnails();
        }

        protected override void OnVisibleChanged(EventArgs e) {
            base.OnVisibleChanged(e);
            if (_tv != null)
                UpdateThumbnails();
        }

        protected override void Dispose(bool disposing) {
            if (disposing) {
                _watcher.Dispose();
                ClearThumbnails();
            }
            base.Dispose(disposing);
        }

        /// <summary>
        /// Gets the top-level windows covering the TV, bottom-most first.
        /// </summary>
        private List<IntPtr> GetTvWindows() {
            var list = new List<IntPtr>();
            var tv = _tv.Bounds;

            for (var hwnd = VirtualMouseMethods.GetTopWindow(IntPtr.Zero); hwnd != IntPtr.Zero;
                hwnd = VirtualMouseMethods.GetWindow(hwnd, VirtualMouseMethods.GW_HWNDNEXT)) {

                if (!VirtualMouseMethods.IsWindowVisible(hwnd) || VirtualMouseMethods.IsIconic(hwnd) || VirtualMouseMethods.IsCloaked(hwnd))
                    continue;
                if (!VirtualMouseMethods.GetWindowRect(hwnd, out var rect) || !rect.ToRectangle().IntersectsWith(tv))
                    continue;
                if (TvModeMethods.GetWindowProcessId(hwnd) == _ownProcessId)
                    continue;

                list.Add(hwnd);
            }

            list.Reverse();
            return list;
        }

        private void Sync() {
            if (_tv == null || !IsHandleCreated || !(TopLevelControl is Form owner))
                return;

            var windows = GetTvWindows();

            //Thumbnails stack in registration order: keep the unchanged bottom of the stack
            int keep = 0;
            while (keep < _entries.Count && keep < windows.Count && _entries[keep].Window == windows[keep] && !_entries[keep].Thumbnail.IsInvalid)
                keep++;

            for (int i = _entries.Count - 1; i >= keep; i--) {
                CloseThumbnail(_entries[i]);
                _entries.RemoveAt(i);
            }

            for (int i = keep; i < windows.Count; i++) {
                try {
                    _entries.Add(new Entry { Window = windows[i], Thumbnail = DwmManager.Register(owner, windows[i]) });
                }
                catch (Exception) {
                    //Window vanished or cannot be thumbnailed: try again on the next sync
                }
            }

            UpdateThumbnails();
        }

        private void UpdateThumbnails() {
            if (_tv == null || !IsHandleCreated || !(TopLevelControl is Form owner))
                return;

            var area = TvArea;
            var tv = _tv.Bounds;
            var offset = owner.PointToClient(PointToScreen(Point.Empty));
            double scaleX = area.Width / (double)tv.Width;
            double scaleY = area.Height / (double)tv.Height;

            foreach (var entry in _entries) {
                if (entry.Thumbnail.IsInvalid)
                    continue;

                try {
                    if (!Visible || area.Width <= 0 || area.Height <= 0 || !VirtualMouseMethods.GetWindowRect(entry.Window, out var native)) {
                        entry.Thumbnail.Update(Rectangle.Empty, Rectangle.Empty, 255, false, false);
                        continue;
                    }

                    var windowRect = native.ToRectangle();
                    var visible = Rectangle.Intersect(windowRect, tv);
                    if (visible.IsEmpty || windowRect.Width <= 0 || windowRect.Height <= 0) {
                        entry.Thumbnail.Update(Rectangle.Empty, Rectangle.Empty, 255, false, false);
                        continue;
                    }

                    //DPI-virtualized windows report a source size that differs from their screen rect
                    var sourceSize = entry.Thumbnail.GetSourceSize();
                    double srcX = sourceSize.Width / (double)windowRect.Width;
                    double srcY = sourceSize.Height / (double)windowRect.Height;
                    var source = Rectangle.FromLTRB(
                        (int)Math.Round((visible.Left - windowRect.Left) * srcX),
                        (int)Math.Round((visible.Top - windowRect.Top) * srcY),
                        (int)Math.Round((visible.Right - windowRect.Left) * srcX),
                        (int)Math.Round((visible.Bottom - windowRect.Top) * srcY));

                    var target = Rectangle.FromLTRB(
                        offset.X + area.Left + (int)Math.Round((visible.Left - tv.Left) * scaleX),
                        offset.Y + area.Top + (int)Math.Round((visible.Top - tv.Top) * scaleY),
                        offset.X + area.Left + (int)Math.Round((visible.Right - tv.Left) * scaleX),
                        offset.Y + area.Top + (int)Math.Round((visible.Bottom - tv.Top) * scaleY));

                    entry.Thumbnail.Update(target, source, 255, true, false);
                }
                catch (Exception) {
                    //Thumbnail became invalid: dropped on the next sync
                }
            }
        }

        private void ClearThumbnails() {
            foreach (var entry in _entries)
                CloseThumbnail(entry);
            _entries.Clear();
        }

        private static void CloseThumbnail(Entry entry) {
            try {
                if (!entry.Thumbnail.IsInvalid)
                    entry.Thumbnail.Close();
            }
            catch (Exception) {
            }
        }

    }

}
