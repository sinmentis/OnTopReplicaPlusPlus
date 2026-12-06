using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using OnTopReplica.Properties;
using OnTopReplica.Update;

namespace OnTopReplica {
    
    static class Program {

        public static PlatformSupport Platform { get; private set; }

        public static UpdateManager Update { get; private set; }

        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args) {
            try {
                AppPaths.SetupPaths();
            }
            catch (Exception ex) {
                MessageBox.Show(string.Format("Unable to setup application folders: {0}", ex), "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            Log.Write("Launching OnTopReplica v.{0}", Application.ProductVersion);

            //Hook fatal abort handler
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CurrentDomain_UnhandledException);

            //Initialize and check for platform support
            Platform = PlatformSupport.Create();
            if (!Platform.CheckCompatibility())
                return;
            Platform.PreHandleFormInit();

            Log.Write("Platform support initialized");

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            //Update settings if needed
            if (Settings.Default.MustUpdate) {
                Settings.Default.Upgrade();
                Settings.Default.MustUpdate = false;
            }

            //Load language
            Localization.Initialize(Settings.Default.Language);

            //One instance per session: a second launch just brings up the running window
            if (!TvMode.SingleInstance.TryClaim()) {
                Log.Write("Already running: showing the existing window");
                TvMode.SingleInstance.SignalRunningInstance();
                return;
            }

            //Undo TV mode state left behind by a session that did not exit cleanly
            TvMode.CursorHider.RestoreIfLeftHidden();
            TvMode.AudioRouter.RestorePending();
            Application.ApplicationExit += (s, e) => TvMode.CursorHider.Show();

            using (var app = new TvMode.TrayApp()) {
                InitializeUpdates(app.UpdateHost);

                Log.Write("Entering application loop");
                Application.Run(app);
            }
            TvMode.SingleInstance.Release();

            Log.Write("Persisting settings");
            Settings.Default.Save();

            Log.Write("Shutting down OnTopReplica");
        }

        static void InitializeUpdates(System.Windows.Forms.Form host) {
            Update = new UpdateManager(host);
            Update.UpdateCheckCompleted += new EventHandler<UpdateCheckCompletedEventArgs>(UpdateManager_CheckCompleted);
            //Automatic update checking is disabled in this fork: updates are obtained
            //manually from the GitHub releases page (see the About panel's button).
        }

        /// <summary>
        /// Callback that handles update checking.
        /// </summary>
        static void UpdateManager_CheckCompleted(object sender, UpdateCheckCompletedEventArgs e) {
            if (e.Success && e.Information != null) {
                Log.Write("Update check successful (latest version is {0})", e.Information.LatestVersion);

                if (e.Information.IsNewVersionAvailable) {
                    Update.ConfirmAndInstall();
                }
            }
            else {
                Log.WriteException("Unable to check for updates", e.Error);
            }
        }

        static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e) {
            //Never leave the user without a cursor or with the cursor clipped
            try {
                TvMode.CursorHider.Show();
                Native.TvModeMethods.ReleaseCursorClip();
            }
            catch (Exception) {
            }

            Log.WriteException("Unhandled exception", e.ExceptionObject as Exception);

            string path = AppPaths.GenerateCrashDumpPath();

            using (var s = new FileStream(path, FileMode.Create)) {
                using (var sw = new StreamWriter(s)) {
                    sw.WriteLine("OnTopReplicaPlusPlus Dump file");
                    sw.WriteLine("This file has been created because OnTopReplicaPlusPlus crashed.");
                    sw.WriteLine("Please report it at https://github.com/sinmentis/OnTopReplicaPlusPlus/issues to help fix the bug that caused the crash.");
                    sw.WriteLine();

                    sw.WriteLine("Last exception:");
                    sw.WriteLine(e.ExceptionObject.ToString());
                    sw.WriteLine();

                    sw.WriteLine("Last log entries:");
                    foreach (var logEntry in Log.Queue) {
                        sw.WriteLine(logEntry);
                    }
                    sw.WriteLine();

                    sw.WriteLine("OnTopReplica v.{0}", Application.ProductVersion);
                    sw.WriteLine("OS: {0}", Environment.OSVersion.ToString());
                    sw.WriteLine(".NET: {0}", Environment.Version.ToString());
                    sw.WriteLine("DWM: {0}", WindowsFormsAero.OsSupport.IsCompositionEnabled);
                    sw.WriteLine("Launch command: {0}", Environment.CommandLine);
                    sw.WriteLine("UTC time: {0} {1}", DateTime.UtcNow.ToShortDateString(), DateTime.UtcNow.ToShortTimeString());
                }
            }
        }

    }
}
