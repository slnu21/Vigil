using System;

namespace Vigil.Sessions;

/// <summary>Maps the spool status string to <see cref="SessionStatus"/> and to display metadata.</summary>
public static class SessionStatusInfo
{
    public static SessionStatus Parse(string? spoolValue) => spoolValue switch
    {
        "awaiting_permission" => SessionStatus.AwaitingPermission,
        "awaiting_input" => SessionStatus.AwaitingInput,
        "working" => SessionStatus.Working,
        "idle" => SessionStatus.Idle,
        "dead" => SessionStatus.Dead,
        _ => SessionStatus.Idle,
    };

    public static string Label(SessionStatus s) => s switch
    {
        SessionStatus.AwaitingPermission => "승인 대기",
        SessionStatus.AwaitingInput => "내 차례",
        SessionStatus.Working => "동작 중",
        SessionStatus.Idle => "유휴",
        SessionStatus.Dead => "종료됨",
        _ => "",
    };

    /// <summary>Resource-key suffix for the status brush (e.g. "Vigil.St.Permission").</summary>
    public static string ColorKey(SessionStatus s) => s switch
    {
        SessionStatus.AwaitingPermission => "Permission",
        SessionStatus.AwaitingInput => "Input",
        SessionStatus.Working => "Working",
        SessionStatus.Idle => "Idle",
        SessionStatus.Dead => "Dead",
        _ => "Idle",
    };

    /// <summary>Whether this status counts toward the "N need you" hero counter.</summary>
    public static bool NeedsUser(SessionStatus s) =>
        s is SessionStatus.AwaitingPermission or SessionStatus.AwaitingInput;

    /// <summary>Sprite clip name for this status (see each animal's manifest).</summary>
    public static string ClipName(SessionStatus s) => s switch
    {
        SessionStatus.Working => "working",
        SessionStatus.Idle => "idle",
        SessionStatus.AwaitingPermission or SessionStatus.AwaitingInput => "waiting",
        SessionStatus.Dead => "dead",
        _ => "idle",
    };

    /// <summary>"4:12" / "1:05:22" style elapsed formatting.</summary>
    public static string Elapsed(TimeSpan t)
    {
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        return t.TotalHours >= 1
            ? $"{(int)t.TotalHours}:{t.Minutes:D2}:{t.Seconds:D2}"
            : $"{t.Minutes}:{t.Seconds:D2}";
    }
}
