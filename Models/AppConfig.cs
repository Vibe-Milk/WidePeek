using System.Text.Json.Serialization;

namespace WidePeek.Models;

public sealed class AppConfig
{
    public bool AutoCloseAfterSwitch { get; set; } = true;

    public bool ConfirmBeforeSwitch { get; set; } = true;

    public bool EnableTrueStretched { get; set; } = false;

    public bool MinimizeToTrayOnClose { get; set; } = false;

    public bool AutoRevertOnValorantExit { get; set; } = false;

    public bool AutoDisableMonitorOnValorantLaunch { get; set; } = false;

    public bool AutoApplyOnValorantLaunch { get; set; } = false;

    public bool ShowNotifications { get; set; } = true;

    public string? LastMonitorDevice { get; set; }

    public string? LastStretchedResolution { get; set; }

    public int? PreferredRefreshRate { get; set; }

    public List<CustomPresetItem>? PinnedPresets { get; set; }

    public List<CustomPresetItem> CustomPresets { get; set; } = [];

    [JsonIgnore]
    public bool NeedsNativePresetSeed { get; set; }
}

public sealed class CustomPresetItem
{
    public int Width { get; set; }
    public int Height { get; set; }

    public string Key => $"{Width}x{Height}";
}
