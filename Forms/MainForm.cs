using WidePeek.Models;
using WidePeek.Services;

namespace WidePeek.Forms;

public sealed class MainForm : Form
{
    private static readonly Color BgColor = Color.FromArgb(20, 20, 26);
    private static readonly Color SurfaceColor = Color.FromArgb(30, 31, 40);
    private static readonly Color ButtonBg = Color.FromArgb(38, 40, 52);
    private static readonly Color ButtonHover = Color.FromArgb(52, 56, 72);
    private static readonly Color ActiveBg = Color.FromArgb(35, 115, 225);
    private static readonly Color DisabledBg = Color.FromArgb(27, 28, 35);
    private static readonly Color BorderColor = Color.FromArgb(58, 62, 78);
    private static readonly Color TextPrimary = Color.FromArgb(240, 242, 248);
    private static readonly Color TextMuted = Color.FromArgb(146, 152, 170);
    private static readonly Color AccentColor = Color.FromArgb(88, 166, 255);

    private readonly AppConfig _config;
    private readonly ComboBox _monitorCombo;
    private readonly Label _currentStatusLabel;
    private readonly FlowLayoutPanel _presetsPanel;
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
        ClientSize = new Size(540, 420);
        BackColor = BgColor;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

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
            Height = 76,
            BackColor = SurfaceColor,
            Padding = new Padding(16, 12, 16, 10)
        };

        var monitorLabel = new Label
        {
            Text = "Màn hình:",
            Location = new Point(16, 14),
            Size = new Size(68, 24),
            ForeColor = TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _monitorCombo = new ComboBox
        {
            Location = new Point(88, 13),
            Size = new Size(436, 26),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat
        };
        _monitorCombo.SelectedIndexChanged += OnMonitorChanged;

        _currentStatusLabel = new Label
        {
            Text = "Hiện tại: --",
            Location = new Point(16, 45),
            Size = new Size(508, 22),
            ForeColor = AccentColor,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
        };

        topPanel.Controls.AddRange([monitorLabel, _monitorCombo, _currentStatusLabel]);

        // Bottom bar
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 56,
            BackColor = SurfaceColor
        };

        _autoCloseCheckBox = new CheckBox
        {
            Text = "Tự động đóng app sau khi đổi",
            Checked = _config.AutoCloseAfterSwitch,
            Location = new Point(16, 16),
            Size = new Size(250, 24),
            ForeColor = TextPrimary,
            Cursor = Cursors.Hand
        };
        _autoCloseCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoCloseAfterSwitch = _autoCloseCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _addPresetButton = new Button
        {
            Text = "+ Tự ghim thêm",
            Location = new Point(386, 12),
            Size = new Size(138, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _addPresetButton.FlatAppearance.BorderColor = BorderColor;
        _addPresetButton.FlatAppearance.MouseOverBackColor = ButtonHover;
        _addPresetButton.Click += OnAddPresetClicked;

        bottomPanel.Controls.AddRange([_autoCloseCheckBox, _addPresetButton]);

        // Main preset area
        _presetsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(16, 12, 16, 12),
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
            _currentStatusLabel.Text = "Hiện tại: Không tìm thấy màn hình khả dụng.";
            _presetsPanel.Controls.Clear();
            return;
        }

        var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
        _selectedMonitor = _selectedMonitor with { CurrentMode = current };
        _currentStatusLabel.Text = $"Hiện tại: {current.Width}x{current.Height} @ {current.RefreshRate}Hz";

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
                "Đã ghim thêm (chuột phải để bỏ ghim)",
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
            Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
            AutoSize = true,
            Margin = new Padding(2, 0, 0, 5)
        };
        container.Controls.Add(label);

        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
            MaximumSize = new Size(492, 0),
            Margin = new Padding(0)
        };

        foreach (var (width, height, isCustom) in presets)
        {
            string key = $"{width}x{height}";
            bool isSupported = _supportedByKey.TryGetValue(key, out var bestMode);
            bool isActive = currentMode.Width == width && currentMode.Height == height;

            var btn = new Button
            {
                Width = 156,
                Height = 44,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 8, 6),
                Font = new Font("Segoe UI", 9.2f, isActive ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter
            };

            if (isSupported && bestMode is not null)
            {
                btn.Enabled = true;
                btn.Cursor = Cursors.Hand;
                btn.Text = bestMode.DisplayLabel;
                btn.BackColor = isActive ? ActiveBg : ButtonBg;
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderColor = isActive ? AccentColor : BorderColor;
                btn.FlatAppearance.BorderSize = isActive ? 2 : 1;
                btn.FlatAppearance.MouseOverBackColor = isActive ? ActiveBg : ButtonHover;
                btn.Click += (_, _) => ApplyResolution(bestMode);

                _toolTip.SetToolTip(
                    btn,
                    isActive
                        ? $"Đang dùng: {bestMode.DisplayLabel}"
                        : $"Nhấn để đổi sang {bestMode.DisplayLabel}");
            }
            else
            {
                btn.Enabled = false;
                btn.Text = $"{key}\n(Chưa hỗ trợ)";
                btn.Font = new Font("Segoe UI", 8.0f);
                btn.BackColor = DisabledBg;
                btn.ForeColor = Color.FromArgb(110, 114, 128);
                btn.FlatAppearance.BorderColor = Color.FromArgb(44, 46, 56);
                btn.FlatAppearance.BorderSize = 1;
                _toolTip.SetToolTip(btn, "Chưa tạo trong NVIDIA/AMD");
            }

            if (isCustom)
            {
                var menu = new ContextMenuStrip();
                var removeItem = new ToolStripMenuItem($"Bỏ ghim {key}");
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

        var result = DisplayService.ApplyMode(
            _selectedMonitor.DeviceName,
            mode.Width,
            mode.Height,
            mode.RefreshRate);

        if (!result.Success)
        {
            MessageBox.Show(
                result.Message,
                "WidePeek - Không thể đổi độ phân giải",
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
