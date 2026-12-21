using System.Diagnostics;

namespace WidePeek.Services;

public sealed class PnpCommandResult
{
    public bool Success { get; init; }
    public int ExitCode { get; init; }
    public string Message { get; init; } = string.Empty;
}

public static class MonitorDeviceService
{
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
    /// Uses pnputil to list all connected Monitor PnP InstanceIds as a fallback
    /// if DeviceID parsing cannot find a direct match.
    /// </summary>
    public static string? ResolveInstanceId(string? monitorDeviceId)
    {
        string? parsed = ExtractInstanceId(monitorDeviceId);
        if (!string.IsNullOrWhiteSpace(parsed))
            return parsed;

        return FindFirstMonitorInstanceIdViaPnpUtil();
    }

    public static PnpCommandResult DisableDevice(string instanceId)
    {
        return RunPnpUtil($"/disable-device \"{instanceId}\"", "disable");
    }

    public static PnpCommandResult EnableDevice(string instanceId)
    {
        return RunPnpUtil($"/enable-device \"{instanceId}\"", "enable");
    }

    private static string? FindFirstMonitorInstanceIdViaPnpUtil()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "pnputil.exe",
                Arguments = "/enum-devices /connected /class Monitor",
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var process = Process.Start(psi);
            if (process is null)
                return null;

            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(5000);

            foreach (string rawLine in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (line.StartsWith("Instance ID:", StringComparison.OrdinalIgnoreCase))
                {
                    string value = line["Instance ID:".Length..].Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                        return value;
                }
            }
        }
        catch
        {
            // Ignore fallback enumeration errors.
        }

        return null;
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

            string stdout = process.StandardOutput.ReadToEnd().Trim();
            string stderr = process.StandardError.ReadToEnd().Trim();
            process.WaitForExit(10000);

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
}
