using System.Collections.Generic;
using System.Linq;
using WhaleFocus.Core;

namespace WhaleFocus.Services;

/// <summary>All reminder wording lives here so the UI and tests share one voice.</summary>
public static class ReminderCopy
{
    public static string Name(ReminderKind kind) => kind switch
    {
        ReminderKind.EyeCare => "护眼",
        ReminderKind.Sedentary => "久坐",
        ReminderKind.Hydration => "喝水",
        _ => "健康",
    };

    public static string NextCaption(ReminderKind kind) => $"距{Name(kind)}提醒";

    /// <summary>Short enough for the compact card; the highlighted row and bubble already say why.</summary>
    public static string RestCaption => "稍后自动继续";

    public static string Bubble(IReadOnlyList<ReminderKind> kinds)
    {
        var eye = kinds.Contains(ReminderKind.EyeCare);
        var sit = kinds.Contains(ReminderKind.Sedentary);
        var water = kinds.Contains(ReminderKind.Hydration);

        if (eye && sit && water) return "喝口水，起来走走，看看远方吧～";
        if (eye && sit) return "眼睛和身体都想歇一歇啦～";
        if (eye && water) return "喝口水，顺便让眼睛歇一歇吧～";
        if (sit && water) return "喝口水，再起来活动一下吧～";
        if (eye) return "眼睛累啦，看看远处休息一下吧～";
        if (sit) return "坐太久啦，起来伸个懒腰吧～";
        if (water) return "该喝口水啦，补充一下水分吧～";
        return "休息一下吧～";
    }
}
