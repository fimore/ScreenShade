using Microsoft.Win32;

namespace ScreenShade;

internal sealed class ShadeApplicationContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly List<OverlayForm> _overlays = [];
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _applicationIcon;
    private readonly ControlPopupForm _popup;
    private readonly ToolStripMenuItem _enabledMenuItem;
    private readonly ToolStripMenuItem _startupMenuItem;
    private readonly System.Windows.Forms.Timer _saveTimer;
    private readonly Control _uiDispatcher;
    private bool _isExiting;

    public ShadeApplicationContext()
    {
        _settings = SettingsStore.Load();
        _applicationIcon = TrayIconFactory.Create();
        _uiDispatcher = new Control();
        _ = _uiDispatcher.Handle;

        _popup = new ControlPopupForm();
        _popup.ShadePercentChanged += (_, percent) => SetShadePercent(percent);
        _popup.OverlayEnabledChanged += (_, enabled) => SetEnabled(enabled);
        _popup.StartupChanged += (_, enabled) => SetStartupEnabled(enabled);
        _popup.ExitRequested += (_, _) => ExitApplication();

        var openMenuItem = new ToolStripMenuItem("调整遮罩强度");
        openMenuItem.Font = new Font(openMenuItem.Font, FontStyle.Bold);
        openMenuItem.Click += (_, _) => ShowPopup();

        _enabledMenuItem = new ToolStripMenuItem("启用遮罩")
        {
            CheckOnClick = true,
            Checked = _settings.IsEnabled
        };
        _enabledMenuItem.CheckedChanged += (_, _) => SetEnabled(_enabledMenuItem.Checked);

        _startupMenuItem = new ToolStripMenuItem("随 Windows 启动")
        {
            CheckOnClick = true,
            Checked = StartupManager.IsEnabled
        };
        _startupMenuItem.CheckedChanged += (_, _) => SetStartupEnabled(_startupMenuItem.Checked);

        var exitMenuItem = new ToolStripMenuItem("退出");
        exitMenuItem.Click += (_, _) => ExitApplication();

        var contextMenu = new ContextMenuStrip();
        contextMenu.Items.AddRange([
            openMenuItem,
            new ToolStripSeparator(),
            _enabledMenuItem,
            _startupMenuItem,
            new ToolStripSeparator(),
            exitMenuItem
        ]);

        _trayIcon = new NotifyIcon
        {
            ContextMenuStrip = contextMenu,
            Icon = _applicationIcon,
            Text = BuildTrayText(),
            Visible = true
        };
        _trayIcon.MouseClick += TrayIconOnMouseClick;
        _trayIcon.DoubleClick += (_, _) => ShowPopup();

        _saveTimer = new System.Windows.Forms.Timer { Interval = 350 };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SettingsStore.Save(_settings);
        };

        SystemEvents.DisplaySettingsChanged += SystemEventsOnDisplaySettingsChanged;
        SystemEvents.SessionSwitch += SystemEventsOnSessionSwitch;

        RecreateOverlays();
        _popup.Synchronize(_settings, StartupManager.IsEnabled);

#if DEBUG
        _uiDispatcher.BeginInvoke(() => ShowPopup(isOnboarding: true));
#else
        if (_settings.OnboardingVersion < 1)
        {
            _settings.OnboardingVersion = 1;
            SettingsStore.Save(_settings);
            _uiDispatcher.BeginInvoke(() => ShowPopup(isOnboarding: true));
        }
#endif

        if (!_settings.HasShownWelcome)
        {
            _settings.HasShownWelcome = true;
            SettingsStore.Save(_settings);
            _trayIcon.BalloonTipTitle = "屏幕遮罩正在运行";
            _trayIcon.BalloonTipText = "点击托盘图标即可调整遮罩强度。";
            _trayIcon.ShowBalloonTip(4000);
        }
    }

    private void TrayIconOnMouseClick(object? sender, MouseEventArgs eventArgs)
    {
        if (eventArgs.Button == MouseButtons.Left)
        {
            ShowPopup();
        }
    }

    private void ShowPopup(bool isOnboarding = false)
    {
        _popup.Synchronize(_settings, StartupManager.IsEnabled);
        _popup.ShowNear(Cursor.Position, isOnboarding);
    }

    private void SetShadePercent(int percent)
    {
        _settings.ShadePercent = Math.Clamp(
            percent,
            AppSettings.MinimumShadePercent,
            AppSettings.MaximumShadePercent);

        foreach (var overlay in _overlays)
        {
            overlay.SetShade(_settings.ShadePercent, _settings.IsEnabled);
        }

        UpdateTrayState();
        ScheduleSettingsSave();
    }

    private void SetEnabled(bool enabled)
    {
        if (_settings.IsEnabled == enabled)
        {
            return;
        }

        _settings.IsEnabled = enabled;

        foreach (var overlay in _overlays)
        {
            overlay.SetShade(_settings.ShadePercent, _settings.IsEnabled);
        }

        _enabledMenuItem.Checked = enabled;
        _popup.Synchronize(_settings, StartupManager.IsEnabled);
        UpdateTrayState();
        ScheduleSettingsSave();
    }

    private void SetStartupEnabled(bool enabled)
    {
        if (StartupManager.IsEnabled == enabled)
        {
            return;
        }

        if (!StartupManager.TrySetEnabled(enabled, out var errorMessage))
        {
            _popup.Synchronize(_settings, StartupManager.IsEnabled);
            _startupMenuItem.Checked = StartupManager.IsEnabled;
            MessageBox.Show(
                $"无法修改开机启动设置：\n\n{errorMessage}",
                "屏幕遮罩",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _startupMenuItem.Checked = enabled;
        _popup.Synchronize(_settings, enabled);
    }

    private void RecreateOverlays()
    {
        foreach (var overlay in _overlays)
        {
            overlay.Close();
            overlay.Dispose();
        }

        _overlays.Clear();

        foreach (var screen in Screen.AllScreens)
        {
            var overlay = new OverlayForm(screen);
            overlay.SetShade(_settings.ShadePercent, _settings.IsEnabled);
            overlay.Show();
            _overlays.Add(overlay);
        }

        if (_popup.Visible)
        {
            _popup.BringToFront();
        }
    }

    private void SystemEventsOnDisplaySettingsChanged(object? sender, EventArgs eventArgs)
    {
        if (!_isExiting)
        {
            RunOnUiThread(RecreateOverlays);
        }
    }

    private void SystemEventsOnSessionSwitch(object sender, SessionSwitchEventArgs eventArgs)
    {
        if (!_isExiting && eventArgs.Reason == SessionSwitchReason.SessionUnlock)
        {
            RunOnUiThread(RecreateOverlays);
        }
    }

    private void RunOnUiThread(Action action)
    {
        if (_uiDispatcher.IsDisposed || _uiDispatcher.Disposing)
        {
            return;
        }

        if (_uiDispatcher.InvokeRequired)
        {
            _uiDispatcher.BeginInvoke(action);
        }
        else
        {
            action();
        }
    }

    private void ScheduleSettingsSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void UpdateTrayState()
    {
        _trayIcon.Text = BuildTrayText();
        _enabledMenuItem.Checked = _settings.IsEnabled;
    }

    private string BuildTrayText()
    {
        return _settings.IsEnabled
            ? $"屏幕遮罩 · 强度 {_settings.ShadePercent}%"
            : "屏幕遮罩 · 已暂停";
    }

    private void ExitApplication()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        SettingsStore.Save(_settings);
        ExitThread();
    }

    protected override void ExitThreadCore()
    {
        _isExiting = true;
        SystemEvents.DisplaySettingsChanged -= SystemEventsOnDisplaySettingsChanged;
        SystemEvents.SessionSwitch -= SystemEventsOnSessionSwitch;

        _saveTimer.Stop();
        _saveTimer.Dispose();

        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _applicationIcon.Dispose();

        _popup.Close();
        _popup.Dispose();

        _uiDispatcher.Dispose();

        foreach (var overlay in _overlays)
        {
            overlay.Close();
            overlay.Dispose();
        }
        _overlays.Clear();

        base.ExitThreadCore();
    }
}
