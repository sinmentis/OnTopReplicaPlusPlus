using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OnTopReplica.Native;
using OnTopReplica.Properties;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Redirects the audio output of whole applications (by executable path) to a given
    /// render endpoint and restores them afterwards.
    /// </summary>
    /// <remarks>
    /// Windows persists per-app endpoints per executable, and browsers play audio from
    /// child processes, so routing always targets every process of an executable.
    /// Every redirected executable is recorded in the settings before routing, so that a
    /// crash cannot leave an application stuck on the TV output (see <see cref="RestorePending"/>).
    /// </remarks>
    sealed class AudioRouter {

        readonly string _deviceId;

        //Routed executable path -> process IDs already switched
        readonly Dictionary<string, HashSet<int>> _routed = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);

        public AudioRouter(string deviceId) {
            if (string.IsNullOrEmpty(deviceId))
                throw new ArgumentNullException(nameof(deviceId));
            _deviceId = deviceId;
        }

        /// <summary>
        /// Makes the set of routed applications equal to the applications owning <paramref name="processIds"/>:
        /// new applications are routed to the TV endpoint, applications no longer listed are restored.
        /// </summary>
        public void Sync(IEnumerable<int> processIds) {
            var desired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pid in processIds) {
                var path = TvModeMethods.GetProcessImagePath(pid);
                if (path != null)
                    desired.Add(path);
            }

            foreach (var exe in _routed.Keys.Where(k => !desired.Contains(k)).ToList()) {
                Restore(exe);
            }

            if (desired.Count == 0)
                return;

            var running = GetProcessesByPath();
            foreach (var exe in desired) {
                if (!running.TryGetValue(exe, out var pids))
                    continue;

                if (!_routed.TryGetValue(exe, out var done)) {
                    //Throws if per-app routing is unavailable: let the caller report it
                    RememberPending(exe, GetCurrentEndpoint(pids));
                    done = new HashSet<int>();
                    _routed[exe] = done;
                }

                //Also catches processes spawned after routing started (e.g. new browser tabs)
                foreach (var pid in pids.Where(p => !done.Contains(p))) {
                    try {
                        AudioInterop.SetProcessRenderEndpoint(pid, _deviceId);
                        done.Add(pid);
                    }
                    catch (ArgumentException) {
                        //Process has no audio session (yet): retried on the next sync
                    }
                    catch (Exception ex) {
                        //Usually the process exited in the meantime
                        Log.WriteException("Unable to route audio of process " + pid, ex);
                        done.Add(pid);
                    }
                }
            }
        }

        /// <summary>
        /// Restores every application routed by this instance.
        /// </summary>
        public void RestoreAll() {
            foreach (var exe in _routed.Keys.ToList()) {
                try {
                    Restore(exe);
                }
                catch (Exception ex) {
                    Log.WriteException("Unable to restore audio routing of " + exe, ex);
                }
            }
        }

        void Restore(string exe) {
            _routed.Remove(exe);
            TryRestoreExecutable(exe, GetProcessesByPath());
        }

        /// <summary>
        /// Gets the endpoint an executable currently uses. Windows only answers for processes
        /// that own an audio session (others fail with E_INVALIDARG).
        /// </summary>
        static string GetCurrentEndpoint(List<int> pids) {
            foreach (var pid in pids) {
                try {
                    return AudioInterop.GetProcessRenderEndpoint(pid);
                }
                catch (ArgumentException) {
                }
            }
            //No process with an audio session: assume the system default
            return null;
        }

        static void RememberPending(string exe, string previousDevice) {
            var pending = Settings.Default.TvPendingAudioResets;
            if (pending.Any(p => string.Equals(p.ExePath, exe, StringComparison.OrdinalIgnoreCase)))
                return;

            pending.Add(new SerializableTvAudioReset { ExePath = exe, PreviousDevice = previousDevice });
            Settings.Default.Save();
        }

        /// <summary>
        /// Restores the original endpoint of an executable, if any of its processes is running.
        /// </summary>
        /// <returns>True if restored (and removed from the pending list).</returns>
        static bool TryRestoreExecutable(string exe, Dictionary<string, List<int>> running) {
            if (!running.TryGetValue(exe, out var pids))
                return false;

            var pending = Settings.Default.TvPendingAudioResets;
            var entry = pending.FirstOrDefault(p => string.Equals(p.ExePath, exe, StringComparison.OrdinalIgnoreCase));
            var previous = entry?.PreviousDevice;

            bool restored = false;
            foreach (var pid in pids) {
                try {
                    AudioInterop.SetProcessRenderEndpoint(pid, previous);
                    restored = true;
                }
                catch (ArgumentException) {
                    //Process without an audio session
                }
                catch (Exception ex) {
                    Log.WriteException("Unable to restore audio of process " + pid, ex);
                }
            }

            if (restored && entry != null) {
                pending.Remove(entry);
                Settings.Default.Save();
            }
            return restored;
        }

        /// <summary>
        /// Restores applications left redirected by a previous session that did not exit cleanly.
        /// Entries whose executable is not running are kept for a later attempt.
        /// </summary>
        public static void RestorePending() {
            var pending = Settings.Default.TvPendingAudioResets;
            if (pending.Count == 0)
                return;

            try {
                var running = GetProcessesByPath();
                foreach (var entry in pending.ToList()) {
                    if (TryRestoreExecutable(entry.ExePath, running))
                        Log.Write("Restored audio output of {0}", entry.ExePath);
                }
            }
            catch (Exception ex) {
                Log.WriteException("Unable to restore pending audio routing", ex);
            }
        }

        static Dictionary<string, List<int>> GetProcessesByPath() {
            var ret = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            foreach (var process in Process.GetProcesses()) {
                using (process) {
                    var path = TvModeMethods.GetProcessImagePath(process.Id);
                    if (path == null)
                        continue;

                    if (!ret.TryGetValue(path, out var list)) {
                        list = new List<int>();
                        ret[path] = list;
                    }
                    list.Add(process.Id);
                }
            }
            return ret;
        }

    }

}
