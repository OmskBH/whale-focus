namespace WhaleFocus.Core;

/// <summary>Events produced while advancing the timer clock by one delta.</summary>
public sealed record TimerTickResult(IReadOnlyList<ReminderKind> Triggered, bool RestEnded)
{
    public static TimerTickResult Empty { get; } = new(Array.Empty<ReminderKind>(), false);

    public bool HasReminder => Triggered.Count > 0;
}
