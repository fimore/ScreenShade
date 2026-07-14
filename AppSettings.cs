namespace ScreenShade;

internal sealed class AppSettings
{
    public const int MinimumShadePercent = 0;
    public const int MaximumShadePercent = 90;
    public const int DefaultShadePercent = 35;

    public int ShadePercent { get; set; } = DefaultShadePercent;

    public bool IsEnabled { get; set; } = true;

    public bool HasShownWelcome { get; set; }

    public int OnboardingVersion { get; set; }

    public void Normalize()
    {
        ShadePercent = Math.Clamp(ShadePercent, MinimumShadePercent, MaximumShadePercent);
    }
}
