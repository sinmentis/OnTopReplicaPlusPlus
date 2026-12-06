using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Lets the user drive the TV through the mirror with real input.
    /// </summary>
    /// <remarks>
    /// When the mouse enters the mirror, the real cursor jumps to the matching point of the TV
    /// and the system cursors are hidden (so nothing shows on the TV); a fake pointer is drawn
    /// over the mirror instead. Mouse movement is intercepted by a low-level hook and applied to
    /// the fake pointer, whose position is mapped back to the TV. Buttons and wheel pass through
    /// untouched: since the real cursor is on the TV, every click, double click, hover, drag and
    /// context menu is genuine input to whatever is under it. Leaving the mirror (with no button
    /// held) puts the real cursor back on the main screen.
    /// </remarks>
    sealed class VirtualMouse : IDisposable {

        //Keep the TV point away from the display edge: if the TV is the outermost display a
        //cursor parked on the edge would see its movement clamped by Windows
        const int TvInset = 2;

        readonly TvMirror _mirror;
        readonly VirtualMouseMethods.LowLevelMouseProc _proc;
        readonly CursorOverlay _overlay = new CursorOverlay();

        IntPtr _hook;
        bool _inside;
        PointF _virtual;
        Point _lastTv;
        int _buttons;

        public VirtualMouse(TvMirror mirror) {
            _mirror = mirror ?? throw new ArgumentNullException(nameof(mirror));
            _proc = HookProc;
        }

        /// <summary>Raised after the pointer left the mirror and is back on the main screen.</summary>
        public event EventHandler Exited;

        /// <summary>Raised right before the pointer moves onto the TV.</summary>
        public event EventHandler Entering;

        public bool IsInside {
            get { return _inside; }
        }

        public void Start() {
            if (_hook != IntPtr.Zero)
                return;

            _hook = VirtualMouseMethods.SetWindowsHookEx(VirtualMouseMethods.WH_MOUSE_LL, _proc,
                VirtualMouseMethods.GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
                throw new InvalidOperationException("Unable to install the mouse hook (error " + Marshal.GetLastWin32Error() + ").");
        }

        public void Stop() {
            Exit(null);
            if (_hook != IntPtr.Zero) {
                VirtualMouseMethods.UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
        }

        /// <summary>
        /// Returns the pointer to the main screen if the mirror can no longer host it
        /// (hidden, minimized, covered or the TV vanished).
        /// </summary>
        public void Validate() {
            if (_inside && (!CanHost() || _mirror.TvScreen == null))
                Exit(null);
        }

        private bool CanHost() {
            var form = _mirror.FindForm();
            //A disabled form means a modal dialog is open: input must stay on the main screen for it
            return form != null && form.Visible && VirtualMouseMethods.IsWindowEnabled(form.Handle) && form.WindowState != FormWindowState.Minimized && _mirror.Visible && _mirror.TvScreen != null;
        }

        private Rectangle ScreenArea {
            get { return _mirror.RectangleToScreen(_mirror.TvArea); }
        }

        private IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam) {
            if (code >= 0) {
                try {
                    if (Handle(wParam.ToInt32(), Marshal.PtrToStructure<VirtualMouseMethods.MsLlHookStruct>(lParam)))
                        return new IntPtr(1);
                }
                catch (Exception ex) {
                    Log.WriteException("Virtual mouse hook failed", ex);
                    Exit(null);
                }
            }
            return VirtualMouseMethods.CallNextHookEx(_hook, code, wParam, lParam);
        }

        /// <summary>Handles a mouse event. Returns true to swallow it.</summary>
        private bool Handle(int message, VirtualMouseMethods.MsLlHookStruct info) {
            //Our own SetCursorPos and other injected input go through untouched
            if ((info.Flags & VirtualMouseMethods.LLMHF_INJECTED) != 0)
                return false;

            var point = new Point(info.Point.X, info.Point.Y);

            if (!_inside) {
                if (message == VirtualMouseMethods.WM_MOUSEMOVE && ShouldEnter(point)) {
                    Enter(point);
                    return true;
                }
                return false;
            }

            switch (message) {
                case VirtualMouseMethods.WM_MOUSEMOVE:
                    Move(point);
                    return true;

                case VirtualMouseMethods.WM_LBUTTONDOWN:
                case VirtualMouseMethods.WM_RBUTTONDOWN:
                case VirtualMouseMethods.WM_MBUTTONDOWN:
                case VirtualMouseMethods.WM_XBUTTONDOWN:
                    _buttons++;
                    return false;

                case VirtualMouseMethods.WM_LBUTTONUP:
                case VirtualMouseMethods.WM_RBUTTONUP:
                case VirtualMouseMethods.WM_MBUTTONUP:
                case VirtualMouseMethods.WM_XBUTTONUP:
                    _buttons = Math.Max(0, _buttons - 1);
                    return false;

                default:
                    return false;
            }
        }

        private bool ShouldEnter(Point point) {
            if (!CanHost() || !ScreenArea.Contains(point))
                return false;

            //Only when the mirror is actually visible under the pointer (not covered by a menu or another window)
            var hit = VirtualMouseMethods.WindowFromPoint(new NPoint(point.X, point.Y));
            var root = VirtualMouseMethods.GetAncestor(hit, VirtualMouseMethods.GA_ROOT);
            var form = _mirror.FindForm();
            return form != null && root == form.Handle;
        }

        private void Enter(Point point) {
            Entering?.Invoke(this, EventArgs.Empty);

            _inside = true;
            _buttons = 0;
            _virtual = point;
            CursorHider.Hide();
            PlaceOnTv();
        }

        private void Move(Point point) {
            //The real cursor sits at _lastTv: the hook point is where the raw movement would take it
            float dx = point.X - _lastTv.X;
            float dy = point.Y - _lastTv.Y;
            var area = ScreenArea;
            var next = new PointF(_virtual.X + dx, _virtual.Y + dy);

            if (_buttons > 0) {
                //Dragging: keep the pointer on the TV
                next = new PointF(
                    Math.Max(area.Left, Math.Min(area.Right - 1, next.X)),
                    Math.Max(area.Top, Math.Min(area.Bottom - 1, next.Y)));
            }
            else if (!area.Contains(Point.Round(next))) {
                Exit(Point.Round(next));
                return;
            }

            _virtual = next;
            PlaceOnTv();
        }

        private void PlaceOnTv() {
            var tv = _mirror.TvScreen.Bounds;
            var area = ScreenArea;
            double x = tv.Left + (_virtual.X - area.Left) * tv.Width / area.Width;
            double y = tv.Top + (_virtual.Y - area.Top) * tv.Height / area.Height;
            _lastTv = new Point(
                (int)Math.Round(Math.Max(tv.Left + TvInset, Math.Min(tv.Right - 1 - TvInset, x))),
                (int)Math.Round(Math.Max(tv.Top + TvInset, Math.Min(tv.Bottom - 1 - TvInset, y))));

            VirtualMouseMethods.SetCursorPos(_lastTv.X, _lastTv.Y);
            _overlay.MoveTo(Point.Round(_virtual));
        }

        /// <summary>Leaves the TV, putting the real cursor at the given point (or the current fake pointer).</summary>
        private void Exit(Point? target) {
            if (!_inside)
                return;
            _inside = false;
            _buttons = 0;

            var back = target ?? Point.Round(_virtual);
            _overlay.Hide();
            VirtualMouseMethods.SetCursorPos(back.X, back.Y);
            CursorHider.Show();

            Exited?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose() {
            Stop();
            _overlay.Dispose();
        }

    }

}
