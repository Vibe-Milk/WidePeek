using WidePeek.Models;

namespace WidePeek.Forms;

public sealed class AddPresetDialog : Form
{
    private static readonly Color BgColor = Color.FromArgb(24, 24, 30);
    private static readonly Color SurfaceColor = Color.FromArgb(34, 34, 42);
    private static readonly Color TextPrimary = Color.FromArgb(238, 238, 245);
    private static readonly Color TextMuted = Color.FromArgb(150, 154, 170);
    private static readonly Color AccentColor = Color.FromArgb(88, 166, 255);
    private static readonly Color DangerColor = Color.FromArgb(220, 88, 88);

    private readonly IReadOnlyList<DisplayModeInfo> _allModes;
    private readonly HashSet<string> _builtInKeys;
    private readonly List<CustomPresetItem> _customPresets;
    private readonly TextBox _searchBox;
    private readonly ListView _listView;
    private readonly Button _actionButton;
    private readonly Label _hintLabel;

    public bool Changed { get; private set; }

    public AddPresetDialog(
        string monitorName,
        IReadOnlyList<DisplayModeInfo> supportedModes,
        IEnumerable<string> builtInKeys,
        List<CustomPresetItem> customPresets)
    {
        _allModes = supportedModes;
        _builtInKeys = new HashSet<string>(builtInKeys, StringComparer.OrdinalIgnoreCase);
        _customPresets = customPresets;

        Text = "Tự ghim thêm độ phân giải";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 440);
        BackColor = BgColor;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5f);

        var header = new Label
        {
            Text = $"Màn hình: {monitorName}",
            Location = new Point(16, 14),
            Size = new Size(388, 22),
            ForeColor = TextMuted,
            AutoEllipsis = true
        };

        _searchBox = new TextBox
        {
            Location = new Point(16, 42),
            Size = new Size(388, 28),
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Tìm độ phân giải (vd: 2560, 1440, 1280)..."
        };
        _searchBox.TextChanged += (_, _) => PopulateList();

        _listView = new ListView
        {
            Location = new Point(16, 78),
            Size = new Size(388, 280),
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HideSelection = false,
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        _listView.Columns.Add("Độ phân giải", 170);
        _listView.Columns.Add("Max Hz", 85);
        _listView.Columns.Add("Trạng thái", 110);
        _listView.SelectedIndexChanged += (_, _) => UpdateActionButton();
        _listView.DoubleClick += (_, _) => PerformAction();

        _hintLabel = new Label
        {
            Text = "Chọn một độ phân giải để ghim hoặc bỏ ghim khỏi màn hình chính.",
            Location = new Point(16, 366),
            Size = new Size(388, 20),
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5f)
        };

        _actionButton = new Button
        {
            Text = "Ghim thêm",
            Location = new Point(182, 394),
            Size = new Size(128, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentColor,
            ForeColor = Color.FromArgb(14, 18, 26),
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Enabled = false
        };
        _actionButton.FlatAppearance.BorderSize = 0;
        _actionButton.Click += (_, _) => PerformAction();

        var closeButton = new Button
        {
            Text = "Đóng",
            Location = new Point(318, 394),
            Size = new Size(86, 32),
            FlatStyle = FlatStyle.Flat,
            BackColor = SurfaceColor,
            ForeColor = TextPrimary,
            Cursor = Cursors.Hand,
            DialogResult = DialogResult.OK
        };
        closeButton.FlatAppearance.BorderColor = Color.FromArgb(62, 66, 80);

        Controls.AddRange([header, _searchBox, _listView, _hintLabel, _actionButton, closeButton]);
        AcceptButton = _actionButton;
        CancelButton = closeButton;

        PopulateList();
    }

    private void PopulateList()
    {
        string filter = _searchBox.Text.Trim();
        _listView.BeginUpdate();
        _listView.Items.Clear();

        foreach (var mode in _allModes)
        {
            if (!string.IsNullOrEmpty(filter) &&
                !mode.ResolutionKey.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool isBuiltIn = _builtInKeys.Contains(mode.ResolutionKey);
            bool isCustom = _customPresets.Any(p => p.Width == mode.Width && p.Height == mode.Height);

            string status = isBuiltIn ? "Có sẵn" : isCustom ? "Đã ghim" : "";
            var item = new ListViewItem(mode.ResolutionKey)
            {
                Tag = mode
            };
            item.SubItems.Add($"{mode.RefreshRate}Hz");
            item.SubItems.Add(status);

            if (isBuiltIn)
                item.ForeColor = TextMuted;
            else if (isCustom)
                item.ForeColor = AccentColor;

            _listView.Items.Add(item);
        }

        _listView.EndUpdate();
        UpdateActionButton();
    }

    private void UpdateActionButton()
    {
        if (_listView.SelectedItems.Count == 0)
        {
            _actionButton.Enabled = false;
            _actionButton.Text = "Ghim thêm";
            _actionButton.BackColor = Color.FromArgb(55, 60, 72);
            _actionButton.ForeColor = TextMuted;
            return;
        }

        var mode = (DisplayModeInfo)_listView.SelectedItems[0].Tag!;
        if (_builtInKeys.Contains(mode.ResolutionKey))
        {
            _actionButton.Enabled = false;
            _actionButton.Text = "Đã có sẵn";
            _actionButton.BackColor = Color.FromArgb(55, 60, 72);
            _actionButton.ForeColor = TextMuted;
            _hintLabel.Text = $"{mode.ResolutionKey} đã nằm trong danh sách preset mặc định.";
            return;
        }

        bool isCustom = _customPresets.Any(p => p.Width == mode.Width && p.Height == mode.Height);
        _actionButton.Enabled = true;
        if (isCustom)
        {
            _actionButton.Text = "Bỏ ghim";
            _actionButton.BackColor = DangerColor;
            _actionButton.ForeColor = Color.White;
            _hintLabel.Text = $"Nhấn \"Bỏ ghim\" để xoá {mode.ResolutionKey} khỏi màn hình chính.";
        }
        else
        {
            _actionButton.Text = "Ghim thêm";
            _actionButton.BackColor = AccentColor;
            _actionButton.ForeColor = Color.FromArgb(14, 18, 26);
            _hintLabel.Text = $"Sẽ ghim {mode.DisplayLabel} vào màn hình chính.";
        }
    }

    private void PerformAction()
    {
        if (_listView.SelectedItems.Count == 0)
            return;

        var mode = (DisplayModeInfo)_listView.SelectedItems[0].Tag!;
        if (_builtInKeys.Contains(mode.ResolutionKey))
            return;

        var existing = _customPresets.FirstOrDefault(p => p.Width == mode.Width && p.Height == mode.Height);
        if (existing is not null)
        {
            _customPresets.Remove(existing);
        }
        else
        {
            _customPresets.Add(new CustomPresetItem { Width = mode.Width, Height = mode.Height });
        }

        Changed = true;
        PopulateList();
    }
}
