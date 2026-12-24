namespace WhaleFocus.Services;

/// <summary>Small user-preference record persisted between launches.</summary>
public sealed class AppSettings
{
    public double? Left { get; set; }
    public double? Top { get; set; }
    public bool Muted { get; set; }
    public bool Topmost { get; set; } = true;
    public bool TrayHintShown { get; set; }
    public int EyeMinutes { get; set; } = 20;
    public int SedentaryMinutes { get; set; } = 40;
    public int HydrationMinutes { get; set; } = 50;
    public int RestMinutes { get; set; } = 1;
    public int Volume { get; set; } = 80;
}
