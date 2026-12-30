using System.Runtime.InteropServices;
using WidePeek.Models;

namespace WidePeek.Services;

public sealed class DisplayChangeResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public int ErrorCode { get; init; }
}

public static class DisplayService
{
    private const int ENUM_CURRENT_SETTINGS = -1;
    private const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;
    private const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;

    private const int DM_BITSPERPEL = 0x00040000;
    private const int DM_PELSWIDTH = 0x00080000;
    private const int DM_PELSHEIGHT = 0x00100000;
    private const int DM_DISPLAYFREQUENCY = 0x00400000;

    private const uint CDS_UPDATEREGISTRY = 0x00000001;
    private const uint CDS_GLOBAL = 0x00000008;

    private const int DISP_CHANGE_SUCCESSFUL = 0;
    private const int DISP_CHANGE_RESTART = 1;
    private const int DISP_CHANGE_FAILED = -1;
    private const int DISP_CHANGE_BADMODE = -2;
    private const int DISP_CHANGE_NOTUPDATED = -3;
    private const int DISP_CHANGE_BADFLAGS = -4;
    private const int DISP_CHANGE_BADPARAM = -5;
    private const int DISP_CHANGE_BADDUALVIEW = -6;

    public static readonly IReadOnlyList<ResolutionPreset> DefaultPresets =
    [
        new(1920, 1080, "Native"),
        new(1680, 1050, "Presets"),
        new(1568, 1080, "Presets"),
        new(1440, 1080, "Presets"),
        new(1280, 1024, "Presets"),
        new(1280, 960, "Presets")
    ];

    public static bool IsDefaultNativeResolution(int width, int height) =>
        DefaultPresets.Any(p =>
            string.Equals(p.Group, "Native", StringComparison.OrdinalIgnoreCase) &&
            p.Width == width &&
            p.Height == height);

    public static List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        var pnpDescriptions = MonitorDeviceService.GetConnectedMonitorDescriptions();
        var adapter = CreateDisplayDevice();

        for (uint i = 0; EnumDisplayDevices(null, i, ref adapter, 0); i++)
        {
            if ((adapter.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
            {
                bool isPrimary = (adapter.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                var (friendlyName, deviceId) = GetMonitorDetails(adapter.DeviceName, adapter.DeviceString, pnpDescriptions);
                var current = GetCurrentMode(adapter.DeviceName);

                monitors.Add(new MonitorInfo(adapter.DeviceName, friendlyName, isPrimary, current, deviceId));
            }

            adapter = CreateDisplayDevice();
        }

        // Primary monitor first
        return monitors.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.DeviceName).ToList();
    }

    public static DisplayModeInfo GetCurrentMode(string deviceName)
    {
        var devMode = CreateDevMode();
        if (EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref devMode))
        {
            return new DisplayModeInfo(
                (int)devMode.dmPelsWidth,
                (int)devMode.dmPelsHeight,
                (int)devMode.dmDisplayFrequency);
        }

        return new DisplayModeInfo(0, 0, 0);
    }

    /// <summary>
    /// Returns all unique resolutions supported by the monitor, each paired with its highest refresh rate (Max Hz).
    /// </summary>
    public static List<DisplayModeInfo> GetSupportedModesWithMaxHz(string deviceName)
    {
        var bestByRes = new Dictionary<(int Width, int Height), int>();
        var devMode = CreateDevMode();

        for (int modeIndex = 0; EnumDisplaySettings(deviceName, modeIndex, ref devMode); modeIndex++)
        {
            int w = (int)devMode.dmPelsWidth;
            int h = (int)devMode.dmPelsHeight;
            int hz = (int)devMode.dmDisplayFrequency;
            int bpp = (int)devMode.dmBitsPerPel;

            if (w <= 0 || h <= 0 || hz <= 0 || bpp < 32)
                continue;

            var key = (w, h);
            if (!bestByRes.TryGetValue(key, out int existingHz) || hz > existingHz)
            {
                bestByRes[key] = hz;
            }
        }

        return bestByRes
            .Select(kvp => new DisplayModeInfo(kvp.Key.Width, kvp.Key.Height, kvp.Value))
            .OrderByDescending(m => m.Width)
            .ThenByDescending(m => m.Height)
            .ToList();
    }

    /// <summary>
    /// Returns all supported refresh rates (descending) for a specific resolution on the monitor.
    /// </summary>
    public static List<int> GetSupportedRefreshRates(string deviceName, int width, int height)
    {
        var rates = new HashSet<int>();
        var devMode = CreateDevMode();

        for (int modeIndex = 0; EnumDisplaySettings(deviceName, modeIndex, ref devMode); modeIndex++)
        {
            if ((int)devMode.dmPelsWidth == width &&
                (int)devMode.dmPelsHeight == height &&
                (int)devMode.dmBitsPerPel >= 32 &&
                (int)devMode.dmDisplayFrequency > 0)
            {
                rates.Add((int)devMode.dmDisplayFrequency);
            }
        }

        return rates.OrderByDescending(r => r).ToList();
    }

    public static DisplayChangeResult ApplyMode(string deviceName, int width, int height, int refreshRate)
    {
        var devMode = CreateDevMode();
        if (!EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref devMode))
        {
            return new DisplayChangeResult
            {
                Success = false,
                ErrorCode = DISP_CHANGE_FAILED,
                Message = "Unable to read current display settings from Windows."
            };
        }

        devMode.dmPelsWidth = (uint)width;
        devMode.dmPelsHeight = (uint)height;
        devMode.dmDisplayFrequency = (uint)refreshRate;
        devMode.dmBitsPerPel = 32;
        devMode.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_BITSPERPEL;

        int code = ChangeDisplaySettingsEx(
            deviceName,
            ref devMode,
            IntPtr.Zero,
            CDS_UPDATEREGISTRY | CDS_GLOBAL,
            IntPtr.Zero);

        if (code == DISP_CHANGE_SUCCESSFUL)
        {
            return new DisplayChangeResult
            {
                Success = true,
                ErrorCode = code,
                Message = $"Switched to {width}x{height} @ {refreshRate}Hz."
            };
        }

        return new DisplayChangeResult
        {
            Success = false,
            ErrorCode = code,
            Message = TranslateErrorCode(code, width, height, refreshRate)
        };
    }

    private static string TranslateErrorCode(int code, int width, int height, int hz) => code switch
    {
        DISP_CHANGE_RESTART => $"A restart is required to apply {width}x{height} @ {hz}Hz.",
        DISP_CHANGE_BADMODE => $"The display/GPU does not support {width}x{height} @ {hz}Hz. Please check NVIDIA Control Panel / AMD Adrenalin.",
        DISP_CHANGE_NOTUPDATED => "Unable to write display settings to the Windows Registry.",
        DISP_CHANGE_BADFLAGS => "Invalid ChangeDisplaySettingsEx flags.",
        DISP_CHANGE_BADPARAM => "Invalid display mode parameter.",
        DISP_CHANGE_BADDUALVIEW => "Unable to change resolution due to DualView restrictions.",
        _ => $"Failed to switch to {width}x{height} @ {hz}Hz (error code: {code})."
    };

    private static (string FriendlyName, string? DeviceId) GetMonitorDetails(
        string deviceName,
        string fallbackAdapterName,
        Dictionary<string, string> pnpDescriptions)
    {
        var monitorDev = CreateDisplayDevice();
        // EDD_GET_DEVICE_INTERFACE_NAME (0x1) gives the exact PnP interface ID when available.
        if (EnumDisplayDevices(deviceName, 0, ref monitorDev, 1) &&
            !string.IsNullOrWhiteSpace(monitorDev.DeviceString))
        {
            string? deviceId = string.IsNullOrWhiteSpace(monitorDev.DeviceID) ? null : monitorDev.DeviceID.Trim();
            string? instanceId = MonitorDeviceService.ExtractInstanceId(deviceId);
            string name = (instanceId is not null && pnpDescriptions.TryGetValue(instanceId, out var pnpName))
                ? pnpName
                : monitorDev.DeviceString.Trim();
            return (name, deviceId);
        }

        monitorDev = CreateDisplayDevice();
        if (EnumDisplayDevices(deviceName, 0, ref monitorDev, 0) &&
            !string.IsNullOrWhiteSpace(monitorDev.DeviceString))
        {
            string? deviceId = string.IsNullOrWhiteSpace(monitorDev.DeviceID) ? null : monitorDev.DeviceID.Trim();
            string? instanceId = MonitorDeviceService.ExtractInstanceId(deviceId);
            string name = (instanceId is not null && pnpDescriptions.TryGetValue(instanceId, out var pnpName))
                ? pnpName
                : monitorDev.DeviceString.Trim();
            return (name, deviceId);
        }

        string fallback = string.IsNullOrWhiteSpace(fallbackAdapterName)
            ? deviceName
            : fallbackAdapterName.Trim();
        return (fallback, null);
    }

    private static DISPLAY_DEVICE CreateDisplayDevice() => new()
    {
        cb = Marshal.SizeOf<DISPLAY_DEVICE>()
    };

    private static DEVMODE CreateDevMode() => new()
    {
        dmSize = (ushort)Marshal.SizeOf<DEVMODE>()
    };

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevices(
        string? lpDevice,
        uint iDevNum,
        ref DISPLAY_DEVICE lpDisplayDevice,
        uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(
        string lpszDeviceName,
        int iModeNum,
        ref DEVMODE lpDevMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ChangeDisplaySettingsEx(
        string lpszDeviceName,
        ref DEVMODE lpDevMode,
        IntPtr hwnd,
        uint dwflags,
        IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DISPLAY_DEVICE
    {
        public int cb;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;

        public int StateFlags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;

        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public int dmFields;

        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;

        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;

        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags;
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }
}
