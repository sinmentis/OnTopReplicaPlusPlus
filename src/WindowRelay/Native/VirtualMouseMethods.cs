using System;
using System.Runtime.InteropServices;

namespace OnTopReplica.Native {

    /// <summary>
    /// Native helpers for the TV remote: low-level mouse hook, cursor positioning and
    /// system cursor replacement, top-level window z-order enumeration.
    /// </summary>
    static partial class VirtualMouseMethods {

        #region Low-level mouse hook

        public const int WH_MOUSE_LL = 14;

        public const int WM_MOUSEMOVE = 0x0200;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_LBUTTONUP = 0x0202;
        public const int WM_RBUTTONDOWN = 0x0204;
        public const int WM_RBUTTONUP = 0x0205;
        public const int WM_MBUTTONDOWN = 0x0207;
        public const int WM_MBUTTONUP = 0x0208;
        public const int WM_XBUTTONDOWN = 0x020B;
        public const int WM_XBUTTONUP = 0x020C;

        public const uint LLMHF_INJECTED = 0x01;

        [StructLayout(LayoutKind.Sequential)]
        public struct MsLlHookStruct {
            public NPoint Point;
            public uint MouseData;
            public uint Flags;
            public uint Time;
            public IntPtr ExtraInfo;
        }

        public delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

        [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
        public static partial IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc proc, IntPtr hMod, uint threadId);

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool UnhookWindowsHookEx(IntPtr hook);

        [LibraryImport("user32.dll")]
        public static partial IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

        [LibraryImport("kernel32.dll", EntryPoint = "GetModuleHandleW", StringMarshalling = StringMarshalling.Utf16)]
        public static partial IntPtr GetModuleHandle(string moduleName);

        #endregion

        #region Cursor

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetCursorPos(int x, int y);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GetCursorPos(out NPoint point);

        [LibraryImport("user32.dll", SetLastError = true)]
        public static partial IntPtr CreateCursor(IntPtr hInst, int xHotSpot, int yHotSpot, int width, int height, byte[] andPlane, byte[] xorPlane);

        [LibraryImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SetSystemCursor(IntPtr cursor, uint id);

        public const uint SPI_SETCURSORS = 0x0057;

        [LibraryImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool SystemParametersInfo(uint action, uint param, IntPtr vParam, uint winIni);

        [LibraryImport("user32.dll")]
        public static partial int GetSystemMetrics(int index);

        public const int SM_CXCURSOR = 13;
        public const int SM_CYCURSOR = 14;

        #endregion

        #region Windows

        public const uint GW_HWNDNEXT = 2;
        public const uint GA_ROOT = 2;

        [LibraryImport("user32.dll")]
        public static partial IntPtr GetTopWindow(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        public static partial IntPtr GetWindow(IntPtr hWnd, uint cmd);

        [LibraryImport("user32.dll")]
        public static partial IntPtr GetAncestor(IntPtr hWnd, uint flags);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsWindowEnabled(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        public static partial IntPtr WindowFromPoint(NPoint point);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsIconic(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool IsWindowVisible(IntPtr hWnd);

        [LibraryImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static partial bool GetWindowRect(IntPtr hWnd, out NRectangle rect);

        const int DWMWA_CLOAKED = 14;

        [LibraryImport("dwmapi.dll")]
        private static partial int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);

        /// <summary>Gets whether a window is cloaked (e.g. on another virtual desktop or a suspended UWP app).</summary>
        public static bool IsCloaked(IntPtr hWnd) {
            return DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;
        }

        #endregion

    }

}
