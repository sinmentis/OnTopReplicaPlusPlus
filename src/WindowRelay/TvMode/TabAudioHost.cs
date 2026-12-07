using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OnTopReplica.Native;

namespace OnTopReplica.TvMode {

    /// <summary>
    /// Native messaging host for the WindowRelay browser extension: the browser starts
    /// WindowRelay.exe with the extension origin as argument and talks to it over stdio
    /// (4-byte little-endian length + UTF-8 JSON). The host relays every message to the running
    /// WindowRelay app through a per-user named pipe (one JSON object per line).
    /// </summary>
    static partial class TabAudioHost {

        const int MaxMessageBytes = 1024 * 1024;
        const int ConnectTimeoutMs = 1000;
        const int RetryDelayMs = 2000;

        static readonly object _stdoutLock = new object();
        static Stream _stdout;
        static StreamWriter _pipeWriter;
        static readonly object _pipeLock = new object();

        /// <summary>Gets whether the arguments are those of a native messaging launch.</summary>
        public static bool IsHostLaunch(string[] args) {
            return args != null && args.Length > 0 && args[0].StartsWith("chrome-extension://", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Per-user pipe shared by the host and the app.</summary>
        public static string PipeName {
            get {
                var sid = WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
                return "WindowRelay.TabAudio." + sid + "." + Process.GetCurrentProcess().SessionId;
            }
        }

        /// <summary>Runs the host until the browser closes stdin.</summary>
        public static int Run() {
            var stdin = Console.OpenStandardInput();
            _stdout = Console.OpenStandardOutput();
            var browser = FindBrowserPath();

            var pipeThread = new Thread(() => PipeLoop(browser)) { IsBackground = true, Name = "TabAudioPipe" };
            pipeThread.Start();

            try {
                while (true) {
                    var message = ReadFrame(stdin);
                    if (message == null)
                        return 0;
                    ToApp(message);
                }
            }
            catch (Exception) {
                return 1;
            }
        }

        static void PipeLoop(string browser) {
            bool? connected = null;
            while (true) {
                //Asynchronous: a synchronous handle would block writes while the read is pending
                using (var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous)) {
                    try {
                        pipe.Connect(ConnectTimeoutMs);
                    }
                    catch (Exception) {
                        if (connected != false) {
                            connected = false;
                            ToBrowser("{\"type\":\"bridge\",\"connected\":false}");
                        }
                        Thread.Sleep(RetryDelayMs);
                        continue;
                    }

                    try {
                        var writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
                        var hello = new JsonObject { ["type"] = "hello", ["browser"] = browser };
                        writer.WriteLine(hello.ToJsonString());
                        lock (_pipeLock)
                            _pipeWriter = writer;

                        connected = true;
                        ToBrowser("{\"type\":\"bridge\",\"connected\":true}");

                        var reader = new StreamReader(pipe, new UTF8Encoding(false));
                        string line;
                        while ((line = reader.ReadLine()) != null) {
                            if (line.Length > 0)
                                ToBrowser(line);
                        }
                    }
                    catch (Exception) {
                    }
                    finally {
                        lock (_pipeLock)
                            _pipeWriter = null;
                    }
                }

                connected = false;
                ToBrowser("{\"type\":\"bridge\",\"connected\":false}");
                Thread.Sleep(RetryDelayMs);
            }
        }

        /// <summary>Forwards a browser message to the app (dropped while the app is not running).</summary>
        static void ToApp(string json) {
            //One message per line: normalize to compact JSON
            string line;
            try {
                line = JsonNode.Parse(json)?.ToJsonString();
            }
            catch (JsonException) {
                return;
            }
            if (line == null)
                return;

            lock (_pipeLock) {
                try {
                    _pipeWriter?.WriteLine(line);
                }
                catch (Exception) {
                }
            }
        }

        static void ToBrowser(string json) {
            var payload = Encoding.UTF8.GetBytes(json);
            var header = BitConverter.GetBytes(payload.Length);
            lock (_stdoutLock) {
                _stdout.Write(header, 0, 4);
                _stdout.Write(payload, 0, payload.Length);
                _stdout.Flush();
            }
        }

        /// <summary>Reads one native messaging frame, or null at end of input.</summary>
        static string ReadFrame(Stream input) {
            var header = new byte[4];
            if (!ReadExactly(input, header))
                return null;
            int length = BitConverter.ToInt32(header, 0);
            if (length < 0 || length > MaxMessageBytes)
                throw new InvalidDataException("Invalid message length " + length);

            var payload = new byte[length];
            if (!ReadExactly(input, payload))
                return null;
            return Encoding.UTF8.GetString(payload);
        }

        static bool ReadExactly(Stream input, byte[] buffer) {
            int read = 0;
            while (read < buffer.Length) {
                int n = input.Read(buffer, read, buffer.Length - read);
                if (n <= 0)
                    return false;
                read += n;
            }
            return true;
        }

        #region Browser detection

        /// <summary>
        /// Gets the executable of the browser that started the host. Chrome and Edge start
        /// hosts through cmd.exe, so shells are skipped.
        /// </summary>
        static string FindBrowserPath() {
            int pid = Environment.ProcessId;
            for (int depth = 0; depth < 4; depth++) {
                pid = GetParentProcessId(pid);
                if (pid <= 0)
                    return null;

                var path = TvModeMethods.GetProcessImagePath(pid);
                if (path == null)
                    return null;

                var name = Path.GetFileName(path);
                if (name.Equals("cmd.exe", StringComparison.OrdinalIgnoreCase) || name.Equals("conhost.exe", StringComparison.OrdinalIgnoreCase))
                    continue;
                return path;
            }
            return null;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ProcessBasicInformation {
            public IntPtr ExitStatus;
            public IntPtr PebBaseAddress;
            public IntPtr AffinityMask;
            public IntPtr BasePriority;
            public IntPtr UniqueProcessId;
            public IntPtr InheritedFromUniqueProcessId;
        }

        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        static int GetParentProcessId(int pid) {
            var handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (handle == IntPtr.Zero)
                return 0;
            try {
                var info = new ProcessBasicInformation();
                int status = NtQueryInformationProcess(handle, 0, ref info, Marshal.SizeOf<ProcessBasicInformation>(), out _);
                return status == 0 ? (int)info.InheritedFromUniqueProcessId : 0;
            }
            finally {
                CloseHandle(handle);
            }
        }

        [LibraryImport("kernel32.dll", SetLastError = true)]
        private static partial IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

        [LibraryImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static partial bool CloseHandle(IntPtr handle);

        [LibraryImport("ntdll.dll")]
        private static partial int NtQueryInformationProcess(IntPtr process, int infoClass, ref ProcessBasicInformation info, int size, out int returnLength);

        #endregion

    }

}
