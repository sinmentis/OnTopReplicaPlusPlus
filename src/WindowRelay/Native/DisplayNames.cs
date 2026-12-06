using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OnTopReplica.Native {

    /// <summary>How a monitor is connected, as reported by the display driver.</summary>
    enum DisplayConnection {
        Unknown,
        Internal,
        Hdmi,
        DisplayPort,
        Other
    }

    /// <summary>A monitor's own name (from its EDID, e.g. "LG TV SSCR2") and connection.</summary>
    sealed class DisplayInfo {
        public string FriendlyName;
        public DisplayConnection Connection;
    }

    /// <summary>
    /// Reads the names Windows Settings shows for each monitor, keyed by GDI device name
    /// (Screen.DeviceName, e.g. "\\.\DISPLAY1").
    /// </summary>
    static class DisplayNames {

        const int ERROR_SUCCESS = 0;
        const int ERROR_INSUFFICIENT_BUFFER = 122;
        const uint QDC_ONLY_ACTIVE_PATHS = 0x2;
        const uint GET_SOURCE_NAME = 1;
        const uint GET_TARGET_NAME = 2;

        const uint TECH_HDMI = 5;
        const uint TECH_DISPLAYPORT_EXTERNAL = 10;
        const uint TECH_DISPLAYPORT_EMBEDDED = 11;
        const uint TECH_UDI_EMBEDDED = 13;
        const uint TECH_INTERNAL = 0x80000000;

        [StructLayout(LayoutKind.Sequential)]
        struct Luid {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PathInfo {
            public Luid SourceAdapterId;
            public uint SourceId;
            public uint SourceModeInfoIdx;
            public uint SourceStatusFlags;
            public Luid TargetAdapterId;
            public uint TargetId;
            public uint TargetModeInfoIdx;
            public uint OutputTechnology;
            public uint Rotation;
            public uint Scaling;
            public uint RefreshNumerator;
            public uint RefreshDenominator;
            public uint ScanLineOrdering;
            public int TargetAvailable;
            public uint TargetStatusFlags;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential, Size = 64)]
        struct ModeInfo {
            public uint InfoType;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Header {
            public uint Type;
            public uint Size;
            public Luid AdapterId;
            public uint Id;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SourceName {
            public Header Header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string GdiDeviceName;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct TargetName {
            public Header Header;
            public uint Flags;
            public uint OutputTechnology;
            public ushort EdidManufactureId;
            public ushort EdidProductCodeId;
            public uint ConnectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string MonitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string MonitorDevicePath;
        }

        [DllImport("user32.dll")]
        static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] PathInfo[] pathArray,
            ref uint numModeInfoArrayElements, [Out] ModeInfo[] modeInfoArray, IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref SourceName request);

        [DllImport("user32.dll")]
        static extern int DisplayConfigGetDeviceInfo(ref TargetName request);

        /// <summary>Returns what is known about each active monitor; never throws.</summary>
        public static Dictionary<string, DisplayInfo> Query() {
            var result = new Dictionary<string, DisplayInfo>(StringComparer.OrdinalIgnoreCase);
            try {
                PathInfo[] paths = null;
                uint pathCount = 0;
                for (int attempt = 0; attempt < 3; attempt++) {
                    if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out pathCount, out uint modeCount) != ERROR_SUCCESS)
                        return result;
                    paths = new PathInfo[pathCount];
                    var modes = new ModeInfo[modeCount];
                    int status = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero);
                    if (status == ERROR_SUCCESS)
                        break;
                    //The topology changed between the two calls: try again
                    if (status != ERROR_INSUFFICIENT_BUFFER)
                        return result;
                    paths = null;
                }
                if (paths == null)
                    return result;

                for (int i = 0; i < pathCount; i++) {
                    var path = paths[i];
                    var source = new SourceName {
                        Header = new Header {
                            Type = GET_SOURCE_NAME,
                            Size = (uint)Marshal.SizeOf<SourceName>(),
                            AdapterId = path.SourceAdapterId,
                            Id = path.SourceId
                        }
                    };
                    if (DisplayConfigGetDeviceInfo(ref source) != ERROR_SUCCESS || string.IsNullOrEmpty(source.GdiDeviceName))
                        continue;
                    //Cloned (duplicated) outputs share a source: keep the first monitor
                    if (result.ContainsKey(source.GdiDeviceName))
                        continue;

                    var target = new TargetName {
                        Header = new Header {
                            Type = GET_TARGET_NAME,
                            Size = (uint)Marshal.SizeOf<TargetName>(),
                            AdapterId = path.TargetAdapterId,
                            Id = path.TargetId
                        }
                    };
                    var info = new DisplayInfo { Connection = ConnectionOf(path.OutputTechnology) };
                    if (DisplayConfigGetDeviceInfo(ref target) == ERROR_SUCCESS) {
                        var name = target.MonitorFriendlyDeviceName?.Trim();
                        info.FriendlyName = string.IsNullOrEmpty(name) ? null : name;
                        info.Connection = ConnectionOf(target.OutputTechnology);
                    }
                    result[source.GdiDeviceName] = info;
                }
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is MarshalDirectiveException) {
                Log.WriteException("Unable to read monitor names", ex);
            }
            return result;
        }

        static DisplayConnection ConnectionOf(uint technology) {
            switch (technology) {
                case TECH_INTERNAL:
                case TECH_DISPLAYPORT_EMBEDDED:
                case TECH_UDI_EMBEDDED:
                    return DisplayConnection.Internal;
                case TECH_HDMI:
                    return DisplayConnection.Hdmi;
                case TECH_DISPLAYPORT_EXTERNAL:
                    return DisplayConnection.DisplayPort;
                case 0xFFFFFFFF:
                    return DisplayConnection.Unknown;
                default:
                    return DisplayConnection.Other;
            }
        }

    }

}
