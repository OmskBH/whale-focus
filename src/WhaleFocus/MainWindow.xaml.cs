using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WhaleFocus.Core;
using WhaleFocus.Services;

namespace WhaleFocus;

public partial class MainWindow : Window
{
    private sealed record StatusPalette(string Text, Brush Background, Brush Foreground, Brush Dot);
    private sealed record RowPalette(Brush NormalBackground, Brush ActiveBackground, Brush ActiveBorder,
        Brush NormalTime, Brush ActiveTime, Brush NormalTrack, Brush ActiveTrack);

    private static SolidColorBrush BrushFrom(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)!);
        brush.Freeze();
        return brush;
    }

    private static Geometry GeometryFrom(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    private static readonly Geometry PlayGeometry = GeometryFrom("M 8,5.5 L 19,12 L 8,18.5 Z");
    private static readonly Geometry PauseGeometry = GeometryFrom(
        "M 6.5,5 H 10.5 V 19 H 6.5 Z M 13.5,5 H 17.5 V 19 H 13.5 Z");
    private static readonly Geometry SoundOnGeometry = GeometryFrom(
        "M 4,9 H 8 L 13,5 V 19 L 8,15 H 4 Z M 16.2,8.5 C 18.8,10 18.8,14 16.2,15.5 M 19.2,6 C 23.4,9 23.4,15 19.2,18");
    private static readonly Geometry SoundOffGeometry = GeometryFrom(
        "M 4,9 H 8 L 13,5 V 19 L 8,15 H 4 Z M 16.2,9 L 21.2,15 M 21.2,9 L 16.2,15");

    private static readonly StatusPalette ReadyPalette =
        new("准备开始", BrushFrom("#EAF3FF"), BrushFrom("#4A6AA8"), BrushFrom("#7DA8E8"));
    private static readonly StatusPalette RunningPalette =
        new("专注中", BrushFrom("#E5F8F2"), BrushFrom("#248475"), BrushFrom("#31B59C"));
    private static readonly StatusPalette PausedPalette =
        new("已暂停", BrushFrom("#FFF5E2"), BrushFrom("#9C7028"), BrushFrom("#E8A83A"));
    private static readonly StatusPalette RestingPalette =
        new("休息一下", BrushFrom("#FFF0E9"), BrushFrom("#B46343"), BrushFrom("#F08B63"));

    private static readonly RowPalette EyePalette = new(
        BrushFrom("#F5F8FF"), BrushFrom("#E9F9FF"), BrushFrom("#9DDEF6"),
        BrushFrom("#2C4271"), BrushFrom("#1683AD"), BrushFrom("#E4ECF8"), BrushFrom("#CFEBF8"));
    private static readonly RowPalette SedentaryPalette = new(
        BrushFrom("#F5F8FF"), BrushFrom("#F3EEFF"), BrushFrom("#C9BDF7"),
        BrushFrom("#2C4271"), BrushFrom("#6651C0"), BrushFrom("#E9E7F8"), BrushFrom("#E2DAFA"));
    private static readonly RowPalette HydrationPalette = new(
        BrushFrom("#F5F8FF"), BrushFrom("#E9F8FE"), BrushFrom("#9BDCF3"),
        BrushFrom("#2C4271"), BrushFrom("#1589B0"), BrushFrom("#E1F1F8"), BrushFrom("#D0EEF9"));

    private static readonly Brush PinActiveForeground = BrushFrom("#365AB1");
    private static readonly Brush PinActiveBackground = BrushFrom("#EAF2FF");

    private bool _demoMode;
    private TimerSchedule _schedule;
    private TimerEngine _engine;
    private readonly AppSettings _settings;
    private readonly ChimePlayer _chimes;
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _bubbleHideTimer;
    private readonly string? _autoTestDirectory;
    private readonly string? _previewDirectory;

    private TrayService? _tray;
    private MemoryStream? _trayIconStream;
    private MenuItem? _menuVisibility;
    private MenuItem? _menuToggle;
    private MenuItem? _menuMute;
    private MenuItem? _menuTopmost;

    private long _lastTimestamp;
    private bool _disposed;
    private int _bubbleToken;
    private int _lastHighlightMask = -1;
    private TimerRunState? _lastUiState;
    private string _lastMainText = string.Empty;
    private string _lastCaptionText = string.Empty;
    private string _lastButtonText = string.Empty;
    private string _lastEyeText = string.Empty;
    private string _lastSedentaryText = string.Empty;
    private string _lastHydrationText = string.Empty;
    private string _lastElapsedText = string.Empty;
    private long _lastTrayRefreshSecond = -1;
    private readonly string? _diagnosticLogPath;
    private bool _loadingSettings = true;

    public MainWindow(bool demoMode, string? autoTestDirectory = null, string? previewDirectory = null)
    {
        InitializeComponent();

        _demoMode = demoMode;
        _autoTestDirectory = autoTestDirectory;
        _previewDirectory = previewDirectory;
        _settings = SettingsStore.Load();
        SanitizeLoadedSettings();
        _schedule = demoMode ? TimerSchedule.Demo : ScheduleFromSettings(_settings);
        _engine = new TimerEngine(_schedule);
        _chimes = new ChimePlayer();
        _diagnosticLogPath = Environment.GetEnvironmentVariable("WHALEFOCUS_TEST_LOG");

        _tickTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(200),
        };
        _tickTimer.Tick += OnTick;

        _bubbleHideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(7.2) };
        _bubbleHideTimer.Tick += OnBubbleHideTimerTick;

        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
        IsVisibleChanged += (_, _) =>
        {
            if (IsLoaded) UpdateTray(force: true);
        };

        if (_demoMode) DemoBadge.Visibility = Visibility.Visible;

        ApplyInitialPosition();
        BuildContextMenu();
        SetupTray();
        ApplyPinVisual();
        ApplyMuteVisual();
        _loadingSettings = false;
        UpdateUi(force: true);
    }

    private static int ValidMinutes(int value, int fallback) =>
        value is >= 1 and <= 600 ? value : fallback;

    private static int ValidVolume(int value, int fallback) =>
        value is >= 0 and <= 100 ? value : fallback;

    private static TimerSchedule ScheduleFromSettings(AppSettings settings) => new(
        TimeSpan.FromMinutes(ValidMinutes(settings.EyeMinutes, 20)),
        TimeSpan.FromMinutes(ValidMinutes(settings.SedentaryMinutes, 40)),
        TimeSpan.FromMinutes(ValidMinutes(settings.HydrationMinutes, 50)),
        TimeSpan.FromMinutes(ValidMinutes(settings.RestMinutes, 1)));

    private void SanitizeLoadedSettings()
    {
        _settings.EyeMinutes = ValidMinutes(_settings.EyeMinutes, 20);
        _settings.SedentaryMinutes = ValidMinutes(_settings.SedentaryMinutes, 40);
        _settings.HydrationMinutes = ValidMinutes(_settings.HydrationMinutes, 50);
        _settings.RestMinutes = ValidMinutes(_settings.RestMinutes, 1);
        _settings.Volume = ValidVolume(_settings.Volume, 80);
    }

    // ---------------------------------------------------------------------
    // Startup, positioning and lifecycle
    // ---------------------------------------------------------------------

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        ClampToVisibleDesktop();
        _lastTimestamp = Stopwatch.GetTimestamp();
        StartSparkleAnimations();
        StartFloatingAnimation();
        _tickTimer.Start();
        UpdateUi(force: true);
        Log($"loaded demo={_demoMode} left={Left:F1} top={Top:F1}");
        Log($"storage data={StoragePaths.DataDirectory} pathNote={StoragePaths.LastError ?? "-"} sounds={_chimes.SoundDirectory ?? "NULL"} soundError={_chimes.LastError ?? "-"} settingsError={SettingsStore.LastError ?? "-"}");

        if (_autoTestDirectory is not null)
            _ = RunUiSmokeTestAsync();
        else if (_previewDirectory is not null)
            _ = RunUiPreviewAsync();
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        SavePosition();
        DisposeResources();
    }

    public void DisposeResources()
    {
        if (_disposed) return;
        _disposed = true;

        _tickTimer.Stop();
        _bubbleHideTimer.Stop();
        _chimes.Stop();

        _tray?.Dispose();
        _tray = null;
        _trayIconStream?.Dispose();
        _trayIconStream = null;
    }

    private void ApplyInitialPosition()
    {
        Topmost = _settings.Topmost;

        if (_settings.Left is double left && _settings.Top is double top &&
            double.IsFinite(left) && double.IsFinite(top))
        {
            Left = left;
            Top = top;
            return;
        }

        var workArea = SystemParameters.WorkArea;
        Left = workArea.Right - Width - 24;
        Top = workArea.Bottom - Height - 10;
    }

    private void ClampToVisibleDesktop()
    {
        try
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            var anyVisible = false;
            foreach (var screen in System.Windows.Forms.Screen.AllScreens)
            {
                var area = new Rect(
                    screen.WorkingArea.Left / dpi.DpiScaleX,
                    screen.WorkingArea.Top / dpi.DpiScaleY,
                    screen.WorkingArea.Width / dpi.DpiScaleX,
                    screen.WorkingArea.Height / dpi.DpiScaleY);

                if (Left + Width > area.Left + 140 && Left < area.Right - 140 &&
                    Top + Height > area.Top + 70 && Top < area.Bottom - 70)
                {
                    anyVisible = true;
                    break;
                }
            }

            if (!anyVisible)
            {
                var workArea = SystemParameters.WorkArea;
                Left = workArea.Right - Width - 24;
                Top = workArea.Bottom - Height - 10;
            }
        }
        catch
        {
            // Positioning is cosmetic; never let an exotic display setup stop the timer.
        }
    }

    private void SavePosition()
    {
        if (IsVisible && WindowState == WindowState.Normal &&
            double.IsFinite(Left) && double.IsFinite(Top))
        {
            _settings.Left = Left;
            _settings.Top = Top;
        }

        SaveSettings();
    }

    private void SaveSettings()
    {
        SettingsStore.Save(_settings);
    }

    private void Log(string message)
    {
        if (string.IsNullOrWhiteSpace(_diagnosticLogPath)) return;
        try
        {
            File.AppendAllText(_diagnosticLogPath, $"{DateTimeOffset.Now:HH:mm:ss.fff} {message}\n");
        }
        catch
        {
            // Developer diagnostics are best-effort only.
        }
    }

    // ---------------------------------------------------------------------
    // Timer loop and reminder presentation
    // ---------------------------------------------------------------------

    private void OnTick(object? sender, EventArgs e)
    {
        if (_disposed) return;

        var now = Stopwatch.GetTimestamp();
        var delta = Stopwatch.GetElapsedTime(_lastTimestamp, now);
        _lastTimestamp = now;

        // A huge gap means the machine was asleep or the UI was frozen. Treat that gap as a
        // pause rather than letting a wake-up fire a cascade of stale reminders.
        if (delta > TimeSpan.FromSeconds(5))
            delta = TimeSpan.FromMilliseconds(200);
        if (delta < TimeSpan.Zero)
            delta = TimeSpan.Zero;

        var result = _engine.Advance(delta);
        if (result.HasReminder) HandleReminder(result.Triggered);
        if (result.RestEnded) HandleRestEnded();
        UpdateUi();
    }

    private void HandleReminder(IReadOnlyList<ReminderKind> triggers)
    {
        var message = ReminderCopy.Bubble(triggers);

        ShowBubble(message);
        PlayReminderAnimation();
        var audioStarted = !_settings.Muted && _chimes.Play(triggers, _settings.Volume);
        Log($"reminder {string.Join(",", triggers)} audio={audioStarted} volume={_settings.Volume} " +
            $"bundle={Path.GetFileName(_chimes.LastPlayedFile ?? "-")} sequence={string.Join(">", ChimePlayer.AudioSequenceFor(triggers))}");
        if (!IsVisible) _tray?.ShowBalloon("鲸鱼专注提醒", message);

        _lastUiState = null;
        UpdateUi(force: true);
    }

    private void HandleRestEnded()
    {
        Log("rest-ended");
        // Normally the bubble has long since faded during the one-minute pause;
        // hiding it here also keeps the shorter --demo cycle tidy.
        HideBubble(instant: false);
        _lastUiState = null;
        UpdateUi(force: true);
    }

    private void ShowBubble(string text)
    {
        _bubbleToken++;
        _bubbleHideTimer.Stop();

        BubbleText.Text = text;
        BubbleHost.Visibility = Visibility.Visible;
        BubbleHost.BeginAnimation(OpacityProperty, null);
        BubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        BubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        BubbleTranslate.BeginAnimation(TranslateTransform.YProperty, null);

        var easeOut = new CubicEase { EasingMode = EasingMode.EaseOut };
        BubbleHost.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
        BubbleScale.BeginAnimation(ScaleTransform.ScaleXProperty,
            new DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(280)) { EasingFunction = easeOut });
        BubbleScale.BeginAnimation(ScaleTransform.ScaleYProperty,
            new DoubleAnimation(0.86, 1, TimeSpan.FromMilliseconds(280)) { EasingFunction = easeOut });
        BubbleTranslate.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = easeOut });

        _bubbleHideTimer.Interval = TimeSpan.FromSeconds(7.2);
        _bubbleHideTimer.Start();
    }

    private void OnBubbleHideTimerTick(object? sender, EventArgs e)
    {
        _bubbleHideTimer.Stop();
        HideBubble(instant: false);
    }

    private void HideBubble(bool instant)
    {
        _bubbleHideTimer.Stop();
        if (BubbleHost.Visibility != Visibility.Visible) return;

        _bubbleToken++;
        if (instant)
        {
            BubbleHost.BeginAnimation(OpacityProperty, null);
            BubbleHost.Opacity = 0;
            BubbleHost.Visibility = Visibility.Collapsed;
            return;
        }

        var token = _bubbleToken;
        var fade = new DoubleAnimation(BubbleHost.Opacity, 0, TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
        };
        fade.Completed += (_, _) =>
        {
            if (token != _bubbleToken) return;
            BubbleHost.BeginAnimation(OpacityProperty, null);
            BubbleHost.Opacity = 0;
            BubbleHost.Visibility = Visibility.Collapsed;
        };
        BubbleHost.BeginAnimation(OpacityProperty, fade);
    }

    private void PlayReminderAnimation()
    {
        var duration = TimeSpan.FromSeconds(1.02);

        var bounceY = new DoubleAnimationUsingKeyFrames { Duration = duration };
        bounceY.KeyFrames.Add(KeyFrame(0, 0));
        bounceY.KeyFrames.Add(KeyFrame(-17, 0.18, EasingMode.EaseOut));
        bounceY.KeyFrames.Add(KeyFrame(0, 0.38, EasingMode.EaseIn));
        bounceY.KeyFrames.Add(KeyFrame(-9, 0.55, EasingMode.EaseOut));
        bounceY.KeyFrames.Add(KeyFrame(0, 0.72, EasingMode.EaseIn));
        bounceY.KeyFrames.Add(KeyFrame(-3.5, 0.85, EasingMode.EaseOut));
        bounceY.KeyFrames.Add(KeyFrame(0, 1.0, EasingMode.EaseIn));
        BounceTranslate.BeginAnimation(TranslateTransform.YProperty, bounceY);

        var rotate = new DoubleAnimationUsingKeyFrames { Duration = duration };
        rotate.KeyFrames.Add(KeyFrame(0, 0));
        rotate.KeyFrames.Add(KeyFrame(-2.4, 0.16, EasingMode.EaseOut));
        rotate.KeyFrames.Add(KeyFrame(2.0, 0.34, EasingMode.EaseInOut));
        rotate.KeyFrames.Add(KeyFrame(-1.3, 0.52, EasingMode.EaseInOut));
        rotate.KeyFrames.Add(KeyFrame(0.75, 0.72, EasingMode.EaseInOut));
        rotate.KeyFrames.Add(KeyFrame(-0.3, 0.88, EasingMode.EaseInOut));
        rotate.KeyFrames.Add(KeyFrame(0, 1.0, EasingMode.EaseInOut));
        BounceRotate.BeginAnimation(RotateTransform.AngleProperty, rotate);
    }

    private static EasingDoubleKeyFrame KeyFrame(double value, double percent, EasingMode? easing = null)
    {
        var frame = new EasingDoubleKeyFrame(value, KeyTime.FromPercent(percent));
        if (easing is not null)
            frame.EasingFunction = new CubicEase { EasingMode = easing.Value };
        return frame;
    }

    private void StartFloatingAnimation()
    {
        var floating = new DoubleAnimation
        {
            From = 0,
            To = -3.2,
            Duration = TimeSpan.FromSeconds(2.4),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        FloatTransform.BeginAnimation(TranslateTransform.YProperty, floating);
    }

    private void StartSparkleAnimations()
    {
        AnimateTwinkle(Sparkle1, 0.28, 2.1, 0.0);
        AnimateTwinkle(Sparkle2, 0.22, 1.7, 0.45);
        AnimateTwinkle(Sparkle3, 0.20, 2.4, 0.8);
        AnimateTwinkle(Sparkle4, 0.18, 1.9, 1.15);
    }

    private static void AnimateTwinkle(UIElement element, double lowOpacity, double seconds, double delaySeconds)
    {
        var twinkle = new DoubleAnimation
        {
            To = lowOpacity,
            Duration = TimeSpan.FromSeconds(seconds),
            BeginTime = TimeSpan.FromSeconds(delaySeconds),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
        };
        element.BeginAnimation(OpacityProperty, twinkle);
    }

    // ---------------------------------------------------------------------
    // UI state
    // ---------------------------------------------------------------------

    private void UpdateUi(bool force = false)
    {
        if (_disposed) return;

        var state = _engine.State;
        if (force || _lastUiState != state)
        {
            var palette = state switch
            {
                TimerRunState.Running => RunningPalette,
                TimerRunState.Paused => PausedPalette,
                TimerRunState.Resting => RestingPalette,
                _ => ReadyPalette,
            };
            StatusPill.Background = palette.Background;
            StatusText.Text = palette.Text;
            StatusText.Foreground = palette.Foreground;
            StatusDot.Fill = palette.Dot;
            _lastUiState = state;
        }

        string mainText;
        string caption;
        Geometry buttonIcon;
        string buttonText;
        bool mainEnabled;
        bool resetEnabled;

        switch (state)
        {
            case TimerRunState.Resting:
                mainText = FormatClock(_engine.RestRemaining);
                caption = ReminderCopy.RestCaption;
                buttonIcon = PauseGeometry;
                buttonText = "休息中";
                mainEnabled = false;
                resetEnabled = true;
                break;
            case TimerRunState.Running:
                mainText = FormatClock(_engine.TimeUntilNextReminder);
                caption = ReminderCopy.NextCaption(_engine.NextReminder);
                buttonIcon = PauseGeometry;
                buttonText = "暂停一下";
                mainEnabled = true;
                resetEnabled = true;
                break;
            case TimerRunState.Paused:
                mainText = FormatClock(_engine.TimeUntilNextReminder);
                caption = ReminderCopy.NextCaption(_engine.NextReminder);
                buttonIcon = PlayGeometry;
                buttonText = "继续专注";
                mainEnabled = true;
                resetEnabled = true;
                break;
            default:
                mainText = FormatClock(_engine.TimeUntilNextReminder);
                caption = ReminderCopy.NextCaption(_engine.NextReminder);
                buttonIcon = PlayGeometry;
                buttonText = "开始专注";
                mainEnabled = true;
                resetEnabled = false;
                break;
        }

        if (force || _lastMainText != mainText)
        {
            MainCountdown.Text = mainText;
            _lastMainText = mainText;
        }

        if (force || _lastCaptionText != caption)
        {
            NextCaption.Text = caption;
            _lastCaptionText = caption;
        }

        if (force || _lastButtonText != buttonText)
        {
            MainButtonText.Text = buttonText;
            _lastButtonText = buttonText;
        }

        MainButtonIcon.Data = buttonIcon;
        MainButton.IsEnabled = mainEnabled;
        ResetButton.IsEnabled = resetEnabled;

        var eyeText = FormatClock(_engine.EyeCareRemaining);
        if (force || _lastEyeText != eyeText)
        {
            EyeTime.Text = eyeText;
            _lastEyeText = eyeText;
        }

        var sedentaryText = FormatClock(_engine.SedentaryRemaining);
        if (force || _lastSedentaryText != sedentaryText)
        {
            SedentaryTime.Text = sedentaryText;
            _lastSedentaryText = sedentaryText;
        }

        var hydrationText = FormatClock(_engine.HydrationRemaining);
        if (force || _lastHydrationText != hydrationText)
        {
            HydrationTime.Text = hydrationText;
            _lastHydrationText = hydrationText;
        }

        var eyeTrackWidth = EyeTrack.ActualWidth > 1 ? EyeTrack.ActualWidth : 110;
        var sedentaryTrackWidth = SedentaryTrack.ActualWidth > 1 ? SedentaryTrack.ActualWidth : 110;
        var hydrationTrackWidth = HydrationTrack.ActualWidth > 1 ? HydrationTrack.ActualWidth : 110;
        EyeProgress.Width = eyeTrackWidth * ProgressFraction(_engine.EyeCareRemaining, _schedule.EyeCareInterval);
        SedentaryProgress.Width = sedentaryTrackWidth * ProgressFraction(_engine.SedentaryRemaining, _schedule.SedentaryInterval);
        HydrationProgress.Width = hydrationTrackWidth * ProgressFraction(_engine.HydrationRemaining, _schedule.HydrationInterval);

        var elapsedLine = $"本次已专注 {FormatElapsed(_engine.Elapsed)}";
        if (force || _lastElapsedText != elapsedLine)
        {
            ElapsedText.Text = elapsedLine;
            _lastElapsedText = elapsedLine;
        }

        var highlightMask = state == TimerRunState.Resting
            ? _engine.ActiveReminders.Aggregate(0, (mask, kind) => mask | (1 << (int)kind))
            : 0;
        if (force || highlightMask != _lastHighlightMask)
        {
            ApplyRowPalette(EyeRow, EyeTime, EyeTrack, EyePalette, (highlightMask & 1) != 0);
            ApplyRowPalette(SedentaryRow, SedentaryTime, SedentaryTrack, SedentaryPalette, (highlightMask & 2) != 0);
            ApplyRowPalette(HydrationRow, HydrationTime, HydrationTrack, HydrationPalette, (highlightMask & 4) != 0);
            _lastHighlightMask = highlightMask;
        }

        UpdateTray(force);
    }

    private static void ApplyRowPalette(Border row, TextBlock time, Border track, RowPalette palette, bool active)
    {
        row.Background = active ? palette.ActiveBackground : palette.NormalBackground;
        row.BorderBrush = active ? palette.ActiveBorder : Brushes.Transparent;
        time.Foreground = active ? palette.ActiveTime : palette.NormalTime;
        track.Background = active ? palette.ActiveTrack : palette.NormalTrack;
    }

    private static double ProgressFraction(TimeSpan remaining, TimeSpan interval)
    {
        if (interval <= TimeSpan.Zero) return 0;
        var fraction = 1.0 - remaining.TotalMilliseconds / interval.TotalMilliseconds;
        return Math.Clamp(fraction, 0.0, 1.0);
    }

    /// <summary>Countdown clock: rounds up so a fresh 20:00 stays visible for its first second.</summary>
    private static string FormatClock(TimeSpan value)
    {
        var totalSeconds = Math.Max(0L, (long)Math.Ceiling(value.TotalSeconds - 0.0005));
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    /// <summary>Elapsed focus clock: rounds down, switching to h:mm:ss after an hour.</summary>
    private static string FormatElapsed(TimeSpan value)
    {
        var totalSeconds = Math.Max(0L, (long)Math.Floor(value.TotalSeconds + 0.0005));
        if (totalSeconds >= 3600)
            return $"{totalSeconds / 3600}:{(totalSeconds % 3600) / 60:00}:{totalSeconds % 60:00}";
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }

    // ---------------------------------------------------------------------
    // User actions
    // ---------------------------------------------------------------------

    private void MainButton_Click(object sender, RoutedEventArgs e) => ToggleTimer();

    private void ToggleTimer()
    {
        if (_disposed) return;

        if (_engine.State == TimerRunState.Running)
        {
            _engine.Pause();
            Log("paused");
        }
        else if (_engine.State is TimerRunState.Ready or TimerRunState.Paused)
        {
            _engine.Start();
            Log("started");
        }
        else
        {
            return;
        }

        _lastTimestamp = Stopwatch.GetTimestamp();
        UpdateUi(force: true);
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e) => ResetTimer();

    private void ResetTimer()
    {
        if (_disposed) return;
        _chimes.Stop();
        _engine.Reset();
        HideBubble(instant: true);
        _lastTimestamp = Stopwatch.GetTimestamp();
        Log("reset");
        _lastUiState = null;
        UpdateUi(force: true);
    }

    private void PinButton_Click(object sender, RoutedEventArgs e) => ToggleTopmost();

    private void ToggleTopmost()
    {
        if (_disposed) return;
        _settings.Topmost = !_settings.Topmost;
        Topmost = _settings.Topmost;
        SaveSettings();
        ApplyPinVisual();
        UpdateTray(force: true);
    }

    private void SoundButton_Click(object sender, RoutedEventArgs e) => ToggleMute();

    private void ToggleMute()
    {
        if (_disposed) return;
        _settings.Muted = !_settings.Muted;
        if (_settings.Muted) _chimes.Stop();
        SaveSettings();
        ApplyMuteVisual();
        UpdateTray(force: true);
    }

    private void ApplyPinVisual()
    {
        PinButton.ToolTip = _settings.Topmost ? "取消置顶" : "保持窗口在最前面";
        PinIcon.Fill = _settings.Topmost ? PinActiveForeground : Brushes.Transparent;
        PinButton.Background = _settings.Topmost ? PinActiveBackground : Brushes.Transparent;
    }

    private void ApplyMuteVisual()
    {
        SoundIcon.Data = _settings.Muted ? SoundOffGeometry : SoundOnGeometry;
        SoundButton.ToolTip = _settings.Muted ? "恢复提示音" : "静音提示音";
        if (MuteCheckBox is not null)
        {
            var wasLoading = _loadingSettings;
            _loadingSettings = true;
            MuteCheckBox.IsChecked = _settings.Muted;
            _loadingSettings = wasLoading;
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => MinimizeToTaskbar();

    private void MinimizeToTaskbar()
    {
        if (_disposed) return;
        ShowInTaskbar = true;
        WindowState = WindowState.Minimized;
        _lastTimestamp = Stopwatch.GetTimestamp();
        UpdateTray(force: true);
        Log("minimized");
    }

    private void HideToTray()
    {
        if (_disposed || !IsVisible) return;
        // A hidden window with no tray icon would be unreachable. Keep minimizing to
        // the taskbar as the safe fallback if tray setup was unavailable.
        if (_tray is null)
        {
            MinimizeToTaskbar();
            return;
        }
        Hide();
        _lastTimestamp = Stopwatch.GetTimestamp();
        UpdateTray(force: true);
        Log("hidden");

        if (!_settings.TrayHintShown)
        {
            _settings.TrayHintShown = true;
            SaveSettings();
            _tray?.ShowBalloon("鲸鱼专注还在陪你", "左键点击托盘里的小鲸鱼，就能把我叫回来～");
        }
    }

    public void ShowFromTray()
    {
        if (_disposed) return;
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        _lastTimestamp = Stopwatch.GetTimestamp();
        Activate();
        UpdateTray(force: true);
        Log("shown");
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void DragSurface_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_disposed || e.ButtonState != MouseButtonState.Pressed) return;
        if (!ShouldStartDrag(e.OriginalSource as DependencyObject)) return;
        try
        {
            DragMove();
            SavePosition();
        }
        catch (InvalidOperationException)
        {
            // The mouse can be released between the event and DragMove; nothing to do.
        }
    }

    /// <summary>The window-level drag handler must never steal a press that belongs to a control.</summary>
    private static bool ShouldStartDrag(DependencyObject? source)
    {
        return source is not null && !IsInsideInteractiveControl(source);
    }

    private static bool IsInsideInteractiveControl(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase or TextBoxBase or RangeBase or ComboBox) return true;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private static bool IsDescendantOf(DependencyObject? source, DependencyObject ancestor)
    {
        while (source is not null)
        {
            if (ReferenceEquals(source, ancestor)) return true;
            source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    /// <summary>Confirms the topmost visual at the button centre really belongs to that button.</summary>
    private bool IsButtonHittable(Button button)
    {
        return IsElementHittable(button);
    }

    private bool IsElementHittable(FrameworkElement element)
    {
        Card.UpdateLayout();
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0) return false;
        var centre = element.TranslatePoint(new Point(element.ActualWidth / 2, element.ActualHeight / 2), Card);
        var result = VisualTreeHelper.HitTest(Card, centre);
        return result?.VisualHit is DependencyObject hit && IsDescendantOf(hit, element);
    }

    // ---------------------------------------------------------------------
    // Settings sheet: time intervals, master volume, mute and audition
    // ---------------------------------------------------------------------

    private void SettingsButton_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void SettingsCloseButton_Click(object sender, RoutedEventArgs e) => CloseSettings();

    private void SettingsCancelButton_Click(object sender, RoutedEventArgs e) => CloseSettings();

    private void SettingsSaveButton_Click(object sender, RoutedEventArgs e) => ApplySettings();

    private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loadingSettings || VolumeValueText is null) return;
        VolumeValueText.Text = $"{(int)Math.Round(e.NewValue)}%";
        SettingsErrorText.Text = string.Empty;
    }

    private void MuteCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        SettingsErrorText.Text = string.Empty;
        if (MuteCheckBox.IsChecked == true) _chimes.Stop();
    }

    private void AuditionEyeButton_Click(object sender, RoutedEventArgs e) => AuditionReminder(ReminderKind.EyeCare);

    private void AuditionSedentaryButton_Click(object sender, RoutedEventArgs e) => AuditionReminder(ReminderKind.Sedentary);

    private void AuditionHydrationButton_Click(object sender, RoutedEventArgs e) => AuditionReminder(ReminderKind.Hydration);

    private void OpenSettings()
    {
        if (_disposed) return;
        _loadingSettings = true;
        EyeMinutesBox.Text = _settings.EyeMinutes.ToString();
        SedentaryMinutesBox.Text = _settings.SedentaryMinutes.ToString();
        HydrationMinutesBox.Text = _settings.HydrationMinutes.ToString();
        RestMinutesBox.Text = _settings.RestMinutes.ToString();
        VolumeSlider.Value = _settings.Volume;
        VolumeValueText.Text = $"{_settings.Volume}%";
        MuteCheckBox.IsChecked = _settings.Muted;
        SettingsErrorText.Text = string.Empty;
        SettingsTimeHint.Text = _demoMode
            ? "当前为演示模式（12 / 24 / 36 秒）；保存时间后按填写的分钟数重新开始"
            : "修改时间并保存后，本轮计时会按新间隔重新开始";
        _loadingSettings = false;
        SettingsOverlay.Visibility = Visibility.Visible;
        Log("settings-opened");
    }

    private void CloseSettings()
    {
        if (_disposed) return;
        SettingsOverlay.Visibility = Visibility.Collapsed;
        SettingsErrorText.Text = string.Empty;
        Log("settings-closed");
    }

    private void AuditionReminder(ReminderKind kind)
    {
        if (_disposed || SettingsOverlay.Visibility != Visibility.Visible) return;

        // An explicit audition should be audible; clear a pending mute in the sheet.
        if (MuteCheckBox.IsChecked == true)
        {
            _loadingSettings = true;
            MuteCheckBox.IsChecked = false;
            _loadingSettings = false;
        }

        var volume = (int)Math.Round(VolumeSlider.Value);
        if (volume <= 0)
        {
            SettingsErrorText.Text = "音量为 0，请先调高音量再试听。";
            return;
        }

        var started = _chimes.Play(new[] { kind }, volume);
        SettingsErrorText.Text = started ? string.Empty : "未能开始播放，请检查系统输出设备。";
        Log($"audition {kind} volume={volume} started={started} sequence={string.Join(">", ChimePlayer.AudioSequenceFor(new[] { kind }))}");
    }

    private void ApplySettings()
    {
        if (_disposed) return;

        if (!TryReadMinutes(EyeMinutesBox, out var eye) ||
            !TryReadMinutes(SedentaryMinutesBox, out var sedentary) ||
            !TryReadMinutes(HydrationMinutesBox, out var hydration) ||
            !TryReadMinutes(RestMinutesBox, out var rest))
        {
            SettingsErrorText.Text = "时间请填写 1–600 之间的整数分钟。";
            return;
        }

        var volume = (int)Math.Round(VolumeSlider.Value);
        var muted = MuteCheckBox.IsChecked == true;
        var schedule = new TimerSchedule(
            TimeSpan.FromMinutes(eye),
            TimeSpan.FromMinutes(sedentary),
            TimeSpan.FromMinutes(hydration),
            TimeSpan.FromMinutes(rest));
        var scheduleChanged = schedule != _schedule;

        _settings.EyeMinutes = eye;
        _settings.SedentaryMinutes = sedentary;
        _settings.HydrationMinutes = hydration;
        _settings.RestMinutes = rest;
        _settings.Volume = volume;
        _settings.Muted = muted;
        SaveSettings();
        ApplyMuteVisual();

        if (scheduleChanged)
        {
            _chimes.Stop();
            _schedule = schedule;
            _engine = new TimerEngine(_schedule);
            _lastTimestamp = Stopwatch.GetTimestamp();
            HideBubble(instant: true);
            _demoMode = false;
            DemoBadge.Visibility = Visibility.Collapsed;
            _lastUiState = null;
            _lastHighlightMask = -1;
            Log($"schedule-updated eye={eye} sedentary={sedentary} hydration={hydration} rest={rest}");
        }
        else if (muted)
        {
            _chimes.Stop();
        }

        SettingsOverlay.Visibility = Visibility.Collapsed;
        SettingsErrorText.Text = string.Empty;
        Log($"settings-saved eye={eye} sedentary={sedentary} hydration={hydration} rest={rest} " +
            $"volume={volume} muted={muted} scheduleChanged={scheduleChanged}");
        UpdateUi(force: true);
    }

    private static bool TryReadMinutes(TextBox box, out int value)
    {
        value = 0;
        var text = box.Text.Trim();
        return int.TryParse(
                   text,
                   System.Globalization.NumberStyles.None,
                   System.Globalization.CultureInfo.InvariantCulture,
                   out value) &&
               value is >= 1 and <= 600;
    }

    // ---------------------------------------------------------------------
    // Built-in UI smoke test (developer hook: --autotest <directory>)
    // Drives the real WPF window, timers and animations, then renders PNGs.
    // ---------------------------------------------------------------------

    private async Task RunUiSmokeTestAsync()
    {
        var outputDirectory = _autoTestDirectory!;
        Directory.CreateDirectory(outputDirectory);
        var report = new List<string>();
        var passed = true;

        void Check(bool condition, string name)
        {
            report.Add((condition ? "PASS  " : "FAIL  ") + name);
            Log($"autotest {(condition ? "PASS" : "FAIL")} {name}");
            if (!condition) passed = false;
        }

        static void RaiseClick(Button button)
        {
            // Raises the very same Click routed event that a mouse click on the button raises.
            if (button.IsEnabled)
                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        try
        {
            await Task.Delay(700);
            CaptureSnapshot(Path.Combine(outputDirectory, "01-ready.png"));
            Check(_engine.State == TimerRunState.Ready, "初始状态为待机");
            Check(!IsActive, "启动时不抢占当前焦点");
            Check(MainCountdown.Text == "00:12", "演示模式初始大字为 00:12");
            Check(EyeTime.Text == "00:12" && SedentaryTime.Text == "00:24" && HydrationTime.Text == "00:36",
                "演示模式三行倒计时为 00:12 / 00:24 / 00:36");
            Check(DemoBadge.Visibility == Visibility.Visible, "演示模式徽标可见");
            Check(ElapsedText.Text == "本次已专注 00:00", "初始已专注为 00:00");
            Check(ResetButton.IsEnabled == false, "待机时重置按钮禁用");
            Check(Math.Abs(Width - 404) < 0.1 && Math.Abs(Height - 380) < 0.1,
                "窗口采用紧凑尺寸 404 × 380");
            Check(Math.Abs(Card.ActualWidth - 368) < 0.1 && Math.Abs(Card.ActualHeight - 344) < 0.1,
                "卡片紧凑排布为 368 × 344");
            Check(IsButtonHittable(PinButton) && IsButtonHittable(SoundButton) &&
                  IsButtonHittable(SettingsButton) && IsButtonHittable(MinimizeButton) &&
                  IsButtonHittable(CloseButton) &&
                  IsButtonHittable(MainButton) && IsButtonHittable(ResetButton),
                "七个按钮中心的最上层命中元素都属于按钮本身");
            Check(!ShouldStartDrag(PinIcon) && !ShouldStartDrag(SoundIcon) &&
                  !ShouldStartDrag(SettingsButton) && !ShouldStartDrag(MinimizeButton) &&
                  !ShouldStartDrag(CloseButton) &&
                  !ShouldStartDrag(MainButtonText) && !ShouldStartDrag(ResetButton),
                "所有按钮及其内容都不会触发整窗拖动");
            Check(ShouldStartDrag(CharacterHost) && ShouldStartDrag(EyeRow),
                "角色与提醒行仍可拖动窗口");

            RaiseClick(MainButton);
            await Task.Delay(1500);
            Check(_engine.State == TimerRunState.Running, "点击开始后进入专注中");
            Check(_engine.Elapsed > TimeSpan.FromSeconds(1.2), "开始后已专注时间真实推进");
            Check(MainCountdown.Text != "00:12", "运行后主倒计时开始减少");
            CaptureSnapshot(Path.Combine(outputDirectory, "02-running.png"));

            RaiseClick(MainButton);
            await Task.Delay(250);
            var pausedEye = _engine.EyeCareRemaining;
            var pausedElapsed = _engine.Elapsed;
            Check(_engine.State == TimerRunState.Paused, "再次点击后暂停");
            await Task.Delay(1100);
            Check(Math.Abs((_engine.EyeCareRemaining - pausedEye).TotalMilliseconds) < 5,
                "暂停期间倒计时不减少");
            Check(Math.Abs((_engine.Elapsed - pausedElapsed).TotalMilliseconds) < 5,
                "暂停期间已专注不增加");
            CaptureSnapshot(Path.Combine(outputDirectory, "03-paused.png"));

            RaiseClick(MainButton);
            Check(await WaitUntilAsync(() => _engine.State == TimerRunState.Resting, 16000),
                "恢复后自动触发第一次提醒");
            await Task.Delay(650);

            var active = _engine.ActiveReminders.ToArray();
            Check(active.Length > 0 && active[0] == ReminderKind.EyeCare, "第一次提醒为护眼");
            Check(_engine.RestRemaining > TimeSpan.Zero && _engine.RestRemaining <= TimeSpan.FromSeconds(6.1),
                "提醒后进入演示休息倒计时");
            Check(BubbleHost.Visibility == Visibility.Visible, "提醒气泡已显示");
            Check(BubbleHost.Opacity > 0.9, "提醒气泡淡入完成");
            Check(MainCountdown.Text == FormatClock(_engine.RestRemaining), "大字显示休息倒计时");
            Check(StatusText.Text == "休息一下", "状态胶囊显示休息一下");
            Check(MainButton.IsEnabled == false, "休息中主按钮禁用");
            Check(MainButtonText.Text == "休息中", "休息中主按钮文案简短且不溢出");
            Check(NextCaption.Text == "稍后自动继续", "说明文案提示稍后自动继续");
            Check(!IsActive, "提醒弹出时不抢占当前焦点");
            CaptureSnapshot(Path.Combine(outputDirectory, "04-resting.png"));

            var restElapsedBefore = _engine.Elapsed;
            var restBefore = _engine.RestRemaining;
            await Task.Delay(900);
            Check(Math.Abs((_engine.Elapsed - restElapsedBefore).TotalMilliseconds) < 5,
                "休息期间已专注不会增加");
            Check(_engine.RestRemaining < restBefore, "休息倒计时真实减少");

            var elapsedAtReminder = _engine.Elapsed;
            Check(await WaitUntilAsync(() => _engine.State == TimerRunState.Running, 9000),
                "休息结束后自动继续计时");
            await Task.Delay(500);
            Check(_engine.RestRemaining == TimeSpan.Zero, "休息倒计时清零");
            Check(_engine.Elapsed > elapsedAtReminder, "继续后已专注继续推进");
            Check(MainButton.IsEnabled, "继续后主按钮恢复可用");
            Check(StatusText.Text == "专注中", "继续后状态回到专注中");
            Check(MainCountdown.Text != "00:00", "继续后大字不再显示休息倒计时");
            Check(BubbleHost.Visibility != Visibility.Visible, "继续后旧提醒气泡已收起");
            CaptureSnapshot(Path.Combine(outputDirectory, "05-resumed.png"));

            RaiseClick(ResetButton);
            await Task.Delay(450);
            Check(_engine.State == TimerRunState.Ready, "重置回到待机");
            Check(MainCountdown.Text == "00:12" && EyeTime.Text == "00:12" &&
                  SedentaryTime.Text == "00:24" && HydrationTime.Text == "00:36",
                "重置后恢复演示模式的 12 / 24 / 36 秒");
            Check(BubbleHost.Visibility != Visibility.Visible, "重置后提醒气泡收起");
            Check(ResetButton.IsEnabled == false, "重置后重置按钮禁用");
            CaptureSnapshot(Path.Combine(outputDirectory, "06-reset.png"));

            Check(_tray is not null, "系统托盘图标已创建");
            Check(Card.ContextMenu is not null, "右键菜单已创建");
            var soundDirectory = Path.Combine(SettingsStore.DataDirectory, "sounds-v5");
            var expectedSounds = ChimePlayer.SoundFiles;
            Check(Directory.Exists(soundDirectory) && expectedSounds.Length == 10 &&
                  expectedSounds.All(name => File.Exists(Path.Combine(soundDirectory, name))),
                "十段音频（7 段音效 + 3 条语音）均已释放到新的 sounds-v5 缓存目录");
            Check(new FileInfo(Path.Combine(soundDirectory, "eye.wav")).Length == 529244 &&
                  new FileInfo(Path.Combine(soundDirectory, "water.wav")).Length == 529244 &&
                  ChimePlayer.VoiceFiles.All(name => new FileInfo(Path.Combine(soundDirectory, name)).Length == 529244),
                "护眼、喝水与三条语音均为 3.000 秒（132,300 帧 / 529,244 字节）");
            Check(ChimePlayer.VoiceFileFor(ReminderKind.EyeCare) == "护眼.wav" &&
                  ChimePlayer.VoiceFileFor(ReminderKind.Sedentary) == "久坐.wav" &&
                  ChimePlayer.VoiceFileFor(ReminderKind.Hydration) == "喝水.wav",
                "三条语音按护眼、久坐、喝水命名并映射到对应提醒");
            Check(ChimePlayer.AudioSequenceFor(new[] { ReminderKind.EyeCare })
                      .SequenceEqual(new[] { "eye.wav", "护眼.wav" }) &&
                  ChimePlayer.AudioSequenceFor(new[] { ReminderKind.Sedentary })
                      .SequenceEqual(new[] { "sedentary.wav", "久坐.wav" }) &&
                  ChimePlayer.AudioSequenceFor(new[] { ReminderKind.Hydration })
                      .SequenceEqual(new[] { "water.wav", "喝水.wav" }) &&
                  ChimePlayer.AudioSequenceFor(new[] { ReminderKind.EyeCare, ReminderKind.Hydration })
                      .SequenceEqual(new[] { "combo_eye_water.wav", "护眼.wav", "喝水.wav" }) &&
                  ChimePlayer.AudioSequenceFor(new[] { ReminderKind.EyeCare, ReminderKind.Sedentary, ReminderKind.Hydration })
                      .SequenceEqual(new[] { "combo_all.wav", "护眼.wav", "久坐.wav", "喝水.wav" }),
                "音频顺序为现有音效在前、对应语音紧接在后，组合提醒包含全部对应语音");
            Check(ChimePlayer.FileFor(new[] { ReminderKind.EyeCare }) == "eye.wav" &&
                  ChimePlayer.FileFor(new[] { ReminderKind.Sedentary }) == "sedentary.wav" &&
                  ChimePlayer.FileFor(new[] { ReminderKind.Hydration }) == "water.wav" &&
                  ChimePlayer.FileFor(new[] { ReminderKind.EyeCare, ReminderKind.Sedentary }) == "combo_eye_sedentary.wav" &&
                  ChimePlayer.FileFor(new[] { ReminderKind.EyeCare, ReminderKind.Hydration }) == "combo_eye_water.wav" &&
                  ChimePlayer.FileFor(new[] { ReminderKind.Sedentary, ReminderKind.Hydration }) == "combo_sedentary_water.wav" &&
                  ChimePlayer.FileFor(new[] { ReminderKind.EyeCare, ReminderKind.Sedentary, ReminderKind.Hydration }) == "combo_all.wav",
                "护眼风铃、久坐原声、喝水倒水声及四种组合提醒的映射正确");
            var extractedSedentaryHash = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(
                    File.ReadAllBytes(Path.Combine(soundDirectory, "sedentary.wav"))));
            Check(extractedSedentaryHash == "A59FD00596A9FEB9F4855DC6987CADF12C860598EFB4BFE1E8A5F7F0282989FF",
                "久坐提醒音效与上一版保持字节级一致");

            var mutedBefore = _settings.Muted;
            RaiseClick(SoundButton);
            Check(_settings.Muted != mutedBefore, "提示音静音开关可切换");
            Check((string)SoundButton.ToolTip == (_settings.Muted ? "恢复提示音" : "静音提示音"),
                "静音按钮提示文案同步");
            RaiseClick(SoundButton);
            Check(_settings.Muted == mutedBefore, "提示音状态可以恢复");

            var topmostBefore = _settings.Topmost;
            RaiseClick(PinButton);
            Check(Topmost == !topmostBefore, "窗口置顶开关可切换");
            RaiseClick(PinButton);
            Check(Topmost == topmostBefore, "窗口置顶状态可以恢复");

            RaiseClick(MinimizeButton);
            await Task.Delay(320);
            Check(IsVisible && WindowState == WindowState.Minimized && ShowInTaskbar,
                "最小化按钮将窗口正常最小化到任务栏");
            Check(_tray is not null, "任务栏最小化后托盘图标仍已创建");
            ShowFromTray();
            await Task.Delay(420);
            Check(IsVisible && WindowState == WindowState.Normal, "从任务栏或托盘召回后窗口恢复正常");

            var trayHintBefore = _settings.TrayHintShown;
            HideToTray();
            await Task.Delay(320);
            Check(!IsVisible, "托盘菜单的“隐藏到托盘”仍可将窗口收进托盘");
            ShowFromTray();
            await Task.Delay(420);
            Check(IsVisible && WindowState == WindowState.Normal, "从托盘可重新显示被隐藏的窗口");
            _settings.TrayHintShown = trayHintBefore;
            SaveSettings();

            // Settings sheet: time editing, master volume, audition and persistence.
            RaiseClick(SettingsButton);
            await Task.Delay(160);
            Check(SettingsOverlay.Visibility == Visibility.Visible, "时间与声音设置面板已打开");
            Check(EyeMinutesBox.Text == "20" && SedentaryMinutesBox.Text == "40" &&
                  HydrationMinutesBox.Text == "50" && RestMinutesBox.Text == "1",
                "设置面板载入默认 20 / 40 / 50 / 1 分钟");
            Check((int)Math.Round(VolumeSlider.Value) == 80 && VolumeValueText.Text == "80%",
                "设置面板载入默认音量 80%");
            Check(MuteCheckBox.IsChecked == false, "设置面板载入默认未静音");
            Check(IsButtonHittable(SettingsSaveButton) && IsButtonHittable(SettingsCancelButton) &&
                  IsButtonHittable(SettingsCloseButton) && IsButtonHittable(AuditionEyeButton) &&
                  IsButtonHittable(AuditionSedentaryButton) && IsButtonHittable(AuditionHydrationButton),
                "设置面板的保存、取消、关闭和三个试听按钮均可命中");
            Check(IsElementHittable(EyeMinutesBox) && IsElementHittable(VolumeSlider) &&
                  IsElementHittable(MuteCheckBox),
                "时间输入框、音量滑块与静音复选框中心未被遮挡");
            Check(!ShouldStartDrag(EyeMinutesBox) && !ShouldStartDrag(VolumeSlider) &&
                  !ShouldStartDrag(MuteCheckBox) && !ShouldStartDrag(SettingsSaveButton) &&
                  ShouldStartDrag(SettingsOverlay),
                "设置面板内的输入框、滑块、复选框与按钮不会触发拖动");

            EyeMinutesBox.Text = "0";
            RaiseClick(SettingsSaveButton);
            await Task.Delay(120);
            Check(SettingsOverlay.Visibility == Visibility.Visible &&
                  SettingsErrorText.Text.Contains("1–600", StringComparison.Ordinal) &&
                  _engine.Schedule.EyeCareInterval == TimeSpan.FromSeconds(12),
                "非法时间（0 分钟）被拒绝且不改变当前计划");

            EyeMinutesBox.Text = "1";
            SedentaryMinutesBox.Text = "2";
            HydrationMinutesBox.Text = "3";
            RestMinutesBox.Text = "1";
            VolumeSlider.Value = 35;
            await Task.Delay(40);
            Check(VolumeValueText.Text == "35%", "调整音量滑块时百分比实时同步");
            RaiseClick(AuditionEyeButton);
            await Task.Delay(160);
            Check(_chimes.LastPlaySucceeded && _chimes.LastVolumePercent == 35 &&
                  Path.GetFileName(_chimes.LastPlayedFile ?? string.Empty) == "bundle-1-35.wav",
                "试听按钮以当前 35% 音量播放护眼音效 + 语音的组合包");
            Check(_chimes.LastPlayedFile is not null && File.Exists(_chimes.LastPlayedFile) &&
                  new FileInfo(_chimes.LastPlayedFile).Length > 600000,
                "试听播放包已生成并包含音效与语音两段内容");

            RaiseClick(SettingsSaveButton);
            await Task.Delay(260);
            Check(SettingsOverlay.Visibility == Visibility.Collapsed, "保存后设置面板关闭并返回主界面");
            Check(_engine.State == TimerRunState.Ready &&
                  _engine.Schedule.EyeCareInterval == TimeSpan.FromMinutes(1) &&
                  _engine.Schedule.SedentaryInterval == TimeSpan.FromMinutes(2) &&
                  _engine.Schedule.HydrationInterval == TimeSpan.FromMinutes(3) &&
                  _engine.Schedule.RestDuration == TimeSpan.FromMinutes(1),
                "保存自定义时间后按 1 / 2 / 3 分钟与 1 分钟休息重建计时");
            Check(MainCountdown.Text == "01:00" && EyeTime.Text == "01:00" &&
                  SedentaryTime.Text == "02:00" && HydrationTime.Text == "03:00",
                "主界面倒计时立即显示新时间 01:00 / 02:00 / 03:00");
            Check(DemoBadge.Visibility != Visibility.Visible, "保存自定义时间后退出演示徽标");
            Check(_settings.Volume == 35 && _settings.EyeMinutes == 1 && _settings.SedentaryMinutes == 2 &&
                  _settings.HydrationMinutes == 3 && _settings.RestMinutes == 1,
                "设置对象写入新时间与 35% 音量");
            var reloadedSettings = SettingsStore.Load();
            Check(reloadedSettings.EyeMinutes == 1 && reloadedSettings.SedentaryMinutes == 2 &&
                  reloadedSettings.HydrationMinutes == 3 && reloadedSettings.RestMinutes == 1 &&
                  reloadedSettings.Volume == 35,
                "新时间与音量已持久化到 settings.json");
            RaiseClick(MainButton);
            await Task.Delay(1250);
            Check(_engine.State == TimerRunState.Running && _engine.Elapsed > TimeSpan.FromSeconds(0.9) &&
                  _engine.EyeCareRemaining < TimeSpan.FromMinutes(1),
                "应用新时间后可按新的 1 分钟间隔正常运行计时");
            RaiseClick(ResetButton);
            await Task.Delay(220);

            RaiseClick(SettingsButton);
            await Task.Delay(140);
            Check(EyeMinutesBox.Text == "1" && SedentaryMinutesBox.Text == "2" &&
                  HydrationMinutesBox.Text == "3" && RestMinutesBox.Text == "1" &&
                  (int)Math.Round(VolumeSlider.Value) == 35 && VolumeValueText.Text == "35%" &&
                  MuteCheckBox.IsChecked == false,
                "重新打开设置面板显示已保存的 1 / 2 / 3 / 1 分钟与 35% 音量");
            VolumeSlider.Value = 90;
            EyeMinutesBox.Text = "9";
            RaiseClick(SettingsCancelButton);
            await Task.Delay(120);
            Check(SettingsOverlay.Visibility != Visibility.Visible && _settings.EyeMinutes == 1 &&
                  _settings.Volume == 35,
                "取消按钮不会保存未提交的修改");

            RaiseClick(SettingsButton);
            await Task.Delay(140);
            MuteCheckBox.IsChecked = true;
            MuteCheckBox.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            RaiseClick(SettingsSaveButton);
            await Task.Delay(160);
            Check(SettingsOverlay.Visibility != Visibility.Visible && _settings.Muted,
                "设置面板中的静音复选框可保存静音状态");
            RaiseClick(SoundButton);
            await Task.Delay(80);
            Check(!_settings.Muted, "右上角静音按钮与设置状态保持同步");
        }
        catch (Exception ex)
        {
            passed = false;
            report.Add("EXCEPTION  " + ex);
            Log("autotest-exception " + ex);
        }

        report.Add(string.Empty);
        report.Add(passed ? "RESULT: PASS" : "RESULT: FAIL");
        try { File.WriteAllLines(Path.Combine(outputDirectory, "autotest.txt"), report); }
        catch { /* report is a debug artifact */ }
        Log(passed ? "autotest-complete PASS" : "autotest-complete FAIL");

        await Task.Delay(160);
        Close();
    }

    /// <summary>Renders production-schedule preview images without waiting for a real reminder.</summary>
    private async Task RunUiPreviewAsync()
    {
        var outputDirectory = _previewDirectory!;
        Directory.CreateDirectory(outputDirectory);
        try
        {
            await Task.Delay(750);
            CaptureSnapshot(Path.Combine(outputDirectory, "preview-ready.png"));
            ToggleTimer();
            await Task.Delay(2300);
            CaptureSnapshot(Path.Combine(outputDirectory, "preview-running.png"));
            ToggleTimer();
            await Task.Delay(450);
            CaptureSnapshot(Path.Combine(outputDirectory, "preview-paused.png"));
            OpenSettings();
            await Task.Delay(320);
            CaptureSnapshot(Path.Combine(outputDirectory, "preview-settings.png"));
            CloseSettings();
            ResetTimer();
            await Task.Delay(220);
        }
        catch (Exception ex)
        {
            Log("preview-exception " + ex);
        }

        await Task.Delay(120);
        Close();
    }

    private static async Task<bool> WaitUntilAsync(Func<bool> condition, int timeoutMs)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < timeoutMs)
        {
            if (condition()) return true;
            await Task.Delay(50);
        }
        return condition();
    }

    private void CaptureSnapshot(string filePath)
    {
        Root.UpdateLayout();
        var width = (int)Math.Round(Root.ActualWidth * 2.5);
        var height = (int)Math.Round(Root.ActualHeight * 2.5);
        if (width < 2 || height < 2) return;

        var bitmap = new RenderTargetBitmap(width, height, 240, 240, PixelFormats.Pbgra32);
        bitmap.Render(Root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(filePath);
        encoder.Save(stream);
    }

    // ---------------------------------------------------------------------
    // Tray, tooltip and right-click menu
    // ---------------------------------------------------------------------

    private void SetupTray()
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/tray.ico", UriKind.Absolute));
            if (resource is null) return;

            _trayIconStream = new MemoryStream();
            using (resource.Stream) resource.Stream.CopyTo(_trayIconStream);
            _trayIconStream.Position = 0;

            var icon = new System.Drawing.Icon(_trayIconStream);
            _tray = new TrayService(icon);
            _tray.ShowRequested += ShowFromTray;
            _tray.HideRequested += HideToTray;
            _tray.ToggleTimerRequested += ToggleTimer;
            _tray.ToggleMuteRequested += ToggleMute;
            _tray.ToggleTopmostRequested += ToggleTopmost;
            _tray.ExitRequested += Close;
            _tray.MenuOpening += RefreshTrayContent;
        }
        catch (Exception ex)
        {
            _tray?.Dispose();
            _tray = null;
            Log($"tray-setup-failed {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void UpdateTray(bool force)
    {
        if (_disposed || _tray is null) return;
        var bucket = Environment.TickCount64 / 1000;
        if (!force && bucket == _lastTrayRefreshSecond) return;
        _lastTrayRefreshSecond = bucket;
        RefreshTrayContent();
    }

    private void RefreshTrayContent()
    {
        if (_disposed || _tray is null) return;

        var state = _engine.State;
        var main = FormatClock(state == TimerRunState.Resting
            ? _engine.RestRemaining
            : _engine.TimeUntilNextReminder);

        string tooltip;
        string toggleText;
        switch (state)
        {
            case TimerRunState.Running:
                tooltip = $"鲸鱼专注 · {ReminderCopy.NextCaption(_engine.NextReminder)} {main}";
                toggleText = "暂停一下";
                break;
            case TimerRunState.Paused:
                tooltip = $"鲸鱼专注 · 已暂停 · {ReminderCopy.NextCaption(_engine.NextReminder)} {main}";
                toggleText = "继续专注";
                break;
            case TimerRunState.Resting:
                tooltip = $"鲸鱼专注 · 休息中 {main}";
                toggleText = "休息中";
                break;
            default:
                tooltip = "鲸鱼专注 · 点击开始计时";
                toggleText = "开始计时";
                break;
        }

        _tray.UpdateContent(IsVisible, toggleText, _settings.Muted, _settings.Topmost, tooltip);
    }

    private void BuildContextMenu()
    {
        var menu = new ContextMenu();

        _menuVisibility = new MenuItem { Header = "隐藏到托盘" };
        _menuVisibility.Click += (_, _) =>
        {
            if (IsVisible) HideToTray();
            else ShowFromTray();
        };

        _menuToggle = new MenuItem { Header = "开始计时" };
        _menuToggle.Click += (_, _) => ToggleTimer();

        _menuMute = new MenuItem { Header = "静音提示音" };
        _menuMute.Click += (_, _) => ToggleMute();

        _menuTopmost = new MenuItem { Header = "窗口置顶" };
        _menuTopmost.Click += (_, _) => ToggleTopmost();

        var settings = new MenuItem { Header = "时间与声音设置…" };
        settings.Click += (_, _) => OpenSettings();

        var reset = new MenuItem { Header = "重置计时" };
        reset.Click += (_, _) => ResetTimer();

        var exit = new MenuItem { Header = "退出鲸鱼专注" };
        exit.Click += (_, _) => Close();

        menu.Items.Add(_menuVisibility);
        menu.Items.Add(_menuToggle);
        menu.Items.Add(new Separator());
        menu.Items.Add(_menuMute);
        menu.Items.Add(_menuTopmost);
        menu.Items.Add(settings);
        menu.Items.Add(new Separator());
        menu.Items.Add(reset);
        menu.Items.Add(exit);
        menu.Opened += (_, _) => RefreshMenuStates();

        Card.ContextMenu = menu;
    }

    private void RefreshMenuStates()
    {
        if (_menuVisibility is null || _menuToggle is null || _menuMute is null || _menuTopmost is null) return;

        _menuVisibility.Header = IsVisible ? "隐藏到托盘" : "显示鲸鱼专注";
        _menuToggle.Header = _engine.State switch
        {
            TimerRunState.Running => "暂停一下",
            TimerRunState.Resting => "休息中",
            TimerRunState.Paused => "继续专注",
            _ => "开始计时",
        };
        _menuToggle.IsEnabled = _engine.State != TimerRunState.Resting;
        _menuMute.IsChecked = _settings.Muted;
        _menuMute.Header = _settings.Muted ? "已静音（点击恢复声音）" : "静音提示音";
        _menuTopmost.IsChecked = _settings.Topmost;
    }
}
