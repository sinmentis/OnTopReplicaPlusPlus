using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using OnTopReplica.Properties;
using OnTopReplica.StartupOptions;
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

            //Load startup options
            var options = StartupOptions.Factory.CreateOptions(args);
            string optionsMessage = options.DebugMessage;
            if (!string.IsNullOrEmpty(optionsMessage)) { //show dialog if debug message present or if parsing failed
                var dlg = new CommandLineReportForm(options.Status, optionsMessage);
                dlg.ShowDialog();
            }
            if (options.Status == CliStatus.Information || options.Status == CliStatus.Error)
                return;
            
            //Load language
            Localization.Initialize(Settings.Default.Language);

            //One tray application per session. A second plain launch just brings up the running
            //remote; a launch with command line options opens an extra classic clone window
            //(several clones at once, as in OnTopReplica) without a tray icon of its own.
            bool isTrayInstance = TvMode.SingleInstance.TryClaim();
            if (!isTrayInstance && args.Length == 0) {
                Log.Write("Already running: showing the existing remote");
                TvMode.SingleInstance.SignalRunningInstance();
                return;
            }

            if (isTrayInstance) {
                //Undo TV mode state left behind by a session that did not exit cleanly
                TvMode.CursorHider.RestoreIfLeftHidden();
                TvMode.AudioRouter.RestorePending();
                Application.ApplicationExit += (s, e) => TvMode.CursorHider.Show();

                //Runs from the tray: the TV remote is the main surface, the classic clone window opens
                //on demand (or right away when started with command line options)
                using (var app = new TvMode.TrayApp(options, args.Length > 0, CreateMainForm)) {
                    InitializeUpdates(app.UpdateHost);

                    Log.Write("Entering application loop");
                    Application.Run(app);
                }
                TvMode.SingleInstance.Release();
            }
            else {
                using (var form = CreateMainForm(options)) {
                    form.FormClosed += (s, e) => PersistMainFormState(form);
                    InitializeUpdates(form);

                    Log.Write("Entering application loop (classic clone only)");
                    Application.Run(form);
                }
            }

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

        static MainForm CreateMainForm(Options options) {
            return new MainForm(options ?? StartupOptions.Factory.CreateOptions(new string[0]));
        }

        /// <summary>
        /// Stores the classic clone window's state so it is restored next time it opens.
        /// </summary>
        public static void PersistMainFormState(MainForm form) {
            //Re-enable chrome to store correct position (position is stored always WITH chrome: when restoring fails, the position stays ok)
            Settings.Default.RestoreLastShowChrome = form.IsChromeVisible;
            if (!form.IsChromeVisible)
                form.IsChromeVisible = true;

            Log.Write("Last position before closing: {0}, size: {1}", form.Location, form.Size);
            Settings.Default.RestoreLastPosition = form.Location;
            Settings.Default.RestoreLastSize = form.ClientSize;

            //Persist the current opacity so it is restored on the next launch
            Settings.Default.Opacity = (byte)Math.Round(form.Opacity * 255.0);

            //Store last thumbnail, if any
            if (form.ThumbnailPanel.IsShowingThumbnail && form.CurrentThumbnailWindowHandle != null) {
                Settings.Default.RestoreLastWindowTitle = form.CurrentThumbnailWindowHandle.Title;
                Settings.Default.RestoreLastWindowHwnd = form.CurrentThumbnailWindowHandle.Handle.ToInt64();
                Settings.Default.RestoreLastWindowClass = form.CurrentThumbnailWindowHandle.Class;
            }
            else {
                Settings.Default.RestoreLastWindowTitle = string.Empty;
                Settings.Default.RestoreLastWindowHwnd = 0;
                Settings.Default.RestoreLastWindowClass = string.Empty;
            }

            //Store the last selected region (crop), if any, so it can be re-applied next time.
            Settings.Default.RestoreLastRegion = form.SelectedThumbnailRegion;
            Log.Write("Persisting last region: {0}", (object)form.SelectedThumbnailRegion ?? "(none)");

            Settings.Default.Save();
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
