using System.Diagnostics;
using Microsoft.Win32;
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
    private static readonly Color RevertBg = Color.FromArgb(218, 92, 78);
    private static readonly Color RevertHover = Color.FromArgb(236, 110, 96);
    private static readonly Color StretchedStatusColor = Color.FromArgb(255, 198, 112);

    private readonly AppConfig _config;
    private StretchState _stretchState;
    private readonly ComboBox _monitorCombo;
    private readonly ComboBox _hzCombo;
    private readonly Label _currentStatusLabel;
    private readonly FlowLayoutPanel _presetsPanel;
    private readonly CheckBox _trueStretchedCheckBox;
    private readonly CheckBox _confirmCheckBox;
    private readonly CheckBox _autoCloseCheckBox;
    private readonly CheckBox _minimizeToTrayCheckBox;
    private readonly CheckBox _autoRevertValorantCheckBox;
    private readonly CheckBox _autoApplyValorantCheckBox;
    private readonly CheckBox _notificationsCheckBox;
    private readonly Button _maxHzButton;
    private readonly Button _revertButton;
    private readonly Button _addPresetButton;
    private readonly ToolTip _toolTip;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly System.Windows.Forms.Timer _valorantTimer;

    private List<MonitorInfo> _monitors = [];
    private MonitorInfo? _selectedMonitor;
    private Dictionary<string, DisplayModeInfo> _supportedByKey = new(StringComparer.OrdinalIgnoreCase);
    private List<DisplayModeInfo> _supportedModes = [];
    private bool _suppressMonitorEvent;
    private bool _suppressHzEvent;
    private bool _suppressTrueStretchedEvent;
    private bool _allowExit;
    private bool _shownTrayHint;
    private bool _wasValorantRunning;

    public MainForm()
    {
        _config = ConfigService.Load();
        _stretchState = StateService.Load();

        Text = "WidePeek";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 592);
        BackColor = BgColor;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 10f, FontStyle.Regular);

        _toolTip = new ToolTip
        {
            AutoPopDelay = 6000,
            InitialDelay = 250,
            ReshowDelay = 100
        };

        _trayMenu = new ContextMenuStrip();
        _trayMenu.Opening += (_, _) => RebuildTrayMenu();

        _notifyIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "WidePeek",
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                RestoreFromTray();
        };
        _notifyIcon.DoubleClick += (_, _) => RestoreFromTray();

        _valorantTimer = new System.Windows.Forms.Timer
        {
            Interval = 3000
        };
        _valorantTimer.Tick += OnValorantTimerTick;
        SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
        UpdateValorantWatcher();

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
            Size = new Size(62, 26),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _monitorCombo = new ComboBox
        {
            Location = new Point(82, 13),
            Size = new Size(322, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 10f),
            FlatStyle = FlatStyle.Flat
        };
        _monitorCombo.SelectedIndexChanged += OnMonitorChanged;

        var hzLabel = new Label
        {
            Text = "Hz:",
            Location = new Point(412, 14),
            Size = new Size(28, 26),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };

        _hzCombo = new ComboBox
        {
            Location = new Point(442, 13),
            Size = new Size(100, 28),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.8f),
            FlatStyle = FlatStyle.Flat
        };
        _hzCombo.SelectedIndexChanged += OnHzComboChanged;
        _toolTip.SetToolTip(_hzCombo, "Choose Max (Auto) or lock a specific refresh rate (e.g. 144Hz)");

        _currentStatusLabel = new Label
        {
            Text = "Current: --",
            Location = new Point(18, 48),
            Size = new Size(340, 24),
            ForeColor = AccentColor,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            AutoEllipsis = true
        };

        _maxHzButton = new Button
        {
            Text = "Max Hz",
            Location = new Point(366, 44),
            Size = new Size(82, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = DisabledBg,
            ForeColor = Color.FromArgb(164, 172, 192),
            Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
            Cursor = Cursors.No
        };
        _maxHzButton.FlatAppearance.BorderColor = Color.FromArgb(74, 82, 102);
        _maxHzButton.Click += (_, _) => ApplyCurrentResolutionMaxHz();

        _revertButton = new Button
        {
            Text = "Revert",
            Location = new Point(454, 44),
            Size = new Size(88, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = DisabledBg,
            ForeColor = Color.FromArgb(164, 172, 192),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.No
        };
        _revertButton.FlatAppearance.BorderColor = Color.FromArgb(74, 82, 102);
        _revertButton.Click += (_, _) =>
        {
            if (_stretchState.IsStretched)
                RevertTrueStretched();
        };

        topPanel.Controls.AddRange([monitorLabel, _monitorCombo, hzLabel, _hzCombo, _currentStatusLabel, _maxHzButton, _revertButton]);

        // Bottom bar
        var bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 194,
            BackColor = SurfaceColor
        };

        _trueStretchedCheckBox = new CheckBox
        {
            Text = "Enable True Stretched (disable monitor detection)",
            Checked = _stretchState.IsStretched || _config.EnableTrueStretched,
            Location = new Point(18, 10),
            Size = new Size(368, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _trueStretchedCheckBox.CheckedChanged += OnTrueStretchedCheckedChanged;

        _autoRevertValorantCheckBox = new CheckBox
        {
            Text = "Auto-revert when Valorant exits",
            Checked = _config.AutoRevertOnValorantExit,
            Location = new Point(18, 37),
            Size = new Size(320, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand
        };
        _autoRevertValorantCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoRevertOnValorantExit = _autoRevertValorantCheckBox.Checked;
            ConfigService.Save(_config);
            UpdateValorantWatcher();
        };

        _autoApplyValorantCheckBox = new CheckBox
        {
            Text = "Auto-apply last preset on Valorant launch",
            Checked = _config.AutoApplyOnValorantLaunch,
            Location = new Point(18, 64),
            Size = new Size(340, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand
        };
        _autoApplyValorantCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoApplyOnValorantLaunch = _autoApplyValorantCheckBox.Checked;
            ConfigService.Save(_config);
            UpdateValorantWatcher();
        };

        _confirmCheckBox = new CheckBox
        {
            Text = "Confirm before switching (Yes/No)",
            Checked = _config.ConfirmBeforeSwitch,
            Location = new Point(18, 91),
            Size = new Size(320, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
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
            Location = new Point(18, 118),
            Size = new Size(320, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand
        };
        _autoCloseCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoCloseAfterSwitch = _autoCloseCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _minimizeToTrayCheckBox = new CheckBox
        {
            Text = "Minimize to tray on close",
            Checked = _config.MinimizeToTrayOnClose,
            Location = new Point(18, 145),
            Size = new Size(220, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand
        };
        _minimizeToTrayCheckBox.CheckedChanged += (_, _) =>
        {
            _config.MinimizeToTrayOnClose = _minimizeToTrayCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _notificationsCheckBox = new CheckBox
        {
            Text = "Show tray notifications",
            Checked = _config.ShowNotifications,
            Location = new Point(242, 145),
            Size = new Size(200, 24),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.5f),
            Cursor = Cursors.Hand
        };
        _notificationsCheckBox.CheckedChanged += (_, _) =>
        {
            _config.ShowNotifications = _notificationsCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _addPresetButton = new Button
        {
            Text = "+ Pin Custom",
            Location = new Point(394, 74),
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

        bottomPanel.Controls.AddRange([
            _trueStretchedCheckBox,
            _autoRevertValorantCheckBox,
            _autoApplyValorantCheckBox,
            _confirmCheckBox,
            _autoCloseCheckBox,
            _minimizeToTrayCheckBox,
            _notificationsCheckBox,
            _addPresetButton
        ]);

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

        _supportedModes = DisplayService.GetSupportedModesWithMaxHz(_selectedMonitor.DeviceName);
        _supportedByKey = _supportedModes.ToDictionary(m => m.ResolutionKey, StringComparer.OrdinalIgnoreCase);

        PopulateHzCombo(current);
        UpdateStatusAndRevertUi(current);
        RenderPresetGroups(current);
    }

    private void PopulateHzCombo(DisplayModeInfo current)
    {
        if (_selectedMonitor is null)
            return;

        _suppressHzEvent = true;
        _hzCombo.Items.Clear();
        _hzCombo.Items.Add(new HzChoice(null, "Max (Auto)"));

        var rates = DisplayService.GetSupportedRefreshRates(_selectedMonitor.DeviceName, current.Width, current.Height);
        int selectedIndex = 0;
        foreach (int hz in rates)
        {
            var choice = new HzChoice(hz, $"{hz}Hz");
            int idx = _hzCombo.Items.Add(choice);
            if (_config.PreferredRefreshRate == hz)
                selectedIndex = idx;
        }

        _hzCombo.SelectedIndex = selectedIndex;
        _suppressHzEvent = false;
    }

    private void OnHzComboChanged(object? sender, EventArgs e)
    {
        if (_suppressHzEvent || _selectedMonitor is null)
            return;

        if (_hzCombo.SelectedItem is not HzChoice choice)
            return;

        _config.PreferredRefreshRate = choice.Hz;
        ConfigService.Save(_config);

        var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
        int targetHz = choice.Hz ?? (_supportedByKey.TryGetValue(current.ResolutionKey, out var maxMode) ? maxMode.RefreshRate : current.RefreshRate);

        if (targetHz > 0 && targetHz != current.RefreshRate)
        {
            ApplyResolution(new DisplayModeInfo(current.Width, current.Height, targetHz), isNativePreset: true, skipConfirm: true);
        }
        else
        {
            RefreshSelectedMonitor();
        }
    }

    private sealed record HzChoice(int? Hz, string Label)
    {
        public override string ToString() => Label;
    }

    private void UpdateStatusAndRevertUi(DisplayModeInfo current)
    {
        bool belowMaxHz = _supportedByKey.TryGetValue(current.ResolutionKey, out var maxMode) &&
                          current.RefreshRate > 0 &&
                          current.RefreshRate < maxMode.RefreshRate;

        if (belowMaxHz && maxMode is not null)
        {
            _maxHzButton.Cursor = Cursors.Hand;
            _maxHzButton.BackColor = ActiveBg;
            _maxHzButton.ForeColor = Color.White;
            _maxHzButton.FlatAppearance.BorderColor = Color.FromArgb(148, 202, 255);
            _maxHzButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(72, 152, 250);
            _maxHzButton.FlatAppearance.MouseDownBackColor = ActiveBg;
            _toolTip.SetToolTip(_maxHzButton, $"Force current resolution to {maxMode.RefreshRate}Hz");
        }
        else
        {
            _maxHzButton.Cursor = Cursors.No;
            _maxHzButton.BackColor = DisabledBg;
            _maxHzButton.ForeColor = Color.FromArgb(164, 172, 192);
            _maxHzButton.FlatAppearance.BorderColor = Color.FromArgb(74, 82, 102);
            _maxHzButton.FlatAppearance.MouseOverBackColor = DisabledBg;
            _maxHzButton.FlatAppearance.MouseDownBackColor = DisabledBg;
            _toolTip.SetToolTip(_maxHzButton, "Already running at Max Hz for this resolution.");
        }

        if (_stretchState.IsStretched)
        {
            _currentStatusLabel.ForeColor = StretchedStatusColor;
            _currentStatusLabel.Text = belowMaxHz && maxMode is not null
                ? $"Stretched @ {current.RefreshRate}Hz (Max: {maxMode.RefreshRate}Hz)"
                : $"True Stretched (Original: {_stretchState.OriginalWidth}x{_stretchState.OriginalHeight} @ {_stretchState.OriginalRefreshRate}Hz)";

            _revertButton.Cursor = Cursors.Hand;
            _revertButton.BackColor = RevertBg;
            _revertButton.ForeColor = Color.White;
            _revertButton.FlatAppearance.BorderColor = Color.FromArgb(255, 160, 148);
            _revertButton.FlatAppearance.MouseOverBackColor = RevertHover;
            _revertButton.FlatAppearance.MouseDownBackColor = RevertBg;
            _toolTip.SetToolTip(
                _revertButton,
                $"Re-enable monitor and restore {_stretchState.OriginalWidth}x{_stretchState.OriginalHeight} @ {_stretchState.OriginalRefreshRate}Hz");
        }
        else
        {
            _currentStatusLabel.ForeColor = belowMaxHz ? StretchedStatusColor : AccentColor;
            _currentStatusLabel.Text = belowMaxHz && maxMode is not null
                ? $"Current: {current.Width}x{current.Height} @ {current.RefreshRate}Hz (Max: {maxMode.RefreshRate}Hz)"
                : $"Current: {current.Width}x{current.Height} @ {current.RefreshRate}Hz";

            _revertButton.Cursor = Cursors.No;
            _revertButton.BackColor = DisabledBg;
            _revertButton.ForeColor = Color.FromArgb(164, 172, 192);
            _revertButton.FlatAppearance.BorderColor = Color.FromArgb(74, 82, 102);
            _revertButton.FlatAppearance.MouseOverBackColor = DisabledBg;
            _revertButton.FlatAppearance.MouseDownBackColor = DisabledBg;
            _toolTip.SetToolTip(_revertButton, "No active True Stretched session to revert.");
        }
    }

    private void ApplyCurrentResolutionMaxHz()
    {
        if (_selectedMonitor is null)
            return;

        if (_config.PreferredRefreshRate is not null)
        {
            _config.PreferredRefreshRate = null;
            ConfigService.Save(_config);
        }

        var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
        if (!_supportedByKey.TryGetValue(current.ResolutionKey, out var maxMode) ||
            current.RefreshRate >= maxMode.RefreshRate)
        {
            RefreshSelectedMonitor();
            return;
        }

        ApplyResolution(maxMode, isNativePreset: true, skipConfirm: true);
    }

    private void RenderPresetGroups(DisplayModeInfo currentMode)
    {
        _presetsPanel.SuspendLayout();
        _presetsPanel.Controls.Clear();

        // Built-in presets (Native + ordered Stretched/Custom presets without redundant game labels)
        var nativePresets = DisplayService.DefaultPresets
            .Where(p => string.Equals(p.Group, "Native", StringComparison.OrdinalIgnoreCase))
            .Select(p => (p.Width, p.Height, IsCustom: false, IsNative: true));

        var otherPresets = DisplayService.DefaultPresets
            .Where(p => !string.Equals(p.Group, "Native", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(p => p.Width)
            .ThenByDescending(p => p.Height)
            .Select(p => (p.Width, p.Height, IsCustom: false, IsNative: false));

        _presetsPanel.Controls.Add(CreateGroupSection(
            "Resolutions",
            nativePresets.Concat(otherPresets),
            currentMode));

        // Custom pinned presets
        if (_config.CustomPresets.Count > 0)
        {
            var customSection = CreateGroupSection(
                "Pinned Custom (right-click to unpin)",
                _config.CustomPresets
                    .OrderByDescending(p => p.Width)
                    .ThenByDescending(p => p.Height)
                    .Select(p => (p.Width, p.Height, IsCustom: true, IsNative: false)),
                currentMode);
            _presetsPanel.Controls.Add(customSection);
        }

        _presetsPanel.ResumeLayout();
    }

    private Control CreateGroupSection(
        string title,
        IEnumerable<(int Width, int Height, bool IsCustom, bool IsNative)> presets,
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
            MaximumSize = new Size(526, 0),
            Margin = new Padding(0)
        };

        foreach (var (width, height, isCustom, isNative) in presets)
        {
            string key = $"{width}x{height}";
            bool isSupported = _supportedByKey.TryGetValue(key, out var bestMode);
            bool isActive = isSupported &&
                            bestMode is not null &&
                            currentMode.Width == width &&
                            currentMode.Height == height &&
                            currentMode.RefreshRate == bestMode.RefreshRate;

            var btn = new Button
            {
                Width = 160,
                Height = 52,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 14, 12),
                Font = new Font("Segoe UI", 10.8f, isActive ? FontStyle.Bold : FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter
            };

            if (isSupported && bestMode is not null)
            {
                int targetHz = bestMode.RefreshRate;
                if (_config.PreferredRefreshRate is int prefHz &&
                    _selectedMonitor is not null &&
                    DisplayService.GetSupportedRefreshRates(_selectedMonitor.DeviceName, width, height).Contains(prefHz))
                {
                    targetHz = prefHz;
                }

                var targetMode = new DisplayModeInfo(width, height, targetHz);
                isActive = currentMode.Width == width &&
                           currentMode.Height == height &&
                           currentMode.RefreshRate == targetHz;

                btn.Enabled = true;
                btn.Cursor = Cursors.Hand;
                btn.Text = targetMode.DisplayLabel;
                btn.BackColor = isActive ? ActiveBg : ButtonBg;
                btn.ForeColor = TextPrimary;
                btn.FlatAppearance.BorderColor = isActive ? Color.FromArgb(148, 202, 255) : BorderColor;
                btn.FlatAppearance.BorderSize = isActive ? 2 : 1;
                btn.FlatAppearance.MouseOverBackColor = isActive ? ActiveBg : ButtonHover;
                btn.Click += (_, _) => ApplyResolution(targetMode, isNative);

                _toolTip.SetToolTip(
                    btn,
                    isActive
                        ? $"Active: {targetMode.DisplayLabel}"
                        : $"Click to switch to {targetMode.DisplayLabel}");

                AttachPresetContextMenu(btn, width, height, bestMode.RefreshRate, isNative, isCustom, currentMode);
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

                if (isCustom)
                    AttachUnpinOnlyMenu(btn, width, height, key);
            }

            row.Controls.Add(btn);
        }

        container.Controls.Add(row);
        return container;
    }

    private void AttachPresetContextMenu(
        Button btn,
        int width,
        int height,
        int maxHz,
        bool isNative,
        bool isCustom,
        DisplayModeInfo currentMode)
    {
        var menu = new ContextMenuStrip();
        menu.Opening += (_, _) =>
        {
            menu.Items.Clear();
            if (_selectedMonitor is not null)
            {
                var rates = DisplayService.GetSupportedRefreshRates(_selectedMonitor.DeviceName, width, height);
                foreach (int hz in rates)
                {
                    string label = hz == maxHz ? $"{hz}Hz (Max)" : $"{hz}Hz";
                    var hzItem = new ToolStripMenuItem(label)
                    {
                        Checked = currentMode.Width == width &&
                                  currentMode.Height == height &&
                                  currentMode.RefreshRate == hz
                    };
                    var chosenMode = new DisplayModeInfo(width, height, hz);
                    hzItem.Click += (_, _) => ApplyResolution(chosenMode, isNative);
                    menu.Items.Add(hzItem);
                }
            }

            if (isCustom)
            {
                if (menu.Items.Count > 0)
                    menu.Items.Add(new ToolStripSeparator());

                var removeItem = new ToolStripMenuItem($"Unpin {width}x{height}");
                removeItem.Click += (_, _) =>
                {
                    _config.CustomPresets.RemoveAll(p => p.Width == width && p.Height == height);
                    ConfigService.Save(_config);
                    RefreshSelectedMonitor();
                };
                menu.Items.Add(removeItem);
            }
        };
        btn.ContextMenuStrip = menu;
    }

    private void AttachUnpinOnlyMenu(Button btn, int width, int height, string key)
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

    private void OnTrueStretchedCheckedChanged(object? sender, EventArgs e)
    {
        if (_suppressTrueStretchedEvent)
            return;

        bool enable = _trueStretchedCheckBox.Checked;
        _config.EnableTrueStretched = enable;
        ConfigService.Save(_config);

        if (enable)
        {
            if (!TryEnableTrueStretched())
            {
                _suppressTrueStretchedEvent = true;
                _trueStretchedCheckBox.Checked = false;
                _suppressTrueStretchedEvent = false;
                _config.EnableTrueStretched = false;
                ConfigService.Save(_config);
                return;
            }

            UpdateValorantWatcher();
            RefreshSelectedMonitor();
        }
        else if (_stretchState.IsStretched)
        {
            RevertTrueStretched();
        }
    }

    private bool TryEnableTrueStretched()
    {
        if (_selectedMonitor is null)
            return false;

        if (_stretchState.IsStretched)
            return true;

        string? instanceId = MonitorDeviceService.ResolveInstanceId(_selectedMonitor.DeviceId);
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            MessageBox.Show(
                "Could not detect the Windows PnP Instance ID for this monitor.",
                "WidePeek - True Stretched Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return false;
        }

        var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
        _stretchState = new StretchState
        {
            IsStretched = true,
            DeviceName = _selectedMonitor.DeviceName,
            PnPInstanceId = instanceId,
            OriginalWidth = current.Width,
            OriginalHeight = current.Height,
            OriginalRefreshRate = current.RefreshRate
        };
        StateService.Save(_stretchState);

        var disableResult = MonitorDeviceService.DisableDevice(instanceId);
        if (!disableResult.Success)
        {
            MessageBox.Show(
                disableResult.Message,
                "WidePeek - pnputil Error",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            _stretchState = new StretchState();
            StateService.Clear();
            return false;
        }

        return true;
    }

    private void ApplyResolution(DisplayModeInfo mode, bool isNativePreset, bool skipConfirm = false)
    {
        if (_selectedMonitor is null)
            return;

        bool useTrueStretched = _config.EnableTrueStretched && !isNativePreset;

        if (_config.ConfirmBeforeSwitch && !skipConfirm)
        {
            string prompt = useTrueStretched && !_stretchState.IsStretched
                ? $"Enable True Stretched and switch {_selectedMonitor.DisplayName} to {mode.Width}x{mode.Height} @ {mode.RefreshRate}Hz?\n\nThis will temporarily disable the monitor PnP device via pnputil."
                : $"Switch {_selectedMonitor.DisplayName} to {mode.Width}x{mode.Height} @ {mode.RefreshRate}Hz?";

            var confirm = MessageBox.Show(
                prompt,
                "WidePeek - Confirm Resolution Change",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirm != DialogResult.Yes)
                return;
        }

        if (useTrueStretched && !_stretchState.IsStretched)
        {
            if (!TryEnableTrueStretched())
            {
                RefreshSelectedMonitor();
                return;
            }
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
            RefreshSelectedMonitor();
            return;
        }

        if (!isNativePreset)
        {
            _config.LastStretchedResolution = mode.ResolutionKey;
            ConfigService.Save(_config);
        }

        if (_config.AutoCloseAfterSwitch && !useTrueStretched && !skipConfirm)
        {
            Close();
            return;
        }

        UpdateValorantWatcher();
        RefreshSelectedMonitor();
    }

    private void RevertTrueStretched()
    {
        if (!_stretchState.IsStretched)
            return;

        if (!string.IsNullOrWhiteSpace(_stretchState.PnPInstanceId))
        {
            var enableResult = MonitorDeviceService.EnableDevice(_stretchState.PnPInstanceId);
            if (!enableResult.Success)
            {
                MessageBox.Show(
                    enableResult.Message,
                    "WidePeek - Failed to Re-enable Monitor",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }
        }

        if (_stretchState.OriginalWidth > 0 && _stretchState.OriginalHeight > 0 && _stretchState.OriginalRefreshRate > 0)
        {
            var restoreResult = DisplayService.ApplyMode(
                _stretchState.DeviceName,
                _stretchState.OriginalWidth,
                _stretchState.OriginalHeight,
                _stretchState.OriginalRefreshRate);

            if (!restoreResult.Success)
            {
                MessageBox.Show(
                    restoreResult.Message,
                    "WidePeek - Monitor Re-enabled, Restore Warning",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
        }

        _stretchState = new StretchState();
        StateService.Clear();

        if (_trueStretchedCheckBox.Checked)
        {
            _suppressTrueStretchedEvent = true;
            _trueStretchedCheckBox.Checked = false;
            _suppressTrueStretchedEvent = false;
            _config.EnableTrueStretched = false;
            ConfigService.Save(_config);
        }

        UpdateValorantWatcher();
        RefreshSelectedMonitor();
    }

    private void UpdateValorantWatcher()
    {
        bool watchExit = _config.AutoRevertOnValorantExit && _stretchState.IsStretched;
        bool watchLaunch = _config.AutoApplyOnValorantLaunch &&
                           !_stretchState.IsStretched &&
                           !string.IsNullOrWhiteSpace(_config.LastStretchedResolution);

        if (watchExit || watchLaunch)
        {
            if (!_valorantTimer.Enabled)
            {
                _wasValorantRunning = IsValorantRunning();
                _valorantTimer.Start();
            }
        }
        else
        {
            _valorantTimer.Stop();
            _wasValorantRunning = false;
        }
    }

    private void OnValorantTimerTick(object? sender, EventArgs e)
    {
        bool isRunning = IsValorantRunning();

        if (!_wasValorantRunning && isRunning)
        {
            _wasValorantRunning = true;

            if (_config.AutoApplyOnValorantLaunch &&
                !_stretchState.IsStretched &&
                !string.IsNullOrWhiteSpace(_config.LastStretchedResolution) &&
                _supportedByKey.TryGetValue(_config.LastStretchedResolution, out var targetMode))
            {
                ApplyResolution(targetMode, isNativePreset: false, skipConfirm: true);

                if (_config.ShowNotifications)
                {
                    _notifyIcon.ShowBalloonTip(
                        2500,
                        "WidePeek",
                        $"Valorant launched — applied {targetMode.DisplayLabel}.",
                        ToolTipIcon.Info);
                }
            }
            return;
        }

        if (_wasValorantRunning && !isRunning)
        {
            _wasValorantRunning = false;

            if (_config.AutoRevertOnValorantExit && _stretchState.IsStretched)
            {
                RevertTrueStretched();

                if (_config.ShowNotifications)
                {
                    _notifyIcon.ShowBalloonTip(
                        2500,
                        "WidePeek",
                        "Valorant exited — restored your original resolution.",
                        ToolTipIcon.Info);
                }
            }
            else
            {
                UpdateValorantWatcher();
            }
        }
    }

    private static bool IsValorantRunning()
    {
        var processes = Process.GetProcessesByName("VALORANT-Win64-Shipping");
        bool running = processes.Length > 0;
        foreach (var p in processes)
            p.Dispose();
        return running;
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

    private void RebuildTrayMenu()
    {
        _trayMenu.Items.Clear();

        if (_selectedMonitor is not null)
        {
            var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
            var addedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var preset in DisplayService.DefaultPresets)
            {
                bool isNative = string.Equals(preset.Group, "Native", StringComparison.OrdinalIgnoreCase);
                AddTrayPresetItem(preset.Key, isNative, current, addedKeys);
            }

            foreach (var custom in _config.CustomPresets)
            {
                AddTrayPresetItem(custom.Key, isNative: false, current, addedKeys);
            }

            if (addedKeys.Count > 0)
                _trayMenu.Items.Add(new ToolStripSeparator());
        }

        var revertItem = new ToolStripMenuItem("Revert")
        {
            Enabled = _stretchState.IsStretched
        };
        revertItem.Click += (_, _) => RevertTrueStretched();
        _trayMenu.Items.Add(revertItem);

        _trayMenu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) =>
        {
            _allowExit = true;
            Close();
        };
        _trayMenu.Items.Add(exitItem);
    }

    private void AddTrayPresetItem(
        string key,
        bool isNative,
        DisplayModeInfo current,
        HashSet<string> addedKeys)
    {
        if (!_supportedByKey.TryGetValue(key, out var mode) || !addedKeys.Add(key))
            return;

        var item = new ToolStripMenuItem(mode.DisplayLabel)
        {
            Checked = current.Width == mode.Width &&
                      current.Height == mode.Height &&
                      current.RefreshRate == mode.RefreshRate
        };
        item.Click += (_, _) => ApplyResolution(mode, isNative);
        _trayMenu.Items.Add(item);
    }

    private void RestoreFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        LoadMonitors();
    }

    private void OnSystemDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (IsDisposed || !IsHandleCreated)
            return;

        try
        {
            BeginInvoke(LoadMonitors);
        }
        catch
        {
            // Ignore if form is closing.
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !_allowExit && _config.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            Hide();
            if (!_shownTrayHint && _config.ShowNotifications)
            {
                _shownTrayHint = true;
                _notifyIcon.ShowBalloonTip(
                    2000,
                    "WidePeek",
                    "WidePeek is running in the system tray. Right-click the icon to switch resolutions or exit.",
                    ToolTipIcon.Info);
            }
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= OnSystemDisplaySettingsChanged;
        _valorantTimer.Stop();
        _valorantTimer.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _trayMenu.Dispose();
        base.OnFormClosed(e);
    }
}
