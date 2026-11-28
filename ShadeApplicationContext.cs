using Microsoft.Win32;

namespace ScreenShade;

internal sealed class ShadeApplicationContext : ApplicationContext
{
    private readonly AppSettings _settings;
    private readonly List<OverlayForm> _overlays = [];
    private readonly NotifyIcon _trayIcon;
    private readonly Icon _applicationIcon;
    private readonly ControlPopupForm _popup;
    private readonly ContextMenuStrip _contextMenu;
    private readonly ToolStripMenuItem _enabledMenuItem;
    private readonly ToolStripMenuItem _startupMenuItem;
    private readonly System.Windows.Forms.Timer _saveTimer;
    private readonly System.Windows.Forms.Timer _topmostTimer;
    private readonly Control _uiDispatcher;
    private bool _isExiting;
    private bool _isShowingDialog;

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

        _contextMenu = new ContextMenuStrip();
        _contextMenu.Items.AddRange([
            openMenuItem,
            new ToolStripSeparator(),
            _enabledMenuItem,
            _startupMenuItem,
            new ToolStripSeparator(),
            exitMenuItem
        ]);

        _trayIcon = new NotifyIcon
        {
            ContextMenuStrip = _contextMenu,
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

        // 周期性把遮罩重新提到 TOPMOST。任务栏、开始菜单、输入法候选窗以及
        // 部分程序弹窗（如 Chrome 书签溢出窗）在被唤起时会重新置顶，从而盖住
        // 遮罩。遮罩只在 OnShown 里置顶过一次，之后便不再提升，因此这些区域
        // 看起来"没生效"。这里定期重提，且因遮罩不抢焦点/不拦截鼠标，重提对
        // 用户透明。定时器何时运行由 UpdateTopmostTimer 决定。
        _topmostTimer = new System.Windows.Forms.Timer { Interval = 150 };
        _topmostTimer.Tick += (_, _) => ReapplyTopmost();

        SystemEvents.DisplaySettingsChanged += SystemEventsOnDisplaySettingsChanged;
        SystemEvents.SessionSwitch += SystemEventsOnSessionSwitch;

        RecreateOverlays();
        UpdateTopmostTimer();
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

        UpdateTopmostTimer();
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

        UpdateTopmostTimer();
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

            // 提示框显示期间暂停重新置顶，避免遮罩把提示框盖住。
            _isShowingDialog = true;
            UpdateTopmostTimer();
            try
            {
                MessageBox.Show(
                    $"无法修改开机启动设置：\n\n{errorMessage}",
                    "屏幕遮罩",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            finally
            {
                _isShowingDialog = false;
                UpdateTopmostTimer();
            }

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

        // 新遮罩显示在最上层，会盖住正在显示的面板或右键菜单，立即恢复层级。
        ReapplyTopmost();
    }

    private void UpdateTopmostTimer()
    {
        if (_isExiting)
        {
            return;
        }

        // 遮罩暂停或强度为 0 时完全透明，没有必要每 150ms 唤醒一次去调整层级。
        var shouldRun = !_isShowingDialog
            && _settings.IsEnabled
            && _settings.ShadePercent > 0;

        if (_topmostTimer.Enabled == shouldRun)
        {
            return;
        }

        _topmostTimer.Enabled = shouldRun;
        if (shouldRun)
        {
            // 暂停期间别的窗口可能已经盖到遮罩上面，恢复时立即重新置顶一次。
            ReapplyTopmost();
        }
    }

    private void ReapplyTopmost()
    {
        // 从上到下依次是：托盘右键菜单、控制面板、各个遮罩。本程序自己的界面
        // 必须始终在遮罩之上，否则会被遮罩压暗，高强度时几乎看不见。
        var handlesTopToBottom = new List<IntPtr>(_overlays.Count + 2);
        AddIfShown(handlesTopToBottom, _contextMenu);
        AddIfShown(handlesTopToBottom, _popup);
        foreach (var overlay in _overlays)
        {
            AddIfShown(handlesTopToBottom, overlay);
        }

        NativeMethods.StackTopmostWithoutActivation(handlesTopToBottom);
    }

    private static void AddIfShown(List<IntPtr> handles, Control window)
    {
        if (!window.IsDisposed && window.IsHandleCreated && window.Visible)
        {
            handles.Add(window.Handle);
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

        _topmostTimer.Stop();
        _topmostTimer.Dispose();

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
