using WidePeek.Models;
using WidePeek.Services;

namespace WidePeek.Forms;

public sealed class MainForm : Form
{
    // Brighter, softer slate dark mode palette
    private static readonly Color BgColor = Color.FromArgb(38, 42, 54);
    private static readonly Color SurfaceColor = Color.FromArgb(48, 53, 68);
    private static readonly Color ButtonBg = Color.FromArgb(62, 68, 86);
    private static readonly Color ButtonHover = Color.FromArgb(78, 86, 108);
    private static readonly Color ActiveBg = Color.FromArgb(52, 134, 240);
    private static readonly Color DisabledBg = Color.FromArgb(44, 48, 60);
    private static readonly Color BorderColor = Color.FromArgb(92, 102, 126);
    private static readonly Color TextPrimary = Color.FromArgb(245, 247, 252);
    private static readonly Color TextMuted = Color.FromArgb(186, 194, 214);
    private static readonly Color AccentColor = Color.FromArgb(120, 188, 255);

    private readonly AppConfig _config;
    private readonly ComboBox _monitorCombo;
    private readonly Label _currentStatusLabel;
    private readonly FlowLayoutPanel _presetsPanel;
    private readonly CheckBox _confirmCheckBox;
    private readonly CheckBox _autoCloseCheckBox;
    private readonly Button _addPresetButton;
    private readonly ToolTip _toolTip;

    private List<MonitorInfo> _monitors = [];
    private MonitorInfo? _selectedMonitor;
    private Dictionary<string, DisplayModeInfo> _supportedByKey = new(StringComparer.OrdinalIgnoreCase);
    private List<DisplayModeInfo> _supportedModes = [];
    private bool _suppressMonitorEvent;

    public MainForm()
    {
        _config = ConfigService.Load();

        Text = "WidePeek";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 456);
        BackColor = BgColor;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 10f, FontStyle.Regular);

        _toolTip = new ToolTip
        {
            AutoPopDelay = 6000,
            InitialDelay = 250,
            ReshowDelay = 100
        };

        // Top bar
        var topPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 82,
            BackColor = SurfaceColor,
            Padding = new Padding(18, 12, 18, 10)
        };

        var monitorLabel = new Label
        {
            Text = "Display:",
            Location = new Point(18, 14),
            Size = new Size(72, 26),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _monitorCombo = new ComboBox
        {
            Location = new Point(94, 13),
            Size = new Size(448, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 10f),
            FlatStyle = FlatStyle.Flat
        };
        _monitorCombo.SelectedIndexChanged += OnMonitorChanged;

        _currentStatusLabel = new Label
        {
            Text = "Current: --",
            Location = new Point(18, 48),
            Size = new Size(524, 24),
            ForeColor = AccentColor,
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
        };

        topPanel.Controls.AddRange([monitorLabel, _monitorCombo, _currentStatusLabel]);

        // Bottom bar
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 72,
            BackColor = SurfaceColor
        };

        _confirmCheckBox = new CheckBox
        {
            Text = "Confirm before switching (Yes/No)",
            Checked = _config.ConfirmBeforeSwitch,
            Location = new Point(18, 11),
            Size = new Size(320, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.6f),
            Cursor = Cursors.Hand
        };
        _confirmCheckBox.CheckedChanged += (_, _) =>
        {
            _config.ConfirmBeforeSwitch = _confirmCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _autoCloseCheckBox = new CheckBox
        {
            Text = "Auto-close after switching",
            Checked = _config.AutoCloseAfterSwitch,
            Location = new Point(18, 38),
            Size = new Size(320, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.6f),
            Cursor = Cursors.Hand
        };
        _autoCloseCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoCloseAfterSwitch = _autoCloseCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _addPresetButton = new Button
        {
            Text = "+ Pin Custom",
            Location = new Point(394, 18),
            Size = new Size(148, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _addPresetButton.FlatAppearance.BorderColor = BorderColor;
        _addPresetButton.FlatAppearance.MouseOverBackColor = ButtonHover;
        _addPresetButton.Click += OnAddPresetClicked;

        bottomPanel.Controls.AddRange([_confirmCheckBox, _autoCloseCheckBox, _addPresetButton]);

        // Main preset area
        _presetsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(18, 14, 18, 12),
            BackColor = BgColor
        };

        Controls.Add(_presetsPanel);
        Controls.Add(bottomPanel);
        Controls.Add(topPanel);

        LoadMonitors();
    }

    private void LoadMonitors()
    {
        _suppressMonitorEvent = true;
        _monitors = DisplayService.GetMonitors();
        _monitorCombo.Items.Clear();

        int selectedIndex = 0;
        for (int i = 0; i < _monitors.Count; i++)
        {
            _monitorCombo.Items.Add(_monitors[i]);
            if (!string.IsNullOrEmpty(_config.LastMonitorDevice) &&
                string.Equals(_monitors[i].DeviceName, _config.LastMonitorDevice, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = i;
            }
        }

        if (_monitors.Count > 0)
        {
            _monitorCombo.SelectedIndex = selectedIndex;
            _selectedMonitor = _monitors[selectedIndex];
        }
        else
        {
            _selectedMonitor = null;
        }

        _suppressMonitorEvent = false;
        RefreshSelectedMonitor();
    }

    private void OnMonitorChanged(object? sender, EventArgs e)
    {
        if (_suppressMonitorEvent)
            return;

        _selectedMonitor = _monitorCombo.SelectedItem as MonitorInfo;
        if (_selectedMonitor is not null)
        {
            _config.LastMonitorDevice = _selectedMonitor.DeviceName;
            ConfigService.Save(_config);
        }

        RefreshSelectedMonitor();
    }

    private void RefreshSelectedMonitor()
    {
        if (_selectedMonitor is null)
        {
            _currentStatusLabel.Text = "Current: No active monitor found.";
            _presetsPanel.Controls.Clear();
            return;
        }

        var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
        _selectedMonitor = _selectedMonitor with { CurrentMode = current };
        _currentStatusLabel.Text = $"Current: {current.Width}x{current.Height} @ {current.RefreshRate}Hz";

        _supportedModes = DisplayService.GetSupportedModesWithMaxHz(_selectedMonitor.DeviceName);
        _supportedByKey = _supportedModes.ToDictionary(m => m.ResolutionKey, StringComparer.OrdinalIgnoreCase);

        RenderPresetGroups(current);
    }

    private void RenderPresetGroups(DisplayModeInfo currentMode)
    {
        _presetsPanel.SuspendLayout();
        _presetsPanel.Controls.Clear();

        // Built-in grouped presets
        foreach (var group in DisplayService.DefaultPresets.GroupBy(p => p.Group))
        {
            var section = CreateGroupSection(
                group.Key,
                group.Select(p => (p.Width, p.Height, IsCustom: false)),
                currentMode);
            _presetsPanel.Controls.Add(section);
        }

        // Custom pinned presets
        if (_config.CustomPresets.Count > 0)
        {
            var customSection = CreateGroupSection(
                "Pinned Custom (right-click to unpin)",
                _config.CustomPresets.Select(p => (p.Width, p.Height, IsCustom: true)),
                currentMode);
            _presetsPanel.Controls.Add(customSection);
        }

        _presetsPanel.ResumeLayout();
    }

    private Control CreateGroupSection(
        string title,
        IEnumerable<(int Width, int Height, bool IsCustom)> presets,
        DisplayModeInfo currentMode)
    {
        var container = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10)
        };

        var label = new Label
        {
            Text = title,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(2, 0, 0, 6)
        };
        container.Controls.Add(label);

        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
            MaximumSize = new Size(516, 0),
            Margin = new Padding(0)
        };

        foreach (var (width, height, isCustom) in presets)
        {
            string key = $"{width}x{height}";
            bool isSupported = _supportedByKey.TryGetValue(key, out var bestMode);
            bool isActive = currentMode.Width == width && currentMode.Height == height;

            var btn = new Button
            {
                Width = 162,
                Height = 46,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 10, 8),
                Font = new Font("Segoe UI", 9.8f, isActive ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter
            };

            if (isSupported && bestMode is not null)
            {
                btn.Enabled = true;
                btn.Cursor = Cursors.Hand;
                btn.Text = bestMode.DisplayLabel;
                btn.BackColor = isActive ? ActiveBg : ButtonBg;
                btn.ForeColor = TextPrimary;
                btn.FlatAppearance.BorderColor = isActive ? Color.FromArgb(148, 202, 255) : BorderColor;
                btn.FlatAppearance.BorderSize = isActive ? 2 : 1;
                btn.FlatAppearance.MouseOverBackColor = isActive ? ActiveBg : ButtonHover;
                btn.Click += (_, _) => ApplyResolution(bestMode);

                _toolTip.SetToolTip(
                    btn,
                    isActive
                        ? $"Active: {bestMode.DisplayLabel}"
                        : $"Click to switch to {bestMode.DisplayLabel}");
            }
            else
            {
                btn.Enabled = true;
                btn.Cursor = Cursors.No;
                btn.Text = $"{key}\n(Not supported)";
                btn.Font = new Font("Segoe UI", 8.8f, FontStyle.Regular);
                btn.BackColor = DisabledBg;
                btn.ForeColor = Color.FromArgb(190, 198, 218);
                btn.FlatAppearance.BorderColor = Color.FromArgb(74, 82, 102);
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.MouseOverBackColor = DisabledBg;
                btn.FlatAppearance.MouseDownBackColor = DisabledBg;
                _toolTip.SetToolTip(btn, "Not created in NVIDIA/AMD");
            }

            if (isCustom)
            {
                var menu = new ContextMenuStrip();
                var removeItem = new ToolStripMenuItem($"Unpin {key}");
                removeItem.Click += (_, _) =>
                {
                    _config.CustomPresets.RemoveAll(p => p.Width == width && p.Height == height);
                    ConfigService.Save(_config);
                    RefreshSelectedMonitor();
                };
                menu.Items.Add(removeItem);
                btn.ContextMenuStrip = menu;
            }

            row.Controls.Add(btn);
        }

        container.Controls.Add(row);
        return container;
    }

    private void ApplyResolution(DisplayModeInfo mode)
    {
        if (_selectedMonitor is null)
            return;

        if (_config.ConfirmBeforeSwitch)
        {
            var confirm = MessageBox.Show(
                $"Switch {_selectedMonitor.DisplayName} to {mode.Width}x{mode.Height} @ {mode.RefreshRate}Hz?",
                "WidePeek - Confirm Resolution Change",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;
        }

        var result = DisplayService.ApplyMode(
            _selectedMonitor.DeviceName,
            mode.Width,
            mode.Height,
            mode.RefreshRate);

        if (!result.Success)
        {
            MessageBox.Show(
                result.Message,
                "WidePeek - Failed to Change Resolution",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        if (_config.AutoCloseAfterSwitch)
        {
            Close();
            return;
        }

        RefreshSelectedMonitor();
    }

    private void OnAddPresetClicked(object? sender, EventArgs e)
    {
        if (_selectedMonitor is null)
            return;

        var builtInKeys = DisplayService.DefaultPresets.Select(p => p.Key);
        using var dialog = new AddPresetDialog(
            _selectedMonitor.DisplayName,
            _supportedModes,
            builtInKeys,
            _config.CustomPresets);

        dialog.ShowDialog(this);
        if (dialog.Changed)
        {
            ConfigService.Save(_config);
            RefreshSelectedMonitor();
        }
    }
}
