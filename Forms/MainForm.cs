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
    private readonly Panel _topPanel;
    private readonly Panel _bottomPanel;
    private readonly ComboBox _monitorCombo;
    private readonly ComboBox _hzCombo;
    private readonly Label _currentStatusLabel;
    private readonly FlowLayoutPanel _presetsPanel;
    private readonly CheckBox _trueStretchedCheckBox;
    private readonly CheckBox _confirmCheckBox;
    private readonly CheckBox _autoCloseCheckBox;
    private readonly CheckBox _minimizeToTrayCheckBox;
    private readonly CheckBox _autoRevertValorantCheckBox;
    private readonly CheckBox _autoDisableMonitorValorantCheckBox;
    private readonly CheckBox _autoApplyValorantCheckBox;
    private readonly CheckBox _notificationsCheckBox;
    private readonly Label _autoModeNoteLabel;
    private readonly Button _maxHzButton;
    private readonly Button _revertButton;
    private readonly Button _addPresetButton;
    private readonly ToolTip _toolTip;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _trayMenu;
    private readonly System.Windows.Forms.Timer _valorantTimer;
    private readonly Icon? _extractedTrayIcon;
    private readonly Font _groupTitleFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    private readonly Font _presetFontRegular = new("Segoe UI", 9.8f, FontStyle.Regular);
    private readonly Font _presetFontBold = new("Segoe UI", 9.8f, FontStyle.Bold);
    private readonly Font _presetFontUnsupported = new("Segoe UI", 8.8f, FontStyle.Regular);

    private List<MonitorInfo> _monitors = [];
    private MonitorInfo? _selectedMonitor;
    private Dictionary<string, DisplayModeInfo> _supportedByKey = new(StringComparer.OrdinalIgnoreCase);
    private List<DisplayModeInfo> _supportedModes = [];
    private (int Width, int Height) _selectedNativeResolution = (1920, 1080);
    private bool _suppressMonitorEvent;
    private bool _suppressHzEvent;
    private bool _suppressTrueStretchedEvent;
    private bool _allowExit;
    private bool _shownTrayHint;
    private bool _wasValorantRunning;
    private bool _notifiedValorantStillRunning;
    private bool _isReverting;

    public MainForm()
    {
        _config = ConfigService.Load();
        bool configNormalized = false;
        if (_config.AutoApplyOnValorantLaunch)
        {
            _config.AutoApplyOnValorantLaunch = false;
            configNormalized = true;
        }
        if ((_config.AutoDisableMonitorOnValorantLaunch || _config.AutoRevertOnValorantExit) &&
            !_config.MinimizeToTrayOnClose)
        {
            _config.MinimizeToTrayOnClose = true;
            configNormalized = true;
        }
        if (configNormalized)
        {
            ConfigService.Save(_config);
        }

        _stretchState = StateService.Load();
        ReconcileStretchState();

        SuspendLayout();

        Text = "WidePeek";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(560, 634);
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

        try
        {
            _extractedTrayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }
        catch
        {
            _extractedTrayIcon = null;
        }

        _notifyIcon = new NotifyIcon
        {
            Icon = _extractedTrayIcon ?? SystemIcons.Application,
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

        // Top bar
        _topPanel = new Panel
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

        _topPanel.Controls.AddRange([monitorLabel, _monitorCombo, hzLabel, _hzCombo, _currentStatusLabel, _maxHzButton, _revertButton]);

        // Bottom bar
        _bottomPanel = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 244,
            BackColor = SurfaceColor
        };

        _autoCloseCheckBox = new CheckBox
        {
            Text = "Auto-close after switching",
            Checked = _config.AutoCloseAfterSwitch,
            Location = new Point(18, 12),
            Size = new Size(370, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
            Cursor = Cursors.Hand
        };
        _autoCloseCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoCloseAfterSwitch = _autoCloseCheckBox.Checked;
            ConfigService.Save(_config);
            UpdateAutoNoteStyle();
        };
        _toolTip.SetToolTip(_autoCloseCheckBox, "Hides to tray if 'Minimize to tray on close' is checked; otherwise exits the app completely.");

        _autoDisableMonitorValorantCheckBox = new CheckBox
        {
            Text = "Auto-disable monitor on Valorant launch",
            Checked = _config.AutoDisableMonitorOnValorantLaunch,
            Location = new Point(18, 45),
            Size = new Size(372, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
            Cursor = Cursors.Hand
        };
        _autoDisableMonitorValorantCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoDisableMonitorOnValorantLaunch = _autoDisableMonitorValorantCheckBox.Checked;
            if (_autoDisableMonitorValorantCheckBox.Checked && !_config.MinimizeToTrayOnClose)
            {
                if (_minimizeToTrayCheckBox is not null)
                    _minimizeToTrayCheckBox.Checked = true;
            }
            ConfigService.Save(_config);
            UpdateValorantWatcher(allowAlreadyRunning: true, forceRecheckRunning: _autoDisableMonitorValorantCheckBox.Checked);
            UpdateAutoNoteStyle();
        };
        _toolTip.SetToolTip(_autoDisableMonitorValorantCheckBox, "Automatically turns on 'Minimize to tray on close'. Disables the selected Display when Valorant is launched (or already running).");

        _autoRevertValorantCheckBox = new CheckBox
        {
            Text = "Auto-revert when Valorant exits",
            Checked = _config.AutoRevertOnValorantExit,
            Location = new Point(18, 78),
            Size = new Size(370, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
            Cursor = Cursors.Hand
        };
        _autoRevertValorantCheckBox.CheckedChanged += (_, _) =>
        {
            _config.AutoRevertOnValorantExit = _autoRevertValorantCheckBox.Checked;
            if (_autoRevertValorantCheckBox.Checked && !_config.MinimizeToTrayOnClose)
            {
                if (_minimizeToTrayCheckBox is not null)
                    _minimizeToTrayCheckBox.Checked = true;
            }
            ConfigService.Save(_config);
            UpdateValorantWatcher();
            UpdateAutoNoteStyle();
        };
        _toolTip.SetToolTip(_autoRevertValorantCheckBox, "Requires WidePeek to remain open or minimized to the system tray.");

        _autoApplyValorantCheckBox = new CheckBox
        {
            Text = "Auto-apply last preset on Valorant launch",
            Checked = _config.AutoApplyOnValorantLaunch,
            Visible = false,
            Location = new Point(18, 78),
            Size = new Size(370, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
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
            Location = new Point(18, 111),
            Size = new Size(370, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
            Cursor = Cursors.Hand
        };
        _confirmCheckBox.CheckedChanged += (_, _) =>
        {
            _config.ConfirmBeforeSwitch = _confirmCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _trueStretchedCheckBox = new CheckBox
        {
            Text = "Disable monitor detection",
            Checked = _stretchState.IsStretched || _config.EnableTrueStretched,
            Location = new Point(18, 144),
            Size = new Size(370, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _trueStretchedCheckBox.CheckedChanged += OnTrueStretchedCheckedChanged;

        _minimizeToTrayCheckBox = new CheckBox
        {
            Text = "Minimize to tray on close",
            Checked = _config.MinimizeToTrayOnClose,
            Location = new Point(18, 177),
            Size = new Size(246, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
            Cursor = Cursors.Hand
        };
        _minimizeToTrayCheckBox.CheckedChanged += (_, _) =>
        {
            _config.MinimizeToTrayOnClose = _minimizeToTrayCheckBox.Checked;
            if (!_minimizeToTrayCheckBox.Checked)
            {
                if (_autoDisableMonitorValorantCheckBox.Checked)
                    _autoDisableMonitorValorantCheckBox.Checked = false;
                if (_autoRevertValorantCheckBox.Checked)
                    _autoRevertValorantCheckBox.Checked = false;
                if (_autoApplyValorantCheckBox.Checked)
                    _autoApplyValorantCheckBox.Checked = false;
            }
            ConfigService.Save(_config);
            UpdateAutoNoteStyle();
        };
        _toolTip.SetToolTip(_minimizeToTrayCheckBox, "Keep WidePeek running in the system tray on close (needed if you close the window while using Auto options).");

        _notificationsCheckBox = new CheckBox
        {
            Text = "Show tray notifications",
            Checked = _config.ShowNotifications,
            Location = new Point(272, 177),
            Size = new Size(268, 31),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 11.2f),
            Cursor = Cursors.Hand
        };
        _notificationsCheckBox.CheckedChanged += (_, _) =>
        {
            _config.ShowNotifications = _notificationsCheckBox.Checked;
            ConfigService.Save(_config);
        };

        _addPresetButton = new Button
        {
            Text = "Manage Presets",
            Location = new Point(394, 92),
            Size = new Size(148, 36),
            FlatStyle = FlatStyle.Flat,
            BackColor = ButtonBg,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9.6f, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _addPresetButton.FlatAppearance.BorderColor = BorderColor;
        _addPresetButton.FlatAppearance.MouseOverBackColor = ButtonHover;
        _addPresetButton.Click += OnAddPresetClicked;

        _autoModeNoteLabel = new Label
        {
            Text = "Note: Auto options only work while WidePeek is open or in tray (exiting stops them).",
            Location = new Point(18, 214),
            Size = new Size(524, 22),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.8f),
            AutoEllipsis = true
        };
        UpdateAutoNoteStyle();

        _bottomPanel.Controls.AddRange([
            _trueStretchedCheckBox,
            _autoRevertValorantCheckBox,
            _autoDisableMonitorValorantCheckBox,
            _autoApplyValorantCheckBox,
            _confirmCheckBox,
            _autoCloseCheckBox,
            _minimizeToTrayCheckBox,
            _notificationsCheckBox,
            _addPresetButton,
            _autoModeNoteLabel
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
        Controls.Add(_bottomPanel);
        Controls.Add(_topPanel);

        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        ResumeLayout(performLayout: false);
        PerformAutoScale();

        LoadMonitors();
        UpdateValorantWatcher();
        SystemEvents.DisplaySettingsChanged += OnSystemDisplaySettingsChanged;
    }

    private int Dpi(int px) => (int)Math.Round(px * (DeviceDpi / 96.0));

    private bool IsSelectedMonitorStretched =>
        _stretchState.IsStretched &&
        _selectedMonitor is not null &&
        (string.IsNullOrWhiteSpace(_stretchState.DeviceName) ||
         string.Equals(_selectedMonitor.DeviceName, _stretchState.DeviceName, StringComparison.OrdinalIgnoreCase));

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        if (_selectedMonitor is not null)
            RefreshSelectedMonitor();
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
            ClearPresetsPanel();
            return;
        }

        var current = DisplayService.GetCurrentMode(_selectedMonitor.DeviceName);
        _selectedMonitor = _selectedMonitor with { CurrentMode = current };

        _supportedModes = DisplayService.GetSupportedModesWithMaxHz(_selectedMonitor.DeviceName);
        _supportedByKey = _supportedModes.ToDictionary(m => m.ResolutionKey, StringComparer.OrdinalIgnoreCase);
        _selectedNativeResolution = DisplayService.GetNativeResolution(_selectedMonitor.DeviceName, _supportedModes);

        if (_config.NeedsNativePresetSeed)
        {
            _config.NeedsNativePresetSeed = false;
            var (natW, natH) = _selectedNativeResolution;
            if (natW > 0 && natH > 0 && !PinnedPresets.Any(p => p.Width == natW && p.Height == natH))
            {
                PinnedPresets.Insert(0, new CustomPresetItem { Width = natW, Height = natH });
            }
            ConfigService.Save(_config);
        }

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
            _revertButton.Cursor = Cursors.Hand;
            _revertButton.BackColor = RevertBg;
            _revertButton.ForeColor = Color.White;
            _revertButton.FlatAppearance.BorderColor = Color.FromArgb(255, 160, 148);
            _revertButton.FlatAppearance.MouseOverBackColor = RevertHover;
            _revertButton.FlatAppearance.MouseDownBackColor = RevertBg;

            bool originalWasStretched =
                !string.IsNullOrWhiteSpace(_config.LastStretchedResolution) &&
                string.Equals($"{_stretchState.OriginalWidth}x{_stretchState.OriginalHeight}", _config.LastStretchedResolution, StringComparison.OrdinalIgnoreCase);

            string restoreLabel = (!originalWasStretched && _stretchState.OriginalWidth > 0 && _stretchState.OriginalHeight > 0)
                ? $"{_stretchState.OriginalWidth}x{_stretchState.OriginalHeight} @ {_stretchState.OriginalRefreshRate}Hz"
                : $"{_selectedNativeResolution.Width}x{_selectedNativeResolution.Height}";

            _toolTip.SetToolTip(_revertButton, $"Re-enable monitor and restore {restoreLabel}");

            if (IsSelectedMonitorStretched)
            {
                _currentStatusLabel.ForeColor = StretchedStatusColor;
                _currentStatusLabel.Text = belowMaxHz && maxMode is not null
                    ? $"Stretched @ {current.RefreshRate}Hz (Max: {maxMode.RefreshRate}Hz)"
                    : $"True Stretched (Original: {restoreLabel})";
            }
            else
            {
                _currentStatusLabel.ForeColor = belowMaxHz ? StretchedStatusColor : AccentColor;
                _currentStatusLabel.Text = belowMaxHz && maxMode is not null
                    ? $"Current: {current.Width}x{current.Height} @ {current.RefreshRate}Hz (Max: {maxMode.RefreshRate}Hz)"
                    : $"Current: {current.Width}x{current.Height} @ {current.RefreshRate}Hz";
            }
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

    private DisplayModeInfo ResolvePreferredMode(string deviceName, DisplayModeInfo maxHzMode)
    {
        if (_config.PreferredRefreshRate is int prefHz &&
            DisplayService.GetSupportedRefreshRates(deviceName, maxHzMode.Width, maxHzMode.Height).Contains(prefHz))
        {
            return new DisplayModeInfo(maxHzMode.Width, maxHzMode.Height, prefHz);
        }

        return maxHzMode;
    }

    private void ClearPresetsPanel()
    {
        DisposeChildControls(_presetsPanel);
    }

    private static void DisposeChildControls(Control parent)
    {
        while (parent.Controls.Count > 0)
        {
            var child = parent.Controls[parent.Controls.Count - 1];
            parent.Controls.RemoveAt(parent.Controls.Count - 1);

            if (child.ContextMenuStrip is { } cms)
            {
                child.ContextMenuStrip = null;
                cms.Dispose();
            }

            if (child.Controls.Count > 0)
                DisposeChildControls(child);

            child.Dispose();
        }
    }

    private List<CustomPresetItem> PinnedPresets => _config.PinnedPresets ??= ConfigService.CreateDefaultPinnedPresets();

    private bool IsNativeResolution(int width, int height)
    {
        if (IsSelectedMonitorStretched &&
            _stretchState.OriginalWidth > 0 &&
            _stretchState.OriginalHeight > 0)
        {
            bool originalWasStretched =
                !string.IsNullOrWhiteSpace(_config.LastStretchedResolution) &&
                string.Equals($"{_stretchState.OriginalWidth}x{_stretchState.OriginalHeight}", _config.LastStretchedResolution, StringComparison.OrdinalIgnoreCase);

            if (!originalWasStretched)
                return width == _stretchState.OriginalWidth && height == _stretchState.OriginalHeight;
        }

        if (_selectedNativeResolution is { Width: > 0, Height: > 0 })
            return width == _selectedNativeResolution.Width && height == _selectedNativeResolution.Height;

        return DisplayService.IsDefaultNativeResolution(width, height);
    }

    private List<(int Width, int Height, bool IsNative)> GetOrderedPinnedPresets()
    {
        var items = PinnedPresets
            .Select(p => (p.Width, p.Height, IsNative: IsNativeResolution(p.Width, p.Height)))
            .ToList();

        var nativeItems = items
            .Where(p => p.IsNative)
            .OrderByDescending(p => p.Width)
            .ThenByDescending(p => p.Height);

        var otherItems = items
            .Where(p => !p.IsNative)
            .OrderByDescending(p => p.Width)
            .ThenByDescending(p => p.Height);

        return nativeItems.Concat(otherItems).ToList();
    }

    private void UnpinPreset(int width, int height)
    {
        PinnedPresets.RemoveAll(p => p.Width == width && p.Height == height);
        ConfigService.Save(_config);
        RefreshSelectedMonitor();
    }

    private void RenderPresetGroups(DisplayModeInfo currentMode)
    {
        _presetsPanel.SuspendLayout();
        _presetsPanel.AutoScrollPosition = Point.Empty;
        ClearPresetsPanel();

        var pinnedList = GetOrderedPinnedPresets();
        int minWidth = Dpi(300);
        int baseAvailableWidth = Math.Max(minWidth, ClientSize.Width - _presetsPanel.Padding.Horizontal);

        Control section;
        int maxVisibleRows = 4;
        int rowHeight = Dpi(60);
        bool needsScroll = false;

        if (pinnedList.Count == 0)
        {
            section = CreateEmptyPresetsState(baseAvailableWidth);
            _presetsPanel.Controls.Add(section);
        }
        else
        {
            int columns = (pinnedList.Count <= 2 || pinnedList.Count == 4) ? 2 : 3;
            int rowCount = (pinnedList.Count + columns - 1) / columns;
            needsScroll = rowCount > maxVisibleRows;
            int gridWidth = needsScroll
                ? Math.Max(minWidth, baseAvailableWidth - SystemInformation.VerticalScrollBarWidth)
                : baseAvailableWidth;

            section = CreateGroupSection(
                "Pinned Resolutions (right-click for Hz / unpin)",
                pinnedList,
                currentMode,
                gridWidth,
                columns,
                rowHeight);
            _presetsPanel.Controls.Add(section);
        }

        _presetsPanel.AutoScroll = needsScroll;
        _presetsPanel.ResumeLayout(performLayout: true);
        AdjustWindowHeightToPresets(section, maxVisibleRows, rowHeight);
    }

    private void AdjustWindowHeightToPresets(Control section, int maxVisibleRows, int rowHeight)
    {
        int contentHeight = section.Height > 0
            ? section.Height
            : section.GetPreferredSize(new Size(ClientSize.Width - _presetsPanel.Padding.Horizontal, 0)).Height;

        int desiredPresetsHeight = _presetsPanel.Padding.Vertical + contentHeight + Dpi(4);
        int maxPresetsHeight = _presetsPanel.Padding.Vertical + (maxVisibleRows * rowHeight) + Dpi(34);
        int targetPresetsHeight = Math.Clamp(desiredPresetsHeight, Dpi(92), maxPresetsHeight);
        int targetClientHeight = _topPanel.Height + _bottomPanel.Height + targetPresetsHeight;

        if (WindowState == FormWindowState.Normal && Math.Abs(ClientSize.Height - targetClientHeight) > 1)
        {
            ClientSize = new Size(ClientSize.Width, targetClientHeight);
        }
    }

    private Control CreateEmptyPresetsState(int width)
    {
        var panel = new Panel
        {
            Size = new Size(width, Dpi(64)),
            Margin = new Padding(0),
            BackColor = SurfaceColor
        };

        var label = new Label
        {
            Dock = DockStyle.Fill,
            Text = "No pinned resolutions. Click \"Manage Presets\" below to pin your favorites.",
            ForeColor = TextMuted,
            Font = _presetFontRegular,
            TextAlign = ContentAlignment.MiddleCenter
        };
        panel.Controls.Add(label);
        return panel;
    }

    private Control CreateGroupSection(
        string title,
        IReadOnlyList<(int Width, int Height, bool IsNative)> presets,
        DisplayModeInfo currentMode,
        int gridWidth,
        int columns,
        int rowHeight)
    {
        int rowCount = Math.Max(1, (presets.Count + columns - 1) / columns);

        var container = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = new Padding(0)
        };

        var label = new Label
        {
            Text = title,
            ForeColor = TextMuted,
            Font = _groupTitleFont,
            AutoSize = true,
            Margin = new Padding(Dpi(2), 0, 0, Dpi(6))
        };
        container.Controls.Add(label);

        var grid = new TableLayoutPanel
        {
            ColumnCount = columns,
            RowCount = rowCount,
            Width = gridWidth,
            Height = rowCount * rowHeight,
            Margin = new Padding(0),
            Padding = new Padding(0),
            BackColor = BgColor
        };

        for (int c = 0; c < columns; c++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));

        for (int r = 0; r < rowCount; r++)
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, rowHeight));

        int sideGap = Dpi(5);
        int bottomGap = Dpi(10);

        for (int i = 0; i < presets.Count; i++)
        {
            var (width, height, isNative) = presets[i];
            int col = i % columns;
            int rowIndex = i / columns;

            string key = $"{width}x{height}";
            bool isSupported = _supportedByKey.TryGetValue(key, out var bestMode);

            int leftMargin = col == 0 ? 0 : sideGap;
            int rightMargin = col == columns - 1 ? 0 : sideGap;

            var btn = new Button
            {
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(leftMargin, 0, rightMargin, bottomGap),
                TextAlign = ContentAlignment.MiddleCenter
            };

            if (isSupported && bestMode is not null)
            {
                var targetMode = _selectedMonitor is not null
                    ? ResolvePreferredMode(_selectedMonitor.DeviceName, bestMode)
                    : bestMode;
                bool isActive = currentMode.Width == width &&
                                currentMode.Height == height &&
                                currentMode.RefreshRate == targetMode.RefreshRate;

                btn.Enabled = true;
                btn.Cursor = Cursors.Hand;
                btn.Font = isActive ? _presetFontBold : _presetFontRegular;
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
                        ? $"Active: {targetMode.DisplayLabel} (right-click for Hz / unpin)"
                        : $"Click to switch to {targetMode.DisplayLabel} (right-click for Hz / unpin)");

                AttachPresetContextMenu(btn, width, height, bestMode.RefreshRate, isNative, currentMode);
            }
            else
            {
                btn.Enabled = true;
                btn.Cursor = Cursors.No;
                btn.Text = $"{key}\n(Not supported)";
                btn.Font = _presetFontUnsupported;
                btn.BackColor = DisabledBg;
                btn.ForeColor = Color.FromArgb(190, 198, 218);
                btn.FlatAppearance.BorderColor = Color.FromArgb(74, 82, 102);
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.MouseOverBackColor = DisabledBg;
                btn.FlatAppearance.MouseDownBackColor = DisabledBg;
                _toolTip.SetToolTip(btn, "Not created in NVIDIA/AMD (right-click to unpin)");

                AttachUnpinOnlyMenu(btn, width, height, key);
            }

            grid.Controls.Add(btn, col, rowIndex);
        }

        container.Controls.Add(grid);
        return container;
    }

    private void AttachPresetContextMenu(
        Button btn,
        int width,
        int height,
        int maxHz,
        bool isNative,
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

            if (menu.Items.Count > 0)
                menu.Items.Add(new ToolStripSeparator());

            var removeItem = new ToolStripMenuItem($"Unpin {width}x{height}");
            removeItem.Click += (_, _) => UnpinPreset(width, height);
            menu.Items.Add(removeItem);
        };
        btn.ContextMenuStrip = menu;
    }

    private void AttachUnpinOnlyMenu(Button btn, int width, int height, string key)
    {
        var menu = new ContextMenuStrip();
        var removeItem = new ToolStripMenuItem($"Unpin {key}");
        removeItem.Click += (_, _) => UnpinPreset(width, height);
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

    private bool TryEnableTrueStretched(MonitorInfo? targetMonitor = null, bool silentErrors = false)
    {
        var monitor = targetMonitor ?? _selectedMonitor;
        if (monitor is null)
            return false;

        if (_stretchState.IsStretched)
            return true;

        if (string.IsNullOrWhiteSpace(monitor.DeviceId))
        {
            _monitors = DisplayService.GetMonitors();
            monitor = _monitors.FirstOrDefault(m =>
                string.Equals(m.DeviceName, monitor.DeviceName, StringComparison.OrdinalIgnoreCase)) ?? monitor;
        }

        string? instanceId = MonitorDeviceService.ResolveInstanceId(monitor.DeviceId, _monitors.Count);
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            ShowStretchError(
                "Could not detect the Windows PnP Instance ID for this monitor.",
                "WidePeek - True Stretched Error",
                silentErrors);
            return false;
        }

        var current = DisplayService.GetCurrentMode(monitor.DeviceName);
        _stretchState = new StretchState
        {
            IsStretched = true,
            DeviceName = monitor.DeviceName,
            PnPInstanceId = instanceId,
            OriginalWidth = current.Width,
            OriginalHeight = current.Height,
            OriginalRefreshRate = current.RefreshRate
        };
        StateService.Save(_stretchState);

        var disableResult = MonitorDeviceService.DisableDevice(instanceId);
        if (!disableResult.Success)
        {
            ShowStretchError(
                disableResult.Message,
                "WidePeek - pnputil Error",
                silentErrors);
            _stretchState = new StretchState();
            StateService.Clear();
            return false;
        }

        return true;
    }

    private void ShowStretchError(string message, string title, bool silent)
    {
        if (silent)
        {
            if (_config.ShowNotifications)
                _notifyIcon.ShowBalloonTip(3000, title, message, ToolTipIcon.Warning);
            return;
        }

        MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    private void ApplyResolution(DisplayModeInfo mode, bool isNativePreset, bool skipConfirm = false)
    {
        if (_selectedMonitor is null)
            return;

        bool autoDisableNow = !isNativePreset &&
                              !_stretchState.IsStretched &&
                              _config.AutoDisableMonitorOnValorantLaunch &&
                              IsValorantRunning();
        bool useTrueStretched = (_config.EnableTrueStretched || autoDisableNow) && !isNativePreset;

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

            if (!_trueStretchedCheckBox.Checked || !_config.EnableTrueStretched)
            {
                _suppressTrueStretchedEvent = true;
                _trueStretchedCheckBox.Checked = true;
                _suppressTrueStretchedEvent = false;
                _config.EnableTrueStretched = true;
                ConfigService.Save(_config);
            }

            if (autoDisableNow)
                _wasValorantRunning = true;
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

        if (_config.AutoCloseAfterSwitch && !skipConfirm)
        {
            if (_config.MinimizeToTrayOnClose)
            {
                UpdateValorantWatcher();
                RefreshSelectedMonitor();
                HideToTray();
                return;
            }

            Close();
            return;
        }

        UpdateValorantWatcher();
        RefreshSelectedMonitor();
    }

    private void RevertTrueStretched()
    {
        if (!_stretchState.IsStretched || _isReverting)
            return;

        _isReverting = true;
        try
        {
            string deviceName = string.IsNullOrWhiteSpace(_stretchState.DeviceName)
                ? (_selectedMonitor?.DeviceName ?? string.Empty)
                : _stretchState.DeviceName;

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

                // Wait for Windows to finish re-enumerating the monitor PnP device before changing resolution.
                Thread.Sleep(600);

                var refreshedMonitors = DisplayService.GetMonitors();
                var matchedMonitor = refreshedMonitors.FirstOrDefault(m =>
                    string.Equals(
                        MonitorDeviceService.ExtractInstanceId(m.DeviceId),
                        _stretchState.PnPInstanceId,
                        StringComparison.OrdinalIgnoreCase));
                if (matchedMonitor is not null)
                    deviceName = matchedMonitor.DeviceName;
            }

            int targetW = _stretchState.OriginalWidth;
            int targetH = _stretchState.OriginalHeight;
            int desiredHz = _stretchState.OriginalRefreshRate;

            if (!string.IsNullOrWhiteSpace(deviceName))
            {
                var supported = DisplayService.GetSupportedModesWithMaxHz(deviceName);
                bool originalMatchesStretched =
                    !string.IsNullOrWhiteSpace(_config.LastStretchedResolution) &&
                    string.Equals($"{targetW}x{targetH}", _config.LastStretchedResolution, StringComparison.OrdinalIgnoreCase);
                bool useAutoMaxHz = false;

                // If Original was missing or captured while already stretched, fall back to the monitor's physical native resolution.
                if (targetW <= 0 || targetH <= 0 || originalMatchesStretched)
                {
                    useAutoMaxHz = true;
                    var (natW, natH) = DisplayService.GetNativeResolution(deviceName, supported);
                    var nativeMode = supported.FirstOrDefault(m => m.Width == natW && m.Height == natH)
                                     ?? supported
                                         .OrderByDescending(m => (long)m.Width * m.Height)
                                         .ThenByDescending(m => m.RefreshRate)
                                         .FirstOrDefault();

                    if (nativeMode is not null)
                    {
                        targetW = nativeMode.Width;
                        targetH = nativeMode.Height;
                        desiredHz = nativeMode.RefreshRate;
                    }
                }
                else if (desiredHz <= 0)
                {
                    useAutoMaxHz = true;
                    var match = supported.FirstOrDefault(m => m.Width == targetW && m.Height == targetH);
                    if (match is not null)
                        desiredHz = match.RefreshRate;
                }

                if (targetW > 0 && targetH > 0 && desiredHz > 0)
                {
                    DisplayChangeResult? lastResult = null;
                    bool verified = false;
                    const int maxAttempts = 5;

                    for (int attempt = 0; attempt < maxAttempts; attempt++)
                    {
                        if (useAutoMaxHz)
                        {
                            var latestMatch = DisplayService.GetSupportedModesWithMaxHz(deviceName)
                                .FirstOrDefault(m => m.Width == targetW && m.Height == targetH);
                            if (latestMatch is not null && latestMatch.RefreshRate > desiredHz)
                                desiredHz = latestMatch.RefreshRate;
                        }

                        int attemptHz = desiredHz;
                        lastResult = DisplayService.ApplyMode(deviceName, targetW, targetH, attemptHz);

                        // Only drop to a lower fallback Hz on the final attempt so slow EDID re-init does not lock the display at 60Hz.
                        if (!lastResult.Success && attempt == maxAttempts - 1)
                        {
                            var fallbackMatch = DisplayService.GetSupportedModesWithMaxHz(deviceName)
                                .FirstOrDefault(m => m.Width == targetW && m.Height == targetH);
                            if (fallbackMatch is not null && fallbackMatch.RefreshRate != attemptHz)
                            {
                                attemptHz = fallbackMatch.RefreshRate;
                                lastResult = DisplayService.ApplyMode(deviceName, targetW, targetH, attemptHz);
                            }
                        }

                        // Let Windows settle and verify PnP re-init did not revert the mode or cap the refresh rate.
                        Thread.Sleep(350);
                        var actual = DisplayService.GetCurrentMode(deviceName);

                        if (useAutoMaxHz)
                        {
                            var afterSleepMatch = DisplayService.GetSupportedModesWithMaxHz(deviceName)
                                .FirstOrDefault(m => m.Width == targetW && m.Height == targetH);
                            if (afterSleepMatch is not null && afterSleepMatch.RefreshRate > desiredHz)
                            {
                                desiredHz = afterSleepMatch.RefreshRate;
                                continue;
                            }
                        }

                        if (actual.Width == targetW &&
                            actual.Height == targetH &&
                            (actual.RefreshRate == attemptHz || attempt == maxAttempts - 1))
                        {
                            verified = true;
                            break;
                        }
                    }

                    if (!verified && lastResult is not null && !lastResult.Success)
                    {
                        MessageBox.Show(
                            lastResult.Message,
                            "WidePeek - Monitor Re-enabled, Restore Warning",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Warning);
                    }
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

            UpdateValorantWatcher(allowAlreadyRunning: false);
            LoadMonitors();
        }
        finally
        {
            _isReverting = false;
        }
    }

    private void ReconcileStretchState()
    {
        if (!_stretchState.IsStretched || string.IsNullOrWhiteSpace(_stretchState.PnPInstanceId))
            return;

        // If the monitor was manually re-enabled in Device Manager, clear the stale stretched state.
        if (!MonitorDeviceService.IsDeviceStarted(_stretchState.PnPInstanceId))
            return;

        _stretchState = new StretchState();
        StateService.Clear();

        if (_config.EnableTrueStretched)
        {
            _config.EnableTrueStretched = false;
            ConfigService.Save(_config);
        }
    }

    private void UpdateValorantWatcher(bool allowAlreadyRunning = true, bool forceRecheckRunning = false)
    {
        bool watchExit = _config.AutoRevertOnValorantExit && _stretchState.IsStretched;
        bool watchDisable = _config.AutoDisableMonitorOnValorantLaunch && !_stretchState.IsStretched;
        bool watchLaunch = _autoApplyValorantCheckBox?.Visible == true &&
                           _config.AutoApplyOnValorantLaunch &&
                           !_stretchState.IsStretched &&
                           !string.IsNullOrWhiteSpace(_config.LastStretchedResolution);

        if (watchExit || watchDisable || watchLaunch)
        {
            _valorantTimer.Interval = 3000;
            if (!_valorantTimer.Enabled)
            {
                _wasValorantRunning = (allowAlreadyRunning && watchDisable) ? false : IsValorantRunning();
                _notifiedValorantStillRunning = false;
                _valorantTimer.Start();
            }
            else if (!allowAlreadyRunning)
            {
                _wasValorantRunning = IsValorantRunning();
                _notifiedValorantStillRunning = false;
            }
            else if (forceRecheckRunning && watchDisable)
            {
                _wasValorantRunning = false;
                _notifiedValorantStillRunning = false;
            }
        }
        else
        {
            _valorantTimer.Stop();
            _wasValorantRunning = false;
            _notifiedValorantStillRunning = false;
        }
        UpdateAutoNoteStyle();
    }

    private void OnValorantTimerTick(object? sender, EventArgs e)
    {
        bool isRunning = IsValorantRunning();

        if (!_wasValorantRunning && isRunning)
        {
            _wasValorantRunning = true;
            _notifiedValorantStillRunning = false;

            if (_config.AutoDisableMonitorOnValorantLaunch && !_stretchState.IsStretched)
            {
                if (_monitors.Count == 0)
                    _monitors = DisplayService.GetMonitors();

                var targetMonitor = _selectedMonitor ?? _monitors.FirstOrDefault(m => m.IsPrimary);
                bool silentErrors = !Visible || WindowState == FormWindowState.Minimized;
                if (targetMonitor is not null && TryEnableTrueStretched(targetMonitor, silentErrors))
                {
                    _suppressTrueStretchedEvent = true;
                    _trueStretchedCheckBox.Checked = true;
                    _suppressTrueStretchedEvent = false;
                    _config.EnableTrueStretched = true;
                    ConfigService.Save(_config);
                    UpdateValorantWatcher();
                    RefreshSelectedMonitor();

                    if (_config.ShowNotifications)
                    {
                        _notifyIcon.ShowBalloonTip(
                            2500,
                            "WidePeek",
                            $"Valorant launched — disabled {targetMonitor.DisplayName}.",
                            ToolTipIcon.Info);
                    }
                }
            }

            if (_autoApplyValorantCheckBox?.Visible == true &&
                _config.AutoApplyOnValorantLaunch &&
                !_stretchState.IsStretched &&
                _selectedMonitor is not null &&
                !string.IsNullOrWhiteSpace(_config.LastStretchedResolution) &&
                _supportedByKey.TryGetValue(_config.LastStretchedResolution, out var maxTargetMode))
            {
                var targetMode = ResolvePreferredMode(_selectedMonitor.DeviceName, maxTargetMode);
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
            UpdateAutoNoteStyle();
            return;
        }

        if (_wasValorantRunning && isRunning && _stretchState.IsStretched && _config.AutoRevertOnValorantExit && !_notifiedValorantStillRunning)
        {
            _notifiedValorantStillRunning = true;
            UpdateAutoNoteStyle();
        }

        if (_wasValorantRunning && !isRunning)
        {
            _wasValorantRunning = false;
            _notifiedValorantStillRunning = false;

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
            UpdateAutoNoteStyle();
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

        using var dialog = new AddPresetDialog(
            _selectedMonitor.DisplayName,
            _supportedModes,
            PinnedPresets,
            _selectedNativeResolution);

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

            foreach (var preset in GetOrderedPinnedPresets())
            {
                AddTrayPresetItem($"{preset.Width}x{preset.Height}", preset.IsNative, current, addedKeys);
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
        if (_selectedMonitor is null || !_supportedByKey.TryGetValue(key, out var maxMode) || !addedKeys.Add(key))
            return;

        var mode = ResolvePreferredMode(_selectedMonitor.DeviceName, maxMode);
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
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        BringToFront();
        Activate();
        LoadMonitors();
    }

    protected override void WndProc(ref Message m)
    {
        if (Program.ShowExistingInstanceMessage != 0 && m.Msg == Program.ShowExistingInstanceMessage)
        {
            RestoreFromTray();
            return;
        }

        base.WndProc(ref m);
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

    private void UpdateAutoNoteStyle()
    {
        if (_autoModeNoteLabel is null)
            return;

        if (_stretchState.IsStretched && _config.AutoRevertOnValorantExit && _wasValorantRunning)
        {
            _autoModeNoteLabel.Text = "Valorant is still running in background — auto-revert paused until it exits.";
            _autoModeNoteLabel.ForeColor = StretchedStatusColor;
            return;
        }

        _autoModeNoteLabel.Text = "Note: Auto options only work while WidePeek is open or in tray (exiting stops them).";
        bool hasAutoValorant = _config.AutoDisableMonitorOnValorantLaunch || _config.AutoRevertOnValorantExit;
        bool warnWillExit = hasAutoValorant && !_config.MinimizeToTrayOnClose;
        _autoModeNoteLabel.ForeColor = warnWillExit ? StretchedStatusColor : TextMuted;
    }

    private void HideToTray()
    {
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
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !_allowExit && _config.MinimizeToTrayOnClose)
        {
            e.Cancel = true;
            HideToTray();
            return;
        }

        if (_stretchState.IsStretched && _config.AutoRevertOnValorantExit)
        {
            if (IsValorantRunning())
            {
                if (e.CloseReason == CloseReason.UserClosing)
                {
                    MessageBox.Show(
                        "Valorant is still running in the background — skipping auto-revert.\nTrue Stretched will stay active until you revert or exit Valorant.",
                        "WidePeek - Valorant Still Running",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            else
            {
                RevertTrueStretched();
            }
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
        _extractedTrayIcon?.Dispose();
        _trayMenu.Dispose();
        _toolTip.Dispose();
        ClearPresetsPanel();
        _groupTitleFont.Dispose();
        _presetFontRegular.Dispose();
        _presetFontBold.Dispose();
        _presetFontUnsupported.Dispose();
        base.OnFormClosed(e);
    }
}
