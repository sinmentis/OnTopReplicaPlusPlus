using System;
using System.IO;
using Microsoft.Win32;

namespace OnTopReplica.TvMode {

    static class StartupRegistration {

        const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string ValueName = "WindowRelay";

        public static bool IsEnabled() {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            if (runKey == null)
                return false;

            using var approvedKey = Registry.CurrentUser.OpenSubKey(ApprovedKeyPath);
            return IsEnabled(runKey, approvedKey, ExecutablePath());
        }

        public static bool SetEnabled(bool enabled) {
            string path = ExecutablePath();
            using var runKey = enabled
                ? Registry.CurrentUser.CreateSubKey(RunKeyPath)
                : Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
            if (runKey == null) {
                if (!enabled)
                    return true;
                throw new IOException("Unable to open the Windows startup registry key.");
            }

            using var approvedKey = enabled ? Registry.CurrentUser.OpenSubKey(ApprovedKeyPath) : null;
            return SetEnabled(runKey, approvedKey, path, enabled);
        }

        static bool IsEnabled(RegistryKey runKey, RegistryKey approvedKey, string path) {
            return IsCurrentEntry(runKey, path) && IsApproved(approvedKey);
        }

        static bool SetEnabled(RegistryKey runKey, RegistryKey approvedKey, string path, bool enabled) {
            if (enabled) {
                string command = Quote(path);
                if (command.Length > 260)
                    throw new PathTooLongException("The Windows startup command exceeds 260 characters.");
                bool approved = IsApproved(approvedKey);
                runKey.SetValue(ValueName, command, RegistryValueKind.String);
                return approved;
            }

            if (IsCurrentEntry(runKey, path))
                runKey.DeleteValue(ValueName, false);
            return true;
        }

        static bool IsCurrentEntry(RegistryKey runKey, string path) {
            return string.Equals(runKey.GetValue(ValueName) as string, Quote(path), StringComparison.OrdinalIgnoreCase);
        }

        // Windows keeps disabled entries in Run and records their state separately.
        static bool IsApproved(RegistryKey approvedKey) {
            object value = approvedKey?.GetValue(ValueName);
            if (value == null)
                return true;
            if (!(value is byte[] state) || state.Length == 0)
                throw new InvalidDataException("Invalid Windows startup approval state.");

            switch (state[0]) {
                case 2:
                case 6:
                    return true;
                case 3:
                case 7:
                    return false;
                default:
                    throw new InvalidDataException($"Unknown Windows startup approval state: {state[0]}.");
            }
        }

        static string ExecutablePath() {
            string path = Environment.ProcessPath;
            if (string.IsNullOrEmpty(path))
                throw new InvalidOperationException("Unable to determine the application executable.");

            if (string.Equals(Path.GetFileName(path), "dotnet.exe", StringComparison.OrdinalIgnoreCase)) {
                path = Path.Combine(AppContext.BaseDirectory, "WindowRelay.exe");
                if (!File.Exists(path))
                    throw new FileNotFoundException("Run WindowRelay.exe directly to enable startup.", path);
            }
            return path;
        }

        static string Quote(string path) {
            return "\"" + path + "\"";
        }
    }

}
