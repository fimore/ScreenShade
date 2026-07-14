namespace ScreenShade;

internal sealed class OverlayForm : Form
{
    public OverlayForm(Screen screen)
    {
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.Black;
        Bounds = screen.Bounds;
        ControlBox = false;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = $"ScreenShadeOverlay-{screen.DeviceName}";
        ShowIcon = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Text = string.Empty;
        TopMost = true;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NativeMethods.WsExTransparent
                | NativeMethods.WsExToolWindow
                | NativeMethods.WsExNoActivate;
            return parameters;
        }
    }

    public void SetShade(int percent, bool isEnabled)
    {
        var normalizedPercent = Math.Clamp(
            percent,
            AppSettings.MinimumShadePercent,
            AppSettings.MaximumShadePercent);

        Opacity = isEnabled ? normalizedPercent / 100d : 0d;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        NativeMethods.MakeTopmostWithoutActivation(Handle);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == NativeMethods.WmNcHitTest)
        {
            message.Result = new IntPtr(NativeMethods.HtTransparent);
            return;
        }

        base.WndProc(ref message);
    }
}
