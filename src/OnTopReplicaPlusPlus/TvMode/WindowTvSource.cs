using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Sends a single window to the TV: borderless, covering the whole TV display.
    /// </summary>
    sealed class WindowTvSource : TvSource {

        readonly WindowHandle _window;

        bool _placed;
        IntPtr _originalStyle;
        IntPtr _originalExStyle;
        TvModeMethods.WindowPlacement _originalPlacement;

        public WindowTvSource(WindowHandle window, Screen tvScreen)
            : base(tvScreen) {
            _window = window ?? throw new ArgumentNullException(nameof(window));
        }

        public override TvSourceKind Kind {
            get { return TvSourceKind.Window; }
        }

        public WindowHandle Window {
            get { return _window; }
        }

        public override bool IsAlive {
            get { return TvModeMethods.IsWindow(_window.Handle); }
        }

        public override void PlaceOnTv() {
            var hwnd = _window.Handle;

            _originalPlacement = TvModeMethods.WindowPlacement.Create();
            if (!TvModeMethods.GetWindowPlacement(hwnd, ref _originalPlacement))
                throw new InvalidOperationException("Unable to read the window's position.");
            _originalStyle = WindowMethods.GetWindowLong(hwnd, WindowMethods.WindowLong.Style);
            _originalExStyle = WindowMethods.GetWindowLong(hwnd, WindowMethods.WindowLong.ExStyle);

            //A maximized or minimized window would snap back over the frame: normalize first
            TvModeMethods.ShowWindow(hwnd, TvModeMethods.SW_RESTORE);

            long style = _originalStyle.ToInt64() & ~(TvModeMethods.WS_CAPTION | TvModeMethods.WS_THICKFRAME);
            long exStyle = _originalExStyle.ToInt64() & ~(TvModeMethods.WS_EX_DLGMODALFRAME | TvModeMethods.WS_EX_CLIENTEDGE |
                TvModeMethods.WS_EX_STATICEDGE | TvModeMethods.WS_EX_WINDOWEDGE);
            WindowMethods.SetWindowLong(hwnd, WindowMethods.WindowLong.Style, new IntPtr(style));
            WindowMethods.SetWindowLong(hwnd, WindowMethods.WindowLong.ExStyle, new IntPtr(exStyle));
            _placed = true;

            var bounds = TvScreen.Bounds;
            if (!TvModeMethods.SetWindowPos(hwnd, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                TvModeMethods.SWP_NOZORDER | TvModeMethods.SWP_NOACTIVATE | TvModeMethods.SWP_NOOWNERZORDER | TvModeMethods.SWP_FRAMECHANGED)) {
                RestorePlacement();
                throw new InvalidOperationException("Unable to move the window to the TV (it may belong to an elevated application).");
            }
        }

        public override void RestorePlacement() {
            if (!_placed || !IsAlive)
                return;
            _placed = false;

            var hwnd = _window.Handle;
            WindowMethods.SetWindowLong(hwnd, WindowMethods.WindowLong.Style, _originalStyle);
            WindowMethods.SetWindowLong(hwnd, WindowMethods.WindowLong.ExStyle, _originalExStyle);
            TvModeMethods.SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                TvModeMethods.SWP_NOSIZE | TvModeMethods.SWP_NOMOVE | TvModeMethods.SWP_NOZORDER | TvModeMethods.SWP_NOACTIVATE | TvModeMethods.SWP_FRAMECHANGED);

            var placement = _originalPlacement;
            TvModeMethods.SetWindowPlacement(hwnd, ref placement);
        }

        public override void ShowPreview(MainForm form) {
            //Re-clone even if already cloned: the source size changed, the aspect ratio must follow
            var sameWindow = form.CurrentThumbnailWindowHandle != null && form.CurrentThumbnailWindowHandle.Handle == _window.Handle;
            form.SetThumbnail(_window, sameWindow ? form.SelectedThumbnailRegion : null);
        }

        public override IEnumerable<int> GetAudioProcessIds() {
            if (IsAlive && IsTvScreen(Screen.FromHandle(_window.Handle)))
                yield return TvModeMethods.GetWindowProcessId(_window.Handle);
        }

    }

}
