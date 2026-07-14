using System.Drawing.Drawing2D;

namespace ScreenShade;

internal sealed class ControlPopupForm : Form
{
    private readonly Label _valueLabel;
    private readonly TrackBar _shadeSlider;
    private readonly CheckBox _enabledCheckBox;
    private readonly CheckBox _startupCheckBox;
    private bool _isSynchronizing;
    private DateTime _preventAutoHideUntilUtc;

    public event EventHandler<int>? ShadePercentChanged;
    public event EventHandler<bool>? OverlayEnabledChanged;
    public event EventHandler<bool>? StartupChanged;
    public event EventHandler? ExitRequested;

    public ControlPopupForm()
    {
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(32, 34, 39);
        ClientSize = new Size(340, 214);
        FormBorderStyle = FormBorderStyle.None;
        KeyPreview = true;
        MaximizeBox = false;
        MinimizeBox = false;
        Padding = new Padding(18, 14, 18, 12);
        ShowIcon = false;
#if DEBUG
        ShowInTaskbar = true;
#else
        ShowInTaskbar = false;
#endif
        StartPosition = FormStartPosition.Manual;
        Text = "屏幕遮罩";
        TopMost = true;

        var titleLabel = new Label
        {
            AutoSize = true,
            Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(18, 15),
            Text = "屏幕遮罩"
        };

        _valueLabel = new Label
        {
            AutoSize = false,
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold),
            ForeColor = Color.FromArgb(132, 170, 245),
            Location = new Point(235, 17),
            Size = new Size(86, 24),
            TextAlign = ContentAlignment.MiddleRight
        };

        _shadeSlider = new TrackBar
        {
            AutoSize = false,
            LargeChange = 10,
            Location = new Point(13, 52),
            Maximum = AppSettings.MaximumShadePercent,
            Minimum = AppSettings.MinimumShadePercent,
            SmallChange = 1,
            Size = new Size(314, 39),
            TabIndex = 0,
            TickFrequency = 10,
            TickStyle = TickStyle.None
        };
        _shadeSlider.ValueChanged += ShadeSliderOnValueChanged;

        var transparentLabel = new Label
        {
            AutoSize = true,
            Font = new Font("Microsoft YaHei UI", 8F),
            ForeColor = Color.FromArgb(165, 168, 175),
            Location = new Point(19, 87),
            Text = "0% 透明"
        };

        var darkLabel = new Label
        {
            AutoSize = true,
            Font = new Font("Microsoft YaHei UI", 8F),
            ForeColor = Color.FromArgb(165, 168, 175),
            Location = new Point(261, 87),
            Text = "90% 最暗"
        };

        _enabledCheckBox = CreateCheckBox("启用遮罩", new Point(19, 117));
        _enabledCheckBox.CheckedChanged += (_, _) =>
        {
            if (!_isSynchronizing)
            {
                OverlayEnabledChanged?.Invoke(this, _enabledCheckBox.Checked);
            }
        };

        _startupCheckBox = CreateCheckBox("随 Windows 启动", new Point(155, 117));
        _startupCheckBox.CheckedChanged += StartupCheckBoxOnCheckedChanged;

        var hintLabel = new Label
        {
            AutoSize = false,
            Font = new Font("Microsoft YaHei UI", 8F),
            ForeColor = Color.FromArgb(145, 148, 155),
            Location = new Point(19, 162),
            Size = new Size(228, 33),
            Text = "遮罩不改变背光功耗，仅降低画面亮度。",
            TextAlign = ContentAlignment.MiddleLeft
        };

        var exitButton = new Button
        {
            BackColor = Color.FromArgb(52, 55, 62),
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft YaHei UI", 8.5F),
            ForeColor = Color.FromArgb(225, 226, 230),
            Location = new Point(264, 164),
            Size = new Size(57, 29),
            TabIndex = 3,
            Text = "退出",
            UseVisualStyleBackColor = false
        };
        exitButton.FlatAppearance.BorderColor = Color.FromArgb(72, 75, 82);
        exitButton.Click += (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty);

        Controls.AddRange([
            titleLabel,
            _valueLabel,
            _shadeSlider,
            transparentLabel,
            darkLabel,
            _enabledCheckBox,
            _startupCheckBox,
            hintLabel,
            exitButton
        ]);

        Deactivate += (_, _) =>
        {
            if (DateTime.UtcNow >= _preventAutoHideUntilUtc)
            {
                Hide();
            }
        };
        KeyDown += (_, eventArgs) =>
        {
            if (eventArgs.KeyCode == Keys.Escape)
            {
                Hide();
            }
        };
        Resize += (_, _) => ApplyRoundedCorners();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int csDropShadow = 0x00020000;
            var parameters = base.CreateParams;
            parameters.ClassStyle |= csDropShadow;
            return parameters;
        }
    }

    public void Synchronize(AppSettings settings, bool startupEnabled)
    {
        _isSynchronizing = true;
        try
        {
            _shadeSlider.Value = Math.Clamp(
                settings.ShadePercent,
                AppSettings.MinimumShadePercent,
                AppSettings.MaximumShadePercent);
            _enabledCheckBox.Checked = settings.IsEnabled;
            _startupCheckBox.Checked = startupEnabled;
            UpdateValueLabel();
        }
        finally
        {
            _isSynchronizing = false;
        }
    }

    public void ShowNear(Point anchor, bool isOnboarding = false)
    {
        if (isOnboarding)
        {
#if DEBUG
            _preventAutoHideUntilUtc = DateTime.UtcNow.AddMinutes(5);
#else
            _preventAutoHideUntilUtc = DateTime.UtcNow.AddSeconds(3);
#endif
        }

        var workingArea = Screen.FromPoint(anchor).WorkingArea;
        var x = Math.Clamp(anchor.X - Width / 2, workingArea.Left + 8, workingArea.Right - Width - 8);
        var y = anchor.Y - Height - 12;

        if (y < workingArea.Top + 8)
        {
            y = anchor.Y + 12;
        }

        y = Math.Clamp(y, workingArea.Top + 8, workingArea.Bottom - Height - 8);
        Location = new Point(x, y);

        if (!Visible)
        {
            Show();
        }

        Activate();
        BringToFront();
        _shadeSlider.Focus();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyRoundedCorners();
    }

    private static CheckBox CreateCheckBox(string text, Point location)
    {
        return new CheckBox
        {
            AutoSize = true,
            Cursor = Cursors.Hand,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft YaHei UI", 9F),
            ForeColor = Color.FromArgb(225, 226, 230),
            Location = location,
            Text = text,
            UseVisualStyleBackColor = false
        };
    }

    private void ShadeSliderOnValueChanged(object? sender, EventArgs eventArgs)
    {
        UpdateValueLabel();
        if (!_isSynchronizing)
        {
            ShadePercentChanged?.Invoke(this, _shadeSlider.Value);
        }
    }

    private void StartupCheckBoxOnCheckedChanged(object? sender, EventArgs eventArgs)
    {
        if (!_isSynchronizing)
        {
            StartupChanged?.Invoke(this, _startupCheckBox.Checked);
        }
    }

    private void UpdateValueLabel()
    {
        _valueLabel.Text = $"强度 {_shadeSlider.Value}%";
    }

    private void ApplyRoundedCorners()
    {
        const int radius = 12;
        using var path = new GraphicsPath();
        path.AddArc(0, 0, radius * 2, radius * 2, 180, 90);
        path.AddArc(Width - radius * 2, 0, radius * 2, radius * 2, 270, 90);
        path.AddArc(Width - radius * 2, Height - radius * 2, radius * 2, radius * 2, 0, 90);
        path.AddArc(0, Height - radius * 2, radius * 2, radius * 2, 90, 90);
        path.CloseFigure();

        Region?.Dispose();
        Region = new Region(path);
    }
}
