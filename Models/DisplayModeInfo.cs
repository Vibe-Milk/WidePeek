namespace WidePeek.Models;

public sealed record DisplayModeInfo(int Width, int Height, int RefreshRate)
{
    public string ResolutionKey => $"{Width}x{Height}";

    public string DisplayLabel => $"{Width}x{Height} ({RefreshRate}Hz)";

    public override string ToString() => $"{Width}x{Height} @ {RefreshRate}Hz";
}

public sealed record MonitorInfo(
    string DeviceName,
    string FriendlyName,
    bool IsPrimary,
    DisplayModeInfo CurrentMode,
    string? DeviceId = null)
{
    public string DisplayName => IsPrimary
        ? $"{FriendlyName} (Primary)"
        : FriendlyName;

    public override string ToString() => DisplayName;
}

public sealed record ResolutionPreset(int Width, int Height, string Group)
{
    public string Key => $"{Width}x{Height}";

    public override string ToString() => Key;
}
