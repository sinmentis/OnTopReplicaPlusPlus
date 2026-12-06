using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Keeps a single tray application per user session: a second launch asks the running one
    /// to show its remote instead of adding another tray icon.
    /// </summary>
    static partial class SingleInstance {

        // Share the previous name's mutex and message to prevent duplicate tray instances during upgrades.
        const string MutexName = @"Local\OnTopReplicaPlusPlus.TrayApp";

        static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);
        const uint ASFW_ANY = unchecked((uint)-1);

        /// <summary>Message the running instance answers by showing its remote.</summary>
        public static readonly uint ShowMessage = RegisterWindowMessage("OnTopReplicaPlusPlus.ShowRemote");

        static Mutex _mutex;

        /// <summary>Claims the tray role. Returns false if another instance already holds it.</summary>
        public static bool TryClaim() {
            _mutex = new Mutex(true, MutexName, out bool created);
            if (created)
                return true;

            _mutex.Dispose();
            _mutex = null;
            return false;
        }

        public static void Release() {
            if (_mutex == null)
                return;
            _mutex.ReleaseMutex();
            _mutex.Dispose();
            _mutex = null;
        }

        /// <summary>Asks the running instance to show its remote (and lets it take the foreground).</summary>
        public static void SignalRunningInstance() {
            AllowSetForegroundWindow(ASFW_ANY);
            PostMessage(HWND_BROADCAST, ShowMessage, IntPtr.Zero, IntPtr.Zero);
        }

        [LibraryImport("user32.dll", EntryPoint = "RegisterWindowMessageW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        private static partial uint RegisterWindowMessage(string lpString);

        [LibraryImport("user32.dll", EntryPoint = "PostMessageW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool AllowSetForegroundWindow(uint dwProcessId);

    }

}
