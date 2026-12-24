namespace WhaleFocus.Core;

/// <summary>
/// Deterministic timer state machine. The UI feeds it elapsed time deltas and reacts to the
/// returned events. A reminder fires when its countdown reaches zero; all three countdowns
/// and the focused-time counter then pause for <see cref="TimerSchedule.RestDuration"/> before
/// resuming automatically. Time spent resting is not counted as focus time.
/// </summary>
public sealed class TimerEngine
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(1);
    private static readonly ReminderKind[] KindOrder =
    [
        ReminderKind.EyeCare,
        ReminderKind.Sedentary,
        ReminderKind.Hydration,
    ];

    private ReminderKind[] _activeReminders = Array.Empty<ReminderKind>();

    public TimerEngine(TimerSchedule schedule)
    {
        Schedule = (schedule ?? throw new ArgumentNullException(nameof(schedule))).Validate();
        Reset();
    }

    public TimerSchedule Schedule { get; }
    public TimerRunState State { get; private set; }
    public TimeSpan EyeCareRemaining { get; private set; }
    public TimeSpan SedentaryRemaining { get; private set; }
    public TimeSpan HydrationRemaining { get; private set; }
    public TimeSpan RestRemaining { get; private set; }
    public TimeSpan Elapsed { get; private set; }
    public IReadOnlyList<ReminderKind> ActiveReminders => _activeReminders;

    public bool IsActive => State is TimerRunState.Running or TimerRunState.Resting;

    /// <summary>Starts a fresh cycle, or resumes a paused cycle. Has no effect while running or resting.</summary>
    public bool Start()
    {
        if (State is not (TimerRunState.Ready or TimerRunState.Paused))
            return false;

        State = TimerRunState.Running;
        return true;
    }

    /// <summary>Pauses the running countdowns. Resting cannot be paused manually.</summary>
    public bool Pause()
    {
        if (State != TimerRunState.Running)
            return false;

        State = TimerRunState.Paused;
        return true;
    }

    /// <summary>Returns to the initial state and restores all three countdowns.</summary>
    public void Reset()
    {
        State = TimerRunState.Ready;
        EyeCareRemaining = Schedule.EyeCareInterval;
        SedentaryRemaining = Schedule.SedentaryInterval;
        HydrationRemaining = Schedule.HydrationInterval;
        RestRemaining = TimeSpan.Zero;
        Elapsed = TimeSpan.Zero;
        _activeReminders = Array.Empty<ReminderKind>();
    }

    /// <summary>
    /// Advances the clock by <paramref name="delta"/>. Large deltas are consumed in order and may
    /// therefore contain more than one reminder or rest transition; normal UI calls use small ticks.
    /// </summary>
    public TimerTickResult Advance(TimeSpan delta)
    {
        if (delta < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(delta), "时间增量不能为负数。");
        if (delta == TimeSpan.Zero || State is not (TimerRunState.Running or TimerRunState.Resting))
            return TimerTickResult.Empty;

        var triggered = new List<ReminderKind>();
        var restEnded = false;
        var remaining = delta;

        while (remaining > TimeSpan.Zero &&
               State is TimerRunState.Running or TimerRunState.Resting)
        {
            if (State == TimerRunState.Running)
            {
                var next = NextDeadline();
                var step = remaining < next ? remaining : next;

                EyeCareRemaining -= step;
                SedentaryRemaining -= step;
                HydrationRemaining -= step;
                Elapsed += step;
                remaining -= step;

                var due = new List<ReminderKind>(3);
                if (EyeCareRemaining <= Tolerance) due.Add(ReminderKind.EyeCare);
                if (SedentaryRemaining <= Tolerance) due.Add(ReminderKind.Sedentary);
                if (HydrationRemaining <= Tolerance) due.Add(ReminderKind.Hydration);

                if (due.Count > 0)
                {
                    RestoreDueTimers(due);
                    _activeReminders = due.ToArray();
                    State = TimerRunState.Resting;
                    RestRemaining = Schedule.RestDuration;
                    triggered.AddRange(due);
                }
            }
            else
            {
                var step = remaining < RestRemaining ? remaining : RestRemaining;
                RestRemaining -= step;
                remaining -= step;

                if (RestRemaining <= Tolerance)
                {
                    RestRemaining = TimeSpan.Zero;
                    State = TimerRunState.Running;
                    _activeReminders = Array.Empty<ReminderKind>();
                    restEnded = true;
                }
            }
        }

        // Clamp harmless floating-point-sized negatives for a tidy public state.
        EyeCareRemaining = MaxZero(EyeCareRemaining);
        SedentaryRemaining = MaxZero(SedentaryRemaining);
        HydrationRemaining = MaxZero(HydrationRemaining);

        return triggered.Count == 0 && !restEnded
            ? TimerTickResult.Empty
            : new TimerTickResult(triggered.AsReadOnly(), restEnded);
    }

    public TimeSpan RemainingFor(ReminderKind kind) => kind switch
    {
        ReminderKind.EyeCare => EyeCareRemaining,
        ReminderKind.Sedentary => SedentaryRemaining,
        ReminderKind.Hydration => HydrationRemaining,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>Returns the reminder that will fire next; ties are resolved in display order.</summary>
    public ReminderKind NextReminder
    {
        get
        {
            var next = ReminderKind.EyeCare;
            var best = EyeCareRemaining;
            if (SedentaryRemaining < best)
            {
                best = SedentaryRemaining;
                next = ReminderKind.Sedentary;
            }

            if (HydrationRemaining < best)
                next = ReminderKind.Hydration;
            return next;
        }
    }

    public TimeSpan TimeUntilNextReminder => RemainingFor(NextReminder);

    private TimeSpan NextDeadline()
    {
        var next = EyeCareRemaining;
        if (SedentaryRemaining < next) next = SedentaryRemaining;
        if (HydrationRemaining < next) next = HydrationRemaining;
        return MaxZero(next);
    }

    private void RestoreDueTimers(List<ReminderKind> due)
    {
        foreach (var kind in KindOrder)
        {
            if (due.Contains(kind))
            {
                switch (kind)
                {
                    case ReminderKind.EyeCare:
                        EyeCareRemaining = Schedule.EyeCareInterval;
                        break;
                    case ReminderKind.Sedentary:
                        SedentaryRemaining = Schedule.SedentaryInterval;
                        break;
                    case ReminderKind.Hydration:
                        HydrationRemaining = Schedule.HydrationInterval;
                        break;
                }
            }
            else
            {
                switch (kind)
                {
                    case ReminderKind.EyeCare:
                        EyeCareRemaining = MaxZero(EyeCareRemaining);
                        break;
                    case ReminderKind.Sedentary:
                        SedentaryRemaining = MaxZero(SedentaryRemaining);
                        break;
                    case ReminderKind.Hydration:
                        HydrationRemaining = MaxZero(HydrationRemaining);
                        break;
                }
            }
        }
    }

    private static TimeSpan MaxZero(TimeSpan value) => value < TimeSpan.Zero ? TimeSpan.Zero : value;
}
