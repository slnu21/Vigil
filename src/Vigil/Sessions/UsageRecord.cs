using System;

namespace Vigil.Sessions;

/// <summary>
/// One usage spool file (<c>%LOCALAPPDATA%\Vigil\usage\&lt;id&gt;.json</c>), written by the beacon's
/// <c>--statusline</c> path from a statusline render. Carries the account-wide 5h/7d rate limits
/// and this session's exact context-window fill. camelCase; mirrors the beacon's <c>UsageOut</c>.
/// </summary>
public sealed class UsageRecord
{
    public string? SessionId { get; set; }
    public DateTimeOffset? Ts { get; set; }
    public UsageContext? Context { get; set; }
    public UsageWindow? FiveHour { get; set; }
    public UsageWindow? SevenDay { get; set; }
}

/// <summary>Exact context-window fill for one session (from statusline, not the tail heuristic).</summary>
public sealed class UsageContext
{
    public double? UsedPercentage { get; set; }
    public long? TotalInputTokens { get; set; }
    public long? TotalOutputTokens { get; set; }
    public long? ContextWindowSize { get; set; }
}

/// <summary>One rate-limit window (5-hour or 7-day): how much is used and when it resets.</summary>
public sealed class UsageWindow
{
    public double? UsedPercentage { get; set; }
    public DateTimeOffset? ResetsAt { get; set; }
}
