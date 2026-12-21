namespace WidePeek.Models;

public sealed class AppConfig
{
    public bool AutoCloseAfterSwitch { get; set; } = true;

    public bool ConfirmBeforeSwitch { get; set; } = true;

    public string? LastMonitorDevice { get; set; }

    public List<CustomPresetItem> CustomPresets { get; set; } = [];
}

public sealed class CustomPresetItem
{
    public int Width { get; set; }
    public int Height { get; set; }

    public string Key => $"{Width}x{Height}";
}
