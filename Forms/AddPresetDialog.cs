using WidePeek.Models;
using WidePeek.Services;

namespace WidePeek.Forms;

public sealed class AddPresetDialog : Form
{
    // Brighter, softer slate dark mode palette (matches MainForm)
    private static readonly Color BgColor = Color.FromArgb(38, 42, 54);
    private static readonly Color SurfaceColor = Color.FromArgb(52, 58, 74);
    private static readonly Color TextPrimary = Color.FromArgb(245, 247, 252);
    private static readonly Color TextMuted = Color.FromArgb(186, 194, 214);
    private static readonly Color AccentColor = Color.FromArgb(120, 188, 255);
    private static readonly Color DangerColor = Color.FromArgb(228, 96, 96);

    private readonly List<ModeEntry> _allEntries;
    private readonly List<CustomPresetItem> _pinnedPresets;
    private readonly (int Width, int Height) _nativeResolution;
    private readonly TextBox _searchBox;
    private readonly ListView _listView;
    private readonly Button _actionButton;
    private readonly Label _hintLabel;
    private readonly Font _dialogFont = new("Segoe UI", 10f);
    private readonly Font _hintFont = new("Segoe UI", 8.5f);
    private readonly Font _resetFont = new("Segoe UI", 9f);
    private readonly Font _actionFont = new("Segoe UI", 9.5f, FontStyle.Bold);

    public bool Changed { get; private set; }

    private sealed record ModeEntry(int Width, int Height, int RefreshRate, bool IsSupported)
    {
        public string ResolutionKey => $"{Width}x{Height}";
        public string DisplayLabel => IsSupported ? $"{Width}x{Height} ({RefreshRate}Hz)" : $"{Width}x{Height}";
    }

    public AddPresetDialog(
        string monitorName,
        IReadOnlyList<DisplayModeInfo> supportedModes,
        List<CustomPresetItem> pinnedPresets,
        (int Width, int Height) nativeResolution)
    {
        _pinnedPresets = pinnedPresets;
        _nativeResolution = nativeResolution;
        _allEntries = BuildModeEntries(supportedModes, pinnedPresets, nativeResolution);

        SuspendLayout();

        Text = "Manage Pinned Resolutions";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(440, 460);
        BackColor = BgColor;
        ForeColor = TextPrimary;
        Font = _dialogFont;

        var header = new Label
        {
            Text = $"Display: {monitorName}",
            Location = new Point(16, 14),
            Size = new Size(408, 22),
            ForeColor = TextMuted,
            AutoEllipsis = true
        };

        _searchBox = new TextBox
        {
            Location = new Point(16, 42),
            Size = new Size(408, 28),
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Search resolution (e.g. 1920, 1280, 1440)..."
        };
        _searchBox.TextChanged += (_, _) => PopulateList();

        _listView = new ListView
        {
            Location = new Point(16, 78),
            Size = new Size(408, 280),
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _listView.SelectedIndexChanged += (_, _) => UpdateActionButton();
        _listView.DoubleClick += (_, _) => PerformAction();

        _hintLabel = new Label
        {
            Text = "Select any resolution (or double-click) to pin or unpin it.",
            Location = new Point(16, 366),
            Size = new Size(408, 20),
            ForeColor = TextMuted,
            Font = _hintFont
        };

        var resetButton = new Button
        {
            Text = "Reset Defaults",
            Location = new Point(16, 396),
            Size = new Size(124, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            Font = _resetFont,
            Cursor = Cursors.Hand
        };
        resetButton.FlatAppearance.BorderColor = Color.FromArgb(92, 102, 126);
        resetButton.Click += (_, _) => ResetDefaults();

        _actionButton = new Button
        {
            Text = "Pin",
            Location = new Point(206, 396),
            Size = new Size(122, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentColor,
            ForeColor = Color.FromArgb(14, 18, 26),
            Font = _actionFont,
            Cursor = Cursors.Hand,
            Enabled = false
        };
        _actionButton.FlatAppearance.BorderSize = 0;
        _actionButton.Click += (_, _) => PerformAction();

        var closeButton = new Button
        {
            Text = "Close",
            Location = new Point(336, 396),
            Size = new Size(88, 34),
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            Cursor = Cursors.Hand,
            DialogResult = DialogResult.OK
        };
        closeButton.FlatAppearance.BorderColor = Color.FromArgb(92, 102, 126);

        Controls.AddRange([header, _searchBox, _listView, _hintLabel, resetButton, _actionButton, closeButton]);
        AcceptButton = _actionButton;
        CancelButton = closeButton;

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ResumeLayout(performLayout: false);
        PerformAutoScale();

        _listView.Columns.Add("Resolution", Dpi(175));
        _listView.Columns.Add("Max Hz", Dpi(95));
        _listView.Columns.Add("Status", Dpi(110));

        PopulateList();
    }

    private int Dpi(int px) => (int)Math.Round(px * (DeviceDpi / 96.0));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dialogFont.Dispose();
            _hintFont.Dispose();
            _resetFont.Dispose();
            _actionFont.Dispose();
        }

        base.Dispose(disposing);
    }

    private static List<ModeEntry> BuildModeEntries(
        IReadOnlyList<DisplayModeInfo> supportedModes,
        List<CustomPresetItem> pinnedPresets,
        (int Width, int Height) nativeResolution)
    {
        var byKey = new Dictionary<(int Width, int Height), ModeEntry>();

        foreach (var mode in supportedModes)
        {
            byKey[(mode.Width, mode.Height)] = new ModeEntry(mode.Width, mode.Height, mode.RefreshRate, IsSupported: true);
        }

        if (nativeResolution is { Width: > 0, Height: > 0 })
        {
            byKey.TryAdd((nativeResolution.Width, nativeResolution.Height),
                new ModeEntry(nativeResolution.Width, nativeResolution.Height, 0, IsSupported: false));
        }

        foreach (var def in DisplayService.DefaultPresets)
        {
            byKey.TryAdd((def.Width, def.Height), new ModeEntry(def.Width, def.Height, 0, IsSupported: false));
        }

        foreach (var pin in pinnedPresets)
        {
            byKey.TryAdd((pin.Width, pin.Height), new ModeEntry(pin.Width, pin.Height, 0, IsSupported: false));
        }

        return byKey.Values
            .OrderByDescending(m => m.Width)
            .ThenByDescending(m => m.Height)
            .ToList();
    }

    private void PopulateList()
    {
        string filter = _searchBox.Text.Trim();
        string? selectedKey = _listView.SelectedItems.Count > 0
            ? ((ModeEntry)_listView.SelectedItems[0].Tag!).ResolutionKey
            : null;

        _listView.BeginUpdate();
        _listView.Items.Clear();

        var orderedEntries = _allEntries
            .Select(entry => (
                Entry: entry,
                IsPinned: _pinnedPresets.Any(p => p.Width == entry.Width && p.Height == entry.Height)))
            .OrderByDescending(x => x.IsPinned)
            .ThenByDescending(x => x.Entry.Width)
            .ThenByDescending(x => x.Entry.Height);

        ListViewItem? selectedItem = null;

        foreach (var (entry, isPinned) in orderedEntries)
        {
            if (!string.IsNullOrEmpty(filter) &&
                !entry.ResolutionKey.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string hzLabel = entry.IsSupported ? $"{entry.RefreshRate}Hz" : "Not created";
            string status = isPinned ? "Pinned" : "";

            var item = new ListViewItem(entry.ResolutionKey)
            {
                Tag = entry
            };
            item.SubItems.Add(hzLabel);
            item.SubItems.Add(status);

            if (isPinned)
                item.ForeColor = AccentColor;
            else if (!entry.IsSupported)
                item.ForeColor = TextMuted;

            _listView.Items.Add(item);

            if (selectedKey is not null &&
                string.Equals(entry.ResolutionKey, selectedKey, StringComparison.OrdinalIgnoreCase))
            {
                item.Selected = true;
                selectedItem = item;
            }
        }

        _listView.EndUpdate();
        selectedItem?.EnsureVisible();
        UpdateActionButton();
    }

    private void UpdateActionButton()
    {
        if (_listView.SelectedItems.Count == 0)
        {
            _actionButton.Enabled = false;
            _actionButton.Text = "Pin";
            _actionButton.BackColor = Color.FromArgb(72, 78, 96);
            _actionButton.ForeColor = TextMuted;
            return;
        }

        var entry = (ModeEntry)_listView.SelectedItems[0].Tag!;
        bool isPinned = _pinnedPresets.Any(p => p.Width == entry.Width && p.Height == entry.Height);
        _actionButton.Enabled = true;

        if (isPinned)
        {
            _actionButton.Text = "Unpin";
            _actionButton.BackColor = DangerColor;
            _actionButton.ForeColor = Color.White;
            _hintLabel.Text = $"Click \"Unpin\" to hide {entry.ResolutionKey} from the main screen.";
        }
        else
        {
            _actionButton.Text = "Pin";
            _actionButton.BackColor = AccentColor;
            _actionButton.ForeColor = Color.FromArgb(14, 18, 26);
            _hintLabel.Text = $"Pin {entry.DisplayLabel} to the main screen.";
        }
    }

    private void PerformAction()
    {
        if (_listView.SelectedItems.Count == 0)
            return;

        var entry = (ModeEntry)_listView.SelectedItems[0].Tag!;
        var existing = _pinnedPresets.FirstOrDefault(p => p.Width == entry.Width && p.Height == entry.Height);
        if (existing is not null)
        {
            _pinnedPresets.Remove(existing);
        }
        else
        {
            _pinnedPresets.Add(new CustomPresetItem { Width = entry.Width, Height = entry.Height });
        }

        Changed = true;
        PopulateList();
    }

    private void ResetDefaults()
    {
        _pinnedPresets.Clear();
        _pinnedPresets.AddRange(ConfigService.CreateDefaultPinnedPresets(_nativeResolution));
        Changed = true;
        PopulateList();
        _hintLabel.Text = "Restored default resolution presets for this display.";
    }
}
