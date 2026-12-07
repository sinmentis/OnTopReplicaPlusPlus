using System;
using System.IO;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Registers WindowRelay.exe as the native messaging host of its browser extension
    /// (Chrome and Edge, current user). Rewritten at every start so it follows the exe.
    /// </summary>
    static class TabAudioRegistration {

        public const string HostName = "com.sinmentis.windowrelay";
        /// <summary>ID of the unpacked extension shipped next to the exe (fixed by the manifest key).</summary>
        public const string ExtensionId = "nelifjjmllfdocllpkgfjjpegmhdphei";
        /// <summary>ID assigned by the Chrome Web Store.</summary>
        public const string StoreExtensionId = "pincbjilcflkjbklinjlleemmddhojhb";

        static readonly string[] BrowserKeys = {
            @"Software\Google\Chrome\NativeMessagingHosts\" + HostName,
            @"Software\Microsoft\Edge\NativeMessagingHosts\" + HostName,
        };

        /// <summary>Folder of the unpacked extension shipped next to the exe.</summary>
        public static string ExtensionFolder {
            get { return Path.Combine(AppContext.BaseDirectory, "BrowserExtension"); }
        }

        public static void Register() {
            try {
                var exe = Environment.ProcessPath;
                if (string.IsNullOrEmpty(exe) || string.IsNullOrEmpty(AppPaths.PrivateDataFolderPath))
                    return;

                var manifestPath = Path.Combine(AppPaths.PrivateDataFolderPath, HostName + ".json");
                var manifest = new JsonObject {
                    ["name"] = HostName,
                    ["description"] = "WindowRelay tab audio",
                    ["path"] = exe,
                    ["type"] = "stdio",
                    ["allowed_origins"] = new JsonArray(
                        "chrome-extension://" + ExtensionId + "/",
                        "chrome-extension://" + StoreExtensionId + "/"),
                };
                var json = manifest.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                if (!File.Exists(manifestPath) || File.ReadAllText(manifestPath) != json)
                    File.WriteAllText(manifestPath, json);

                foreach (var key in BrowserKeys) {
                    using (var reg = Registry.CurrentUser.CreateSubKey(key)) {
                        if (!string.Equals(reg.GetValue(null) as string, manifestPath, StringComparison.OrdinalIgnoreCase))
                            reg.SetValue(null, manifestPath);
                    }
                }
            }
            catch (Exception ex) {
                Log.WriteException("Unable to register the browser extension host", ex);
            }
        }

    }

}
