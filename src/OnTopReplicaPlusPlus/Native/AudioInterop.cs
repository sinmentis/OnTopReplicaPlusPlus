using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OnTopReplica.Native {

    /// <summary>
    /// Active audio render endpoint (speakers, HDMI output, ...).
    /// </summary>
    sealed class AudioEndpoint {
        public AudioEndpoint(string id, string name) {
            Id = id;
            Name = name;
        }

        /// <summary>MMDevice endpoint ID, e.g. "{0.0.0.00000000}.{guid}".</summary>
        public string Id { get; private set; }

        public string Name { get; private set; }

        public override string ToString() {
            return Name;
        }
    }

    /// <summary>
    /// Minimal Core Audio interop: render endpoint enumeration and per-process
    /// default endpoint routing through the undocumented AudioPolicyConfig factory
    /// (the same mechanism used by Windows' "App volume and device preferences").
    /// </summary>
    static partial class AudioInterop {

        #region Endpoint enumeration (MMDevice API)

        const int eRender = 0;
        const int DEVICE_STATE_ACTIVE = 0x1;
        const int STGM_READ = 0;

        static PropertyKey PKEY_Device_FriendlyName = new PropertyKey {
            FormatId = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
            PropertyId = 14
        };

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey {
            public Guid FormatId;
            public int PropertyId;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropVariant {
            public ushort vt;
            public ushort r1, r2, r3;
            public IntPtr p1;
            public IntPtr p2;
        }

        const ushort VT_LPWSTR = 31;

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        class MMDeviceEnumeratorCoClass { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IMMNotificationClient client);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IMMNotificationClient client);
        }

        [ComImport, Guid("7991EEC9-7E89-4D85-8390-6C703CEC60C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMNotificationClient {
            [PreserveSig] int OnDeviceStateChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, int newState);
            [PreserveSig] int OnDeviceAdded([MarshalAs(UnmanagedType.LPWStr)] string deviceId);
            [PreserveSig] int OnDeviceRemoved([MarshalAs(UnmanagedType.LPWStr)] string deviceId);
            [PreserveSig] int OnDefaultDeviceChanged(int flow, int role, [MarshalAs(UnmanagedType.LPWStr)] string defaultDeviceId);
            [PreserveSig] int OnPropertyValueChanged([MarshalAs(UnmanagedType.LPWStr)] string deviceId, PropertyKey key);
        }

        sealed class EndpointWatcher : IMMNotificationClient, IDisposable {
            readonly Action _changed;
            IMMDeviceEnumerator _enumerator;

            public EndpointWatcher(Action changed) {
                _changed = changed;
                _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCoClass();
                Marshal.ThrowExceptionForHR(_enumerator.RegisterEndpointNotificationCallback(this));
            }

            public int OnDeviceStateChanged(string deviceId, int newState) { _changed(); return 0; }
            public int OnDeviceAdded(string deviceId) { _changed(); return 0; }
            public int OnDeviceRemoved(string deviceId) { _changed(); return 0; }
            public int OnDefaultDeviceChanged(int flow, int role, string defaultDeviceId) { return 0; }

            public int OnPropertyValueChanged(string deviceId, PropertyKey key) {
                //Renaming a device in the Sound settings
                if (key.FormatId == PKEY_Device_FriendlyName.FormatId && key.PropertyId == PKEY_Device_FriendlyName.PropertyId)
                    _changed();
                return 0;
            }

            public void Dispose() {
                if (_enumerator == null)
                    return;
                _enumerator.UnregisterEndpointNotificationCallback(this);
                Marshal.ReleaseComObject(_enumerator);
                _enumerator = null;
            }
        }

        /// <summary>
        /// Calls <paramref name="changed"/> when render endpoints are added, removed, enabled, disabled or renamed.
        /// The callback runs on a system worker thread. Dispose the result to stop watching.
        /// </summary>
        public static IDisposable WatchEndpoints(Action changed) {
            return new EndpointWatcher(changed ?? throw new ArgumentNullException(nameof(changed)));
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int Item(int index, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore properties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }

        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            [PreserveSig] int GetCount(out int count);
            [PreserveSig] int GetAt(int index, out PropertyKey key);
            [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
        }

        [LibraryImport("ole32.dll")]
        private static partial int PropVariantClear(ref PropVariant pvar);

        /// <summary>
        /// Lists the active audio render endpoints.
        /// </summary>
        public static IList<AudioEndpoint> GetRenderEndpoints() {
            var ret = new List<AudioEndpoint>();
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCoClass();
            try {
                Marshal.ThrowExceptionForHR(enumerator.EnumAudioEndpoints(eRender, DEVICE_STATE_ACTIVE, out var collection));
                Marshal.ThrowExceptionForHR(collection.GetCount(out int count));
                for (int i = 0; i < count; i++) {
                    if (collection.Item(i, out var device) != 0)
                        continue;

                    try {
                        if (device.GetId(out var id) != 0 || string.IsNullOrEmpty(id))
                            continue;
                        ret.Add(new AudioEndpoint(id, GetFriendlyName(device) ?? id));
                    }
                    finally {
                        Marshal.ReleaseComObject(device);
                    }
                }
                Marshal.ReleaseComObject(collection);
            }
            finally {
                Marshal.ReleaseComObject(enumerator);
            }
            return ret;
        }

        static string GetFriendlyName(IMMDevice device) {
            if (device.OpenPropertyStore(STGM_READ, out var store) != 0)
                return null;

            try {
                var key = PKEY_Device_FriendlyName;
                if (store.GetValue(ref key, out var value) != 0)
                    return null;

                try {
                    return (value.vt == VT_LPWSTR) ? Marshal.PtrToStringUni(value.p1) : null;
                }
                finally {
                    PropVariantClear(ref value);
                }
            }
            finally {
                Marshal.ReleaseComObject(store);
            }
        }

        #endregion

        #region Per-process default endpoint (AudioPolicyConfig)

        const string AudioPolicyConfigClass = "Windows.Media.Internal.AudioPolicyConfig";

        //The factory interface IID changed with Windows 10 21H2 / Windows 11; the vtable layout did not.
        static readonly Guid IID_AudioPolicyConfigFactory_21H2 = new Guid("ab3d4648-e242-459f-b02f-541c70306324");
        static readonly Guid IID_AudioPolicyConfigFactory_Legacy = new Guid("2a59116d-6c4f-45e0-a74f-707e3fef9258");

        //IUnknown (3) + IInspectable (3) + 19 methods not used here.
        const int VtblSetPersistedDefaultAudioEndpoint = 25;
        const int VtblGetPersistedDefaultAudioEndpoint = 26;

        const int eConsole = 0;
        const int eMultimedia = 1;

        const string DeviceInterfacePrefix = @"\\?\SWD#MMDEVAPI#";
        const string DeviceInterfaceSuffix = "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int SetPersistedDefaultAudioEndpointFn(IntPtr self, uint processId, int flow, int role, IntPtr deviceId);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate int GetPersistedDefaultAudioEndpointFn(IntPtr self, uint processId, int flow, int role, out IntPtr deviceId);

        [LibraryImport("combase.dll")]
        private static partial int RoGetActivationFactory(IntPtr activatableClassId, ref Guid iid, out IntPtr factory);

        [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
        private static partial int WindowsCreateString(string sourceString, int length, out IntPtr hstring);

        [LibraryImport("combase.dll")]
        private static partial int WindowsDeleteString(IntPtr hstring);

        [LibraryImport("combase.dll")]
        private static partial IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);

        static IntPtr _factory = IntPtr.Zero;
        static readonly object _factoryLock = new object();

        /// <summary>
        /// Gets the AudioPolicyConfig factory, throwing if it is not available on this Windows build.
        /// </summary>
        static IntPtr GetFactory() {
            lock (_factoryLock) {
                if (_factory != IntPtr.Zero)
                    return _factory;

                var preferNew = Environment.OSVersion.Version.Build >= 22000;
                var iids = preferNew
                    ? new[] { IID_AudioPolicyConfigFactory_21H2, IID_AudioPolicyConfigFactory_Legacy }
                    : new[] { IID_AudioPolicyConfigFactory_Legacy, IID_AudioPolicyConfigFactory_21H2 };

                var className = CreateHString(AudioPolicyConfigClass);
                try {
                    int lastHr = 0;
                    foreach (var iid in iids) {
                        var localIid = iid;
                        lastHr = RoGetActivationFactory(className, ref localIid, out var factory);
                        if (lastHr == 0 && factory != IntPtr.Zero) {
                            _factory = factory;
                            return _factory;
                        }
                    }
                    throw new NotSupportedException(string.Format(
                        "Per-app audio routing is not available on this version of Windows (HRESULT 0x{0:X8}).", lastHr));
                }
                finally {
                    WindowsDeleteString(className);
                }
            }
        }

        /// <summary>
        /// Checks whether per-app audio routing is available. Does not change any routing.
        /// </summary>
        public static bool IsPerAppRoutingAvailable(out string error) {
            try {
                GetFactory();
                error = null;
                return true;
            }
            catch (Exception ex) {
                error = ex.Message;
                return false;
            }
        }

        static T GetMethod<T>(IntPtr comObject, int slot) where T : Delegate {
            var vtbl = Marshal.ReadIntPtr(comObject);
            var fn = Marshal.ReadIntPtr(vtbl, slot * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer<T>(fn);
        }

        static IntPtr CreateHString(string value) {
            if (string.IsNullOrEmpty(value))
                return IntPtr.Zero;
            Marshal.ThrowExceptionForHR(WindowsCreateString(value, value.Length, out var h));
            return h;
        }

        /// <summary>
        /// Converts an MMDevice endpoint ID to the device interface path expected by AudioPolicyConfig.
        /// </summary>
        static string ToDeviceInterfacePath(string endpointId) {
            if (string.IsNullOrEmpty(endpointId) || endpointId.StartsWith(DeviceInterfacePrefix, StringComparison.OrdinalIgnoreCase))
                return endpointId;
            return DeviceInterfacePrefix + endpointId + DeviceInterfaceSuffix;
        }

        /// <summary>
        /// Sets (or, when <paramref name="endpointIdOrPath"/> is null, clears) the persisted
        /// default render endpoint of a process, for both the console and multimedia roles.
        /// Windows persists this per application executable.
        /// </summary>
        public static void SetProcessRenderEndpoint(int processId, string endpointIdOrPath) {
            var factory = GetFactory();
            var set = GetMethod<SetPersistedDefaultAudioEndpointFn>(factory, VtblSetPersistedDefaultAudioEndpoint);

            var hDevice = CreateHString(ToDeviceInterfacePath(endpointIdOrPath));
            try {
                foreach (var role in new[] { eConsole, eMultimedia }) {
                    Marshal.ThrowExceptionForHR(set(factory, (uint)processId, eRender, role, hDevice));
                }
            }
            finally {
                if (hDevice != IntPtr.Zero)
                    WindowsDeleteString(hDevice);
            }
        }

        /// <summary>
        /// Gets the persisted default render endpoint (device interface path) of a process,
        /// or null if the process follows the system default.
        /// </summary>
        public static string GetProcessRenderEndpoint(int processId) {
            var factory = GetFactory();
            var get = GetMethod<GetPersistedDefaultAudioEndpointFn>(factory, VtblGetPersistedDefaultAudioEndpoint);

            Marshal.ThrowExceptionForHR(get(factory, (uint)processId, eRender, eMultimedia, out var hDevice));
            if (hDevice == IntPtr.Zero)
                return null;

            try {
                var buffer = WindowsGetStringRawBuffer(hDevice, out uint length);
                var value = Marshal.PtrToStringUni(buffer, (int)length);
                return string.IsNullOrEmpty(value) ? null : value;
            }
            finally {
                WindowsDeleteString(hDevice);
            }
        }

        #endregion

    }

}
