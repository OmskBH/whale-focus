namespace WhaleFocus.Core;

/// <summary>The three kinds of wellness reminders shown by the floating widget.</summary>
public enum ReminderKind
{
    EyeCare,
    Sedentary,
    Hydration,
}

/// <summary>The lifecycle state of the timer engine.</summary>
public enum TimerRunState
{
    Ready,
    Running,
    Paused,
    Resting,
}
