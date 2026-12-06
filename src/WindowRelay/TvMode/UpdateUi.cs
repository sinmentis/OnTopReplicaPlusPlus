using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using OnTopReplica.Properties;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// The "check for updates" dialog: checking → available (with release notes) → downloading →
    /// restart. Errors offer the download page instead.
    /// </summary>
    static class UpdateUi {

        static bool _open;

        /// <summary>Raised (posted to the UI loop) when the update is installed and the app must exit.</summary>
        public static event EventHandler RestartRequested;

        /// <summary>Shows the dialog. Pass a known update to skip the check.</summary>
        public static void Show(IWin32Window owner, UpdateInfo known = null) {
            if (_open)
                return;
            _open = true;

            var flow = new Flow();
            try {
                var first = known != null ? flow.Available(known) : flow.Checking();
                if (owner != null)
                    TaskDialog.ShowDialog(owner, first, TaskDialogStartupLocation.CenterOwner);
                else
                    TaskDialog.ShowDialog(first, TaskDialogStartupLocation.CenterScreen);
            }
            finally {
                flow.Cancel.Cancel();
                _open = false;
            }

            if (flow.Restart)
                BeginRestart();
        }

        static void BeginRestart() {
            //Unwind any modal dialog (settings, about) before the app exits
            foreach (Form form in Application.OpenForms) {
                if (form.Modal) {
                    form.BeginInvoke(new Action(form.Close));
                }
            }
            SynchronizationContext.Current.Post(_ => RestartRequested?.Invoke(null, EventArgs.Empty), null);
        }

        /// <summary>Release notes are Markdown; keep them readable as plain text.</summary>
        static string PlainNotes(string markdown) {
            var lines = new System.Collections.Generic.List<string>();
            foreach (var raw in markdown.Replace("\r", string.Empty).Split('\n')) {
                string line = raw.TrimEnd();
                if (line.StartsWith("<!--") || line.StartsWith("**Full Changelog**"))
                    continue;
                line = Regex.Replace(line, @"^#+\s*", string.Empty);
                line = Regex.Replace(line, @"^\s*[-*]\s+", "• ");
                line = Regex.Replace(line, @"\[([^\]]+)\]\([^)]+\)", "$1");
                line = Regex.Replace(line, @" in https://\S+$", string.Empty);
                line = line.Replace("**", string.Empty).Replace("`", string.Empty);
                if (line.Length == 0 && (lines.Count == 0 || lines[lines.Count - 1].Length == 0))
                    continue;
                lines.Add(line);
            }
            string text = string.Join(Environment.NewLine, lines).Trim();
            return text.Length > 1500 ? text.Substring(0, 1500) + "…" : text;
        }

        static string Display(Version version) {
            return "v" + version.ToString(3);
        }

        sealed class Flow {

            public readonly CancellationTokenSource Cancel = new CancellationTokenSource();
            public bool Restart;

            static TaskDialogPage NewPage(string heading, string text, TaskDialogIcon icon) {
                return new TaskDialogPage {
                    Caption = "WindowRelay",
                    Heading = heading,
                    Text = text,
                    Icon = icon,
                    AllowCancel = true,
                    SizeToContent = true
                };
            }

            static void Navigate(TaskDialogPage from, TaskDialogPage to) {
                if (from.BoundDialog != null)
                    from.Navigate(to);
            }

            public TaskDialogPage Checking() {
                var page = NewPage(Strings.UpdateChecking, null, TaskDialogIcon.None);
                page.ProgressBar = new TaskDialogProgressBar(TaskDialogProgressBarState.Marquee);
                page.Buttons.Add(TaskDialogButton.Cancel);
                page.Created += async (s, e) => {
                    try {
                        var update = await Updater.CheckAsync(Cancel.Token);
                        Settings.Default.LastUpdateCheck = DateTime.UtcNow;
                        Navigate(page, update == null ? UpToDate() : Available(update));
                    }
                    catch (Exception ex) {
                        if (Cancel.IsCancellationRequested)
                            return;
                        Log.WriteException("Update check failed", ex);
                        Navigate(page, Failed(Strings.UpdateCheckFailed, ex.Message, AppStrings.UpdateFeed));
                    }
                };
                return page;
            }

            TaskDialogPage UpToDate() {
                var page = NewPage(Strings.UpdateUpToDate, string.Format(Strings.UpdateUpToDateDetail, Display(Updater.CurrentVersion)),
                    TaskDialogIcon.ShieldSuccessGreenBar);
                page.Buttons.Add(TaskDialogButton.OK);
                return page;
            }

            public TaskDialogPage Available(UpdateInfo update) {
                var page = NewPage(string.Format(Strings.UpdateAvailable, Display(update.Version)),
                    string.Format(Strings.UpdateAvailableDetail, Display(Updater.CurrentVersion)),
                    TaskDialogIcon.Information);

                if (!string.IsNullOrWhiteSpace(update.Notes)) {
                    page.Expander = new TaskDialogExpander(PlainNotes(update.Notes)) {
                        CollapsedButtonText = Strings.UpdateReleaseNotes,
                        ExpandedButtonText = Strings.UpdateReleaseNotes,
                        Position = TaskDialogExpanderPosition.AfterFootnote
                    };
                }

                bool inPlace = update.PackageUrl != null && Updater.CanInstallInPlace();
                var primary = new TaskDialogButton(inPlace ? Strings.UpdateNow : Strings.UpdateOpenPage) { AllowCloseDialog = !inPlace };
                primary.Click += (s, e) => {
                    if (inPlace)
                        Navigate(page, Downloading(update));
                    else
                        Shell.Execute(update.PageUrl);
                };
                page.Buttons.Add(primary);
                page.Buttons.Add(new TaskDialogButton(Strings.UpdateLater));
                page.DefaultButton = primary;
                return page;
            }

            TaskDialogPage Downloading(UpdateInfo update) {
                var page = NewPage(Strings.UpdateDownloading, Display(update.Version), TaskDialogIcon.None);
                page.ProgressBar = new TaskDialogProgressBar { Minimum = 0, Maximum = 100, Value = 0 };
                page.Buttons.Add(TaskDialogButton.Cancel);
                page.Created += async (s, e) => {
                    var progress = new Progress<int>(percent => {
                        if (page.BoundDialog != null)
                            page.ProgressBar.Value = percent;
                    });
                    try {
                        await Updater.InstallAsync(update, progress, Cancel.Token);
                        //Installed: restart even if the dialog was dismissed meanwhile
                        if (page.BoundDialog != null) {
                            Restart = true;
                            page.BoundDialog.Close();
                        }
                        else {
                            BeginRestart();
                        }
                    }
                    catch (Exception ex) {
                        if (Cancel.IsCancellationRequested)
                            return;
                        Log.WriteException("Update failed", ex);
                        Navigate(page, Failed(Strings.UpdateFailed, ex.Message, update.PageUrl));
                    }
                };
                return page;
            }

            static TaskDialogPage Failed(string heading, string detail, string downloadPage) {
                var page = NewPage(heading, detail, TaskDialogIcon.Warning);
                var open = new TaskDialogButton(Strings.UpdateOpenPage);
                open.Click += (s, e) => Shell.Execute(downloadPage);
                page.Buttons.Add(open);
                page.Buttons.Add(TaskDialogButton.Close);
                return page;
            }

        }

    }

}
