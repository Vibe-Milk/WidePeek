using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace WidePeek.Services;

public sealed class PnpCommandResult
{
    public bool Success { get; init; }
    public int ExitCode { get; init; }
    public string Message { get; init; } = string.Empty;
}

public static class MonitorDeviceService
{
    private static readonly Guid MonitorClassGuid = new(0x4d36e96e, 0xe325, 0x11ce, 0xbf, 0xc1, 0x08, 0x00, 0x2b, 0xe1, 0x03, 0x18);
    private static readonly IntPtr InvalidHandleValue = new(-1);

    private const uint DIGCF_PRESENT = 0x00000002;
    private const uint SPDRP_DEVICEDESC = 0x00000000;
    private const uint SPDRP_FRIENDLYNAME = 0x0000000C;

    private const uint CR_SUCCESS = 0x00000000;
    private const uint CM_LOCATE_DEVNODE_NORMAL = 0x00000000;
    private const uint DN_STARTED = 0x00000008;

    /// <summary>
    /// Converts a Win32 DISPLAY_DEVICE.DeviceID (e.g. \\?\DISPLAY#ACR0680#5&...#{guid})
    /// into a Windows PnP InstanceId accepted by pnputil (e.g. DISPLAY\ACR0680\5&...).
    /// </summary>
    public static string? ExtractInstanceId(string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            return null;

        string id = deviceId.Trim();

        // Already in standard PnP InstanceId format (e.g. DISPLAY\GSM5B55\5&...)
        if (!id.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase) && !id.Contains('#'))
            return id;

        if (id.StartsWith(@"\\?\", StringComparison.OrdinalIgnoreCase))
            id = id[4..];

        string[] parts = id.Split('#', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3)
            return null;

        return $@"{parts[0]}\{parts[1]}\{parts[2]}";
    }

    /// <summary>
    /// Returns a map of PnP InstanceId -> Device Description (e.g. "Generic Monitor (24G2W1G4)")
    /// directly via Win32 SetupAPI (language-independent and non-blocking).
    /// </summary>
    public static Dictionary<string, string> GetConnectedMonitorDescriptions()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Guid classGuid = MonitorClassGuid;

        IntPtr hDevInfo = SetupDiGetClassDevsW(ref classGuid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT);
        if (hDevInfo == IntPtr.Zero || hDevInfo == InvalidHandleValue)
            return result;

        try
        {
            char[] idBuffer = new char[512];
            var devInfo = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };

            for (uint index = 0; SetupDiEnumDeviceInfo(hDevInfo, index, ref devInfo); index++)
            {
                if (!SetupDiGetDeviceInstanceIdW(hDevInfo, ref devInfo, idBuffer, (uint)idBuffer.Length, out _))
                    continue;

                int nullIdx = Array.IndexOf(idBuffer, '\0');
                string instanceId = (nullIdx >= 0 ? new string(idBuffer, 0, nullIdx) : new string(idBuffer)).Trim();
                if (string.IsNullOrWhiteSpace(instanceId))
                    continue;

                string? desc = TryGetDeviceStringProperty(hDevInfo, ref devInfo, SPDRP_FRIENDLYNAME)
                               ?? TryGetDeviceStringProperty(hDevInfo, ref devInfo, SPDRP_DEVICEDESC);

                if (!string.IsNullOrWhiteSpace(desc))
                    result[instanceId] = desc;
            }
        }
        catch
        {
            // Ignore enumeration errors.
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(hDevInfo);
        }

        return result;
    }

    /// <summary>
    /// Resolves the PnP InstanceId for a monitor. Only falls back to enumerating connected
    /// monitors when there is a single active display, preventing wrong-monitor disable on multi-monitor setups.
    /// </summary>
    public static string? ResolveInstanceId(string? monitorDeviceId, int activeMonitorCount = 1)
    {
        string? parsed = ExtractInstanceId(monitorDeviceId);
        if (!string.IsNullOrWhiteSpace(parsed))
            return parsed;

        if (activeMonitorCount <= 1)
        {
            var connected = GetConnectedMonitorDescriptions();
            if (connected.Count == 1)
                return connected.Keys.First();
        }

        return null;
    }

    public static PnpCommandResult DisableDevice(string instanceId)
    {
        return RunPnpUtil($"/disable-device \"{instanceId}\"", "disable");
    }

    public static PnpCommandResult EnableDevice(string instanceId)
    {
        return RunPnpUtil($"/enable-device \"{instanceId}\"", "enable");
    }

    /// <summary>
    /// Checks whether the given PnP device is currently enabled/started in Windows
    /// using Win32 Configuration Manager (works across all Windows display languages).
    /// </summary>
    public static bool IsDeviceStarted(string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
            return false;

        try
        {
            uint cr = CM_Locate_DevNodeW(out uint devInst, instanceId.Trim(), CM_LOCATE_DEVNODE_NORMAL);
            if (cr != CR_SUCCESS)
                return false;

            cr = CM_Get_DevNode_Status(out uint status, out _, devInst, 0);
            if (cr != CR_SUCCESS)
                return false;

            return (status & DN_STARTED) != 0;
        }
        catch
        {
            return false;
        }
    }

    private static string? TryGetDeviceStringProperty(IntPtr hDevInfo, ref SP_DEVINFO_DATA devInfo, uint property)
    {
        byte[] buffer = new byte[512];
        if (!SetupDiGetDeviceRegistryPropertyW(
                hDevInfo,
                ref devInfo,
                property,
                out _,
                buffer,
                (uint)buffer.Length,
                out uint requiredSize) ||
            requiredSize < 2)
        {
            return null;
        }

        int byteCount = (int)Math.Min(requiredSize, (uint)buffer.Length);
        string value = Encoding.Unicode.GetString(buffer, 0, byteCount).TrimEnd('\0').Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static PnpCommandResult RunPnpUtil(string arguments, string actionVerb)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pnputil.exe",
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = Process.Start(psi);
            if (process is null)
            {
                return new PnpCommandResult
                {
                    Success = false,
                    ExitCode = -1,
                    Message = $"Could not start pnputil.exe to {actionVerb} the monitor device."
                };
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(10000))
            {
                try { process.Kill(); } catch { }
                return new PnpCommandResult
                {
                    Success = false,
                    ExitCode = -1,
                    Message = $"Timed out waiting for pnputil.exe to {actionVerb} the monitor device."
                };
            }

            process.WaitForExit();
            string stdout = stdoutTask.GetAwaiter().GetResult().Trim();
            string stderr = stderrTask.GetAwaiter().GetResult().Trim();

            if (process.ExitCode == 0)
            {
                return new PnpCommandResult
                {
                    Success = true,
                    ExitCode = 0,
                    Message = string.IsNullOrEmpty(stdout) ? $"Monitor {actionVerb}d." : stdout
                };
            }

            string detail = !string.IsNullOrEmpty(stderr) ? stderr : stdout;
            if (string.IsNullOrEmpty(detail))
                detail = $"Exit code {process.ExitCode}.";

            return new PnpCommandResult
            {
                Success = false,
                ExitCode = process.ExitCode,
                Message = $"Failed to {actionVerb} monitor device via pnputil.\n{detail}"
            };
        }
        catch (Exception ex)
        {
            return new PnpCommandResult
            {
                Success = false,
                ExitCode = -1,
                Message = $"Error while running pnputil to {actionVerb} monitor device:\n{ex.Message}"
            };
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVINFO_DATA
    {
        public uint cbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevsW(
        ref Guid classGuid,
        IntPtr enumerator,
        IntPtr hwndParent,
        uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(
        IntPtr deviceInfoSet,
        uint memberIndex,
        ref SP_DEVINFO_DATA deviceInfoData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceInstanceIdW(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        char[] deviceInstanceId,
        uint deviceInstanceIdSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool SetupDiGetDeviceRegistryPropertyW(
        IntPtr deviceInfoSet,
        ref SP_DEVINFO_DATA deviceInfoData,
        uint property,
        out uint propertyRegDataType,
        byte[] propertyBuffer,
        uint propertyBufferSize,
        out uint requiredSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern uint CM_Locate_DevNodeW(
        out uint pdnDevInst,
        string pDeviceID,
        uint ulFlags);

    [DllImport("cfgmgr32.dll")]
    private static extern uint CM_Get_DevNode_Status(
        out uint pulStatus,
        out uint pulProblemNumber,
        uint dnDevInst,
        uint ulFlags);
}
