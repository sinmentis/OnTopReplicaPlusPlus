using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace OnTopReplica.Native {

    /// <summary>
    /// Watches top-level window changes of other processes (created, destroyed, shown, hidden,
    /// moved, restacked, minimized, cloaked, activated) through WinEvent hooks, instead of polling.
    /// </summary>
    /// <remarks>
    /// Out-of-context hooks: the callbacks arrive through the message loop of the thread that
    /// created the watcher (the UI thread). Bursts of events are coalesced into one
    /// <see cref="Changed"/> notification.
    /// </remarks>
    sealed partial class WinEventWatcher : IDisposable {

        const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        const uint WINEVENT_SKIPOWNPROCESS = 0x0002;

        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint EVENT_SYSTEM_MINIMIZESTART = 0x0016;
        public const uint EVENT_SYSTEM_MINIMIZEEND = 0x0017;
        public const uint EVENT_OBJECT_CREATE = 0x8000;
        public const uint EVENT_OBJECT_DESTROY = 0x8001;
        public const uint EVENT_OBJECT_SHOW = 0x8002;
        public const uint EVENT_OBJECT_HIDE = 0x8003;
        public const uint EVENT_OBJECT_REORDER = 0x8004;
        public const uint EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        public const uint EVENT_OBJECT_NAMECHANGE = 0x800C;
        public const uint EVENT_OBJECT_CLOAKED = 0x8017;
        public const uint EVENT_OBJECT_UNCLOAKED = 0x8018;

        const int OBJID_WINDOW = 0;
        const int CHILDID_SELF = 0;
        const uint GA_ROOT = 2;

        delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        [LibraryImport("user32.dll")]
        private static partial IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc callback, uint processId, uint threadId, uint flags);

        [DllImport("user32.dll")]
        static extern bool UnhookWinEvent(IntPtr hook);

        [LibraryImport("user32.dll")]
        private static partial IntPtr GetAncestor(IntPtr hwnd, uint flags);

        //Default event ranges: everything that changes which windows are visible, where and in which order
        static readonly uint[,] LayoutRanges = {
            { EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND },
            { EVENT_SYSTEM_MINIMIZESTART, EVENT_SYSTEM_MINIMIZEEND },
            { EVENT_OBJECT_CREATE, EVENT_OBJECT_REORDER },
            { EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE },
            { EVENT_OBJECT_CLOAKED, EVENT_OBJECT_UNCLOAKED }
        };

        readonly WinEventProc _callback;
        readonly uint[,] _ranges;
        readonly IntPtr[] _hooks;
        readonly Timer _coalesce;
        readonly Timer _fallback;
        bool _running;

        /// <param name="delay">Milliseconds to wait for more events before raising <see cref="Changed"/>.</param>
        /// <param name="fallbackInterval">Safety net: <see cref="Changed"/> is also raised this often (0 = never).</param>
        /// <param name="ranges">Inclusive {min, max} event ranges to hook (default: window layout changes).</param>
        public WinEventWatcher(int delay = 20, int fallbackInterval = 1000, uint[,] ranges = null) {
            _ranges = ranges ?? LayoutRanges;
            _hooks = new IntPtr[_ranges.GetLength(0)];
            //Kept in a field: the hooks call it after this constructor returns
            _callback = OnWinEvent;
            _coalesce = new Timer { Interval = Math.Max(1, delay) };
            _coalesce.Tick += (s, e) => {
                _coalesce.Stop();
                Changed?.Invoke(this, EventArgs.Empty);
            };
            if (fallbackInterval > 0) {
                _fallback = new Timer { Interval = fallbackInterval };
                _fallback.Tick += (s, e) => Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>Raised (coalesced) after top-level windows changed.</summary>
        public event EventHandler Changed;

        /// <summary>Raised immediately when a top-level window is destroyed.</summary>
        public event EventHandler<IntPtr> WindowDestroyed;

        public void Start() {
            if (_running)
                return;
            _running = true;
            for (int i = 0; i < _hooks.Length; i++)
                _hooks[i] = SetWinEventHook(_ranges[i, 0], _ranges[i, 1], IntPtr.Zero, _callback, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            _fallback?.Start();
        }

        public void Stop() {
            if (!_running)
                return;
            _running = false;
            for (int i = 0; i < _hooks.Length; i++) {
                if (_hooks[i] != IntPtr.Zero)
                    UnhookWinEvent(_hooks[i]);
                _hooks[i] = IntPtr.Zero;
            }
            _coalesce.Stop();
            _fallback?.Stop();
        }

        private void OnWinEvent(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time) {
            //Only whole windows: no carets, cursors, scroll bars or other accessible objects
            if (!_running || hwnd == IntPtr.Zero || idObject != OBJID_WINDOW || idChild != CHILDID_SELF)
                return;

            if (eventType == EVENT_OBJECT_DESTROY) {
                //The window is already gone, so it cannot be checked for being top-level
                WindowDestroyed?.Invoke(this, hwnd);
            }
            else if (GetAncestor(hwnd, GA_ROOT) != hwnd) {
                return;
            }

            if (!_coalesce.Enabled)
                _coalesce.Start();
        }

        public void Dispose() {
            Stop();
            _coalesce.Dispose();
            _fallback?.Dispose();
        }

    }

}
