namespace WidePeek.Models;

public sealed class StretchState
{
    public bool IsStretched { get; set; }

    public string DeviceName { get; set; } = string.Empty;

    public string PnPInstanceId { get; set; } = string.Empty;

    public int OriginalWidth { get; set; }

    public int OriginalHeight { get; set; }

    public int OriginalRefreshRate { get; set; }
}
