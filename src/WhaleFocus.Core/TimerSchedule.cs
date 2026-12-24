namespace WhaleFocus.Core;

/// <summary>All configurable durations for the wellness cycle.</summary>
public sealed record TimerSchedule(
    TimeSpan EyeCareInterval,
    TimeSpan SedentaryInterval,
    TimeSpan HydrationInterval,
    TimeSpan RestDuration)
{
    /// <summary>Production schedule: 20 / 40 / 50 minutes, with a one-minute pause after each reminder.</summary>
    public static TimerSchedule Default { get; } = new(
        TimeSpan.FromMinutes(20),
        TimeSpan.FromMinutes(40),
        TimeSpan.FromMinutes(50),
        TimeSpan.FromMinutes(1));

    /// <summary>Short schedule used by <c>--demo</c> so the reminder experience can be previewed quickly.</summary>
    public static TimerSchedule Demo { get; } = new(
        TimeSpan.FromSeconds(12),
        TimeSpan.FromSeconds(24),
        TimeSpan.FromSeconds(36),
        TimeSpan.FromSeconds(6));

    public TimerSchedule Validate()
    {
        if (EyeCareInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(EyeCareInterval), "护眼提醒间隔必须大于 0。");
        if (SedentaryInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(SedentaryInterval), "久坐提醒间隔必须大于 0。");
        if (HydrationInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(HydrationInterval), "喝水提醒间隔必须大于 0。");
        if (RestDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(RestDuration), "提醒后的休息时长必须大于 0。");
        return this;
    }

    public TimeSpan IntervalFor(ReminderKind kind) => kind switch
    {
        ReminderKind.EyeCare => EyeCareInterval,
        ReminderKind.Sedentary => SedentaryInterval,
        ReminderKind.Hydration => HydrationInterval,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
