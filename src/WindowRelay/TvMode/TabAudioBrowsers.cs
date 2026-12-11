using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// The Chromium browsers the tab audio extension supports, and the few things WindowRelay
    /// does in them on the user's behalf: opening setup pages and pressing the extension shortcut.
    /// </summary>
    static partial class TabAudioBrowsers {

        public sealed class Browser {
            public string Name { get; init; }
            public string Path { get; init; }
            /// <summary>Scheme of the internal pages ("chrome" or "edge").</summary>
            public string Scheme { get; init; }
            public override string ToString() => Name;
        }

        /// <summary>Supported browsers installed on this computer.</summary>
        public static IList<Browser> Installed() {
            var list = new List<Browser>();
            Add(list, "Google Chrome", "chrome", "chrome.exe", @"Google\Chrome\Application\chrome.exe");
            Add(list, "Microsoft Edge", "edge", "msedge.exe", @"Microsoft\Edge\Application\msedge.exe");
            return list;
        }

        /// <summary>The supported browser that owns this executable, or null.</summary>
        public static Browser FromPath(string path) {
            if (string.IsNullOrEmpty(path))
                return null;
            var file = System.IO.Path.GetFileName(path);
            if (file.Equals("chrome.exe", StringComparison.OrdinalIgnoreCase))
                return new Browser { Name = "Google Chrome", Scheme = "chrome", Path = path };
            if (file.Equals("msedge.exe", StringComparison.OrdinalIgnoreCase))
                return new Browser { Name = "Microsoft Edge", Scheme = "edge", Path = path };
            return null;
        }

        private static void Add(List<Browser> list, string name, string scheme, string exe, string relative) {
            var path = FindExecutable(exe, relative);
            if (path != null)
                list.Add(new Browser { Name = name, Scheme = scheme, Path = path });
        }

        private static string FindExecutable(string exe, string relative) {
            foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) {
                try {
                    using (var key = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\" + exe)) {
                        if (key?.GetValue(null) is string path && File.Exists(path.Trim('"')))
                            return path.Trim('"');
                    }
                }
                catch (Exception) {
                }
            }
            foreach (var root in new[] {
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) }) {
                if (string.IsNullOrEmpty(root))
                    continue;
                var path = System.IO.Path.Combine(root, relative);
                if (File.Exists(path))
                    return path;
            }
            return null;
        }

        /// <summary>Opens an internal page (e.g. "extensions") of the browser in a new tab.</summary>
        public static void OpenPage(Browser browser, string page) {
            try {
                Process.Start(new ProcessStartInfo(browser.Path, browser.Scheme + "://" + page) { UseShellExecute = false });
            }
            catch (Exception ex) {
                Log.WriteException("Unable to open " + page + " in " + browser.Path, ex);
            }
        }

        public static string ExtensionsPage => "extensions";
        public static string ShortcutsPage => "extensions/shortcuts";

        /// <summary>Site settings of the extension, where the microphone permission is set.</summary>
        public static string PermissionsPage(string extensionId) =>
            "settings/content/siteDetails?site=" + Uri.EscapeDataString("chrome-extension://" + (extensionId ?? TabAudioRegistration.StoreExtensionId));

        public static string StoreUrl => "https://chromewebstore.google.com/detail/" + TabAudioRegistration.StoreExtensionId;

        /// <summary>Opens a web page in the browser (so that a store install lands in that browser).</summary>
        public static void OpenUrl(Browser browser, string url) {
            try {
                Process.Start(new ProcessStartInfo(browser.Path, url) { UseShellExecute = false });
            }
            catch (Exception ex) {
                Log.WriteException("Unable to open " + url + " in " + browser.Path, ex);
            }
        }

        #region Shortcut

        /// <summary>
        /// Brings the browser window to the front and presses the extension shortcut, which is the only
        /// way to start a tab capture without clicking in the browser (Chrome requires a user gesture).
        /// Returns false when the shortcut cannot be typed.
        /// </summary>
        public static async Task<bool> PressShortcut(IntPtr window, string shortcut, CancellationToken token) {
            var keys = ParseShortcut(shortcut);
            if (keys == null)
                return false;

            token.ThrowIfCancellationRequested();
            WindowManagerMethods.SetForegroundWindow(window);
            await Task.Delay(150, token);
            token.ThrowIfCancellationRequested();
            if (WindowManagerMethods.GetForegroundWindow() != window) {
                Log.Write("Tab audio: the browser window did not come to the front");
                return false;
            }

            var inputs = new List<INPUT>();
            foreach (var key in keys)
                inputs.Add(KeyInput(key, false));
            foreach (var key in Enumerable.Reverse(keys))
                inputs.Add(KeyInput(key, true));
            var array = inputs.ToArray();
            if (SendInput((uint)array.Length, array, Marshal.SizeOf<INPUT>()) == array.Length)
                return true;
            Log.Write("Tab audio: unable to send the extension shortcut (Win32 error {0})", Marshal.GetLastPInvokeError());
            return false;
        }

        /// <summary>Converts a Chrome shortcut ("Alt+Shift+Y", "Ctrl+Comma", "MediaPlayPause") into virtual keys.</summary>
        public static ushort[] ParseShortcut(string shortcut) {
            if (string.IsNullOrWhiteSpace(shortcut))
                return null;
            var keys = new List<ushort>();
            foreach (var raw in shortcut.Split('+')) {
                var part = raw.Trim();
                ushort key = part switch {
                    "Ctrl" or "Command" or "MacCtrl" => 0x11,
                    "Alt" => 0x12,
                    "Shift" => 0x10,
                    "Comma" or "," => 0xBC,
                    "Period" or "." => 0xBE,
                    "Space" => 0x20,
                    "Home" => 0x24,
                    "End" => 0x23,
                    "PageUp" => 0x21,
                    "PageDown" => 0x22,
                    "Insert" => 0x2D,
                    "Delete" => 0x2E,
                    "Left" => 0x25,
                    "Up" => 0x26,
                    "Right" => 0x27,
                    "Down" => 0x28,
                    "MediaNextTrack" => 0xB0,
                    "MediaPrevTrack" => 0xB1,
                    "MediaStop" => 0xB2,
                    "MediaPlayPause" => 0xB3,
                    _ => 0
                };
                if (key == 0 && part.Length == 1 && char.IsLetterOrDigit(part[0]))
                    key = char.ToUpperInvariant(part[0]);
                if (key == 0 && part.Length >= 2 && part[0] == 'F' && int.TryParse(part.Substring(1), out int f) && f >= 1 && f <= 24)
                    key = (ushort)(0x70 + f - 1);
                if (key == 0)
                    return null;
                keys.Add(key);
            }
            return keys.ToArray();
        }

        private static INPUT KeyInput(ushort key, bool up) {
            uint flags = up ? KEYEVENTF_KEYUP : 0;
            if (key >= 0x21 && key <= 0x2E)
                flags |= KEYEVENTF_EXTENDEDKEY;
            return new INPUT { type = INPUT_KEYBOARD, ki = new KEYBDINPUT { wVk = key, dwFlags = flags } };
        }

        const uint INPUT_KEYBOARD = 1;
        const uint KEYEVENTF_EXTENDEDKEY = 0x1;
        const uint KEYEVENTF_KEYUP = 0x2;

        [StructLayout(LayoutKind.Sequential)]
        struct KEYBDINPUT {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        //KEYBDINPUT padded to the size of the largest union member (MOUSEINPUT)
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT {
            public uint type;
            public KEYBDINPUT ki;
            public long padding;
        }

        [LibraryImport("user32.dll", SetLastError = true)]
        private static partial uint SendInput(uint count, [In] INPUT[] inputs, int size);

        #endregion

    }

}
