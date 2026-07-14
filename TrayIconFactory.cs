namespace ScreenShade;

internal static class TrayIconFactory
{
    private const string IconResourceName = "ScreenShade.AppIcon.ico";

    public static Icon Create()
    {
        using var stream = typeof(TrayIconFactory).Assembly.GetManifestResourceStream(IconResourceName)
            ?? throw new InvalidOperationException($"Embedded icon '{IconResourceName}' was not found.");
        using var icon = new Icon(stream, SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
