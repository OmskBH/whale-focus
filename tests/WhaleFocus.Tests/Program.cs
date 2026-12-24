using WhaleFocus.Core;

var tests = new List<(string Name, Action Run)>();
var passed = 0;

void Test(string name, Action run) => tests.Add((name, run));

void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

void Equal<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new Exception($"{label}: 期望 {expected}，实际 {actual}");
}

void Near(TimeSpan expected, TimeSpan actual, string label)
{
    if (TimeSpan.FromMilliseconds(Math.Abs((expected - actual).TotalMilliseconds)) > TimeSpan.FromMilliseconds(1.1))
        throw new Exception($"{label}: 期望 {expected}，实际 {actual}");
}

static TimeSpan minutes(double value) => TimeSpan.FromMinutes(value);
static TimeSpan seconds(double value) => TimeSpan.FromSeconds(value);

Test("初始状态使用 20 / 40 / 50 分钟并处于待机", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    Equal(TimerRunState.Ready, e.State, "状态");
    Equal(minutes(20), e.EyeCareRemaining, "护眼余额");
    Equal(minutes(40), e.SedentaryRemaining, "久坐余额");
    Equal(minutes(50), e.HydrationRemaining, "喝水余额");
    Equal(TimeSpan.Zero, e.Elapsed, "已专注");
    Equal(ReminderKind.EyeCare, e.NextReminder, "下一次提醒");
    Check(!e.Pause(), "待机时不应能手动暂停");
});

Test("开始计时后 20 分钟触发护眼提醒", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    Check(e.Start(), "开始应成功");
    Equal(TimerRunState.Running, e.State, "状态");
    var before = e.Advance(minutes(19) + seconds(59));
    Check(!before.HasReminder && !before.RestEnded, "19:59 前不应提醒");
    Near(seconds(1), e.EyeCareRemaining, "护眼剩余 1 秒");

    var fire = e.Advance(seconds(1));
    Check(fire.HasReminder, "20:00 应提醒");
    Equal(1, fire.Triggered.Count, "提醒数量");
    Equal(ReminderKind.EyeCare, fire.Triggered[0], "提醒类型");
    Equal(TimerRunState.Resting, e.State, "提醒后进入休息");
    Near(seconds(60), e.RestRemaining, "休息 1 分钟");
    Near(minutes(20), e.EyeCareRemaining, "护眼倒计时重置");
    Near(minutes(20), e.Elapsed, "已专注 20 分钟");
    Equal(ReminderKind.EyeCare, e.ActiveReminders[0], "当前提醒类型");
    Check(!e.Start(), "休息中不能重复启动");
    Check(!e.Pause(), "休息中不能手动暂停");
});

Test("提醒后暂停 60 秒，期间不推进任何计时，结束后自动继续", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    e.Start();
    e.Advance(minutes(20));
    Check(e.State == TimerRunState.Resting, "应进入休息");
    var sitBefore = e.SedentaryRemaining;
    var waterBefore = e.HydrationRemaining;
    var elapsedBefore = e.Elapsed;

    var tick = e.Advance(seconds(59));
    Check(!tick.RestEnded && !tick.HasReminder, "59 秒时仍在休息");
    Equal(TimerRunState.Resting, e.State, "59 秒时状态");
    Near(seconds(1), e.RestRemaining, "休息余额");
    Equal(sitBefore, e.SedentaryRemaining, "休息时久坐倒计时不动");
    Equal(waterBefore, e.HydrationRemaining, "休息时喝水倒计时不动");
    Equal(elapsedBefore, e.Elapsed, "休息时已专注不增加");

    var done = e.Advance(seconds(1));
    Check(done.RestEnded && !done.HasReminder, "休息结束事件");
    Equal(TimerRunState.Running, e.State, "休息结束自动继续");
    Near(minutes(20), e.EyeCareRemaining, "继续后护眼仍为 20 分钟");
    Near(minutes(20), e.SedentaryRemaining, "继续后久坐剩余 20 分钟");
    Near(minutes(30), e.HydrationRemaining, "继续后喝水剩余 30 分钟");
    Equal(0, e.ActiveReminders.Count, "提醒高亮清除");
});

Test("第 40 分钟同时触发护眼与久坐，合并为一条组合提醒", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    e.Start();
    e.Advance(minutes(20));
    e.Advance(seconds(60));
    var result = e.Advance(minutes(20));
    Equal(2, result.Triggered.Count, "组合提醒数量");
    Equal(ReminderKind.EyeCare, result.Triggered[0], "组合提醒第一项");
    Equal(ReminderKind.Sedentary, result.Triggered[1], "组合提醒第二项");
    Equal(TimerRunState.Resting, e.State, "组合提醒后休息");
    Near(seconds(60), e.RestRemaining, "组合提醒休息时长");
    Near(minutes(10), e.HydrationRemaining, "喝水倒计时剩 10 分钟");
    Near(minutes(40), e.Elapsed, "已专注 40 分钟");

    e.Advance(seconds(60));
    var last = e.Advance(minutes(10));
    Equal(1, last.Triggered.Count, "喝水提醒数量");
    Equal(ReminderKind.Hydration, last.Triggered[0], "喝水提醒类型");
    Equal(TimerRunState.Resting, e.State, "喝水后休息");
    Near(minutes(50), e.Elapsed, "三次提醒后已专注 50 分钟");
});

Test("手动暂停期间不计时，继续后从暂停处接续", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    e.Start();
    e.Advance(minutes(5));
    Check(e.Pause(), "暂停应成功");
    Equal(TimerRunState.Paused, e.State, "暂停状态");
    var frozenEye = e.EyeCareRemaining;
    var frozenElapsed = e.Elapsed;
    var ignored = e.Advance(minutes(10));
    Check(!ignored.HasReminder && !ignored.RestEnded, "暂停时没有事件");
    Equal(frozenEye, e.EyeCareRemaining, "暂停时不扣减");
    Equal(frozenElapsed, e.Elapsed, "暂停时不增加专注");
    Check(e.Start(), "继续应成功");
    Check(!e.Start(), "运行中再次开始应无效");
    e.Advance(minutes(1));
    Near(minutes(6), e.Elapsed, "继续后累计 6 分钟");
    Near(minutes(14), e.EyeCareRemaining, "护眼剩余 14 分钟");
});

Test("每 250ms 小步推进 20 分钟无累计漂移", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    e.Start();
    var step = TimeSpan.FromMilliseconds(250);
    var reminders = new List<ReminderKind>();
    for (var i = 0; i < 4800; i++)
    {
        var r = e.Advance(step);
        if (r.HasReminder) reminders.AddRange(r.Triggered);
    }
    Equal(1, reminders.Count, "小步推进提醒次数");
    Equal(ReminderKind.EyeCare, reminders[0], "小步推进提醒类型");
    Equal(TimerRunState.Resting, e.State, "小步推进后休息");
    Near(minutes(20), e.Elapsed, "小步推进已专注 20 分钟");
    Near(seconds(60), e.RestRemaining, "小步推进后休息满 60 秒");
});

Test("大时间增量会按顺序完整消耗：提醒→休息→继续", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    e.Start();
    var result = e.Advance(minutes(30));
    Equal(1, result.Triggered.Count, "30 分钟内一次提醒");
    Check(result.RestEnded, "30 分钟内休息已结束");
    Equal(TimerRunState.Running, e.State, "30 分钟后运行中");
    Near(minutes(29), e.Elapsed, "30 分钟扣除 1 分钟休息");
    Near(minutes(11), e.EyeCareRemaining, "护眼剩 11 分钟");
    Near(minutes(11), e.SedentaryRemaining, "久坐剩 11 分钟");
    Near(minutes(21), e.HydrationRemaining, "喝水剩 21 分钟");
});

Test("重置会清空计时、休息和提醒高亮", () =>
{
    var e = new TimerEngine(TimerSchedule.Default);
    e.Start();
    e.Advance(minutes(20) + seconds(15));
    Check(e.State == TimerRunState.Resting, "先进入休息");
    e.Reset();
    Equal(TimerRunState.Ready, e.State, "重置状态");
    Equal(minutes(20), e.EyeCareRemaining, "重置护眼");
    Equal(minutes(40), e.SedentaryRemaining, "重置久坐");
    Equal(minutes(50), e.HydrationRemaining, "重置喝水");
    Equal(TimeSpan.Zero, e.RestRemaining, "重置休息");
    Equal(TimeSpan.Zero, e.Elapsed, "重置已专注");
    Equal(0, e.ActiveReminders.Count, "重置高亮");
    e.Advance(minutes(60));
    Equal(TimerRunState.Ready, e.State, "重置后不再走时");
});

Test("下一次提醒按最早到期的项目选择", () =>
{
    var e = new TimerEngine(new TimerSchedule(minutes(5), minutes(8), minutes(12), minutes(2)));
    e.Start();
    e.Advance(minutes(5) + minutes(2));
    Equal(TimerRunState.Running, e.State, "护眼提醒休息结束");
    Equal(ReminderKind.Sedentary, e.NextReminder, "继续后下一次为久坐");
    e.Advance(minutes(3) + minutes(2));
    Equal(TimerRunState.Running, e.State, "久坐提醒休息结束");
    Equal(ReminderKind.EyeCare, e.NextReminder, "随后下一次为护眼");
});

Test("非法配置被拒绝", () =>
{
    var threw = false;
    try
    {
        _ = new TimerEngine(new TimerSchedule(TimeSpan.Zero, minutes(40), minutes(50), minutes(1)));
    }
    catch (ArgumentOutOfRangeException)
    {
        threw = true;
    }
    Check(threw, "0 分钟间隔应被拒绝");
    threw = false;
    try
    {
        _ = new TimerEngine(new TimerSchedule(minutes(20), minutes(40), minutes(50), TimeSpan.Zero));
    }
    catch (ArgumentOutOfRangeException)
    {
        threw = true;
    }
    Check(threw, "0 秒休息应被拒绝");
});

foreach (var (name, run) in tests)
{
    try
    {
        run();
        passed++;
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"FAIL  {name}: {ex.Message}");
        Environment.ExitCode = 1;
    }
}

Console.WriteLine();
Console.WriteLine($"结果：{passed}/{tests.Count} 项通过");
return Environment.ExitCode;
