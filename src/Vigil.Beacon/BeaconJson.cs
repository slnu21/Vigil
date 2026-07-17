using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Vigil.Beacon;

/// <summary>Hook JSON from stdin (snake_case). Only the fields the beacon needs.</summary>
internal sealed class HookInput
{
    [JsonPropertyName("session_id")] public string? SessionId { get; set; }
    [JsonPropertyName("transcript_path")] public string? TranscriptPath { get; set; }
    [JsonPropertyName("cwd")] public string? Cwd { get; set; }
    [JsonPropertyName("notification_type")] public string? NotificationType { get; set; }
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("tool_name")] public string? ToolName { get; set; }
    [JsonPropertyName("tool_input")] public ToolInput? ToolInput { get; set; }

    // Subagent events. Captured payloads confirm both are present on SubagentStart and SubagentStop,
    // and that session_id there is the PARENT session — so agent_id keys the child and session_id links it.
    [JsonPropertyName("agent_id")] public string? AgentId { get; set; }
    [JsonPropertyName("agent_type")] public string? AgentType { get; set; }

    // Only present on Stop and SubagentStop (NOT SubagentStart) — an authoritative snapshot of what is
    // still running. Stop fires every turn, which makes it a natural reaper for leaked subagent spools.
    [JsonPropertyName("background_tasks")] public List<BackgroundTask>? BackgroundTasks { get; set; }
}

internal sealed class ToolInput
{
    [JsonPropertyName("command")] public string? Command { get; set; }
    [JsonPropertyName("file_path")] public string? FilePath { get; set; }
}

/// <summary>One entry of <c>background_tasks</c>. <c>description</c> is the human-readable label.</summary>
internal sealed class BackgroundTask
{
    [JsonPropertyName("id")] public string? Id { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonPropertyName("agent_type")] public string? AgentType { get; set; }
}

/// <summary>Spool file the board reads (camelCase). Matches Vigil.Sessions.SpoolRecord.</summary>
internal sealed class SpoolOut
{
    public string? SessionId { get; set; }
    public string? Status { get; set; }
    public string? StatusSince { get; set; }
    public string? Event { get; set; }
    public string? Cwd { get; set; }
    public string? TranscriptPath { get; set; }
    public string? Message { get; set; }
    public string? ToolName { get; set; }
    public string? ToolDetail { get; set; }
    public int? ClaudePid { get; set; }
    public string? ClaudeStartedAt { get; set; }
}

/// <summary>
/// Subagent spool file the board reads (camelCase), one per live subagent, keyed by agent id.
/// <c>Description</c> only arrives via <c>background_tasks</c> (Stop/SubagentStop), so it starts null
/// and is filled in opportunistically; <c>AgentType</c> is the fallback label.
/// </summary>
internal sealed class SubagentOut
{
    public string? AgentId { get; set; }
    /// <summary>Parent session id — links this row under its session in the board.</summary>
    public string? SessionId { get; set; }
    public string? AgentType { get; set; }
    public string? Description { get; set; }
    public string? Status { get; set; }
    public string? StartedAt { get; set; }
    public string? Cwd { get; set; }
}

/// <summary>Statusline JSON from stdin (snake_case). Only the usage fields Vigil needs.</summary>
internal sealed class StatuslineInput
{
    [JsonPropertyName("session_id")] public string? SessionId { get; set; }
    [JsonPropertyName("context_window")] public SlContextWindow? ContextWindow { get; set; }
    [JsonPropertyName("rate_limits")] public SlRateLimits? RateLimits { get; set; }
}

internal sealed class SlContextWindow
{
    [JsonPropertyName("used_percentage")] public double? UsedPercentage { get; set; }
    [JsonPropertyName("total_input_tokens")] public long? TotalInputTokens { get; set; }
    [JsonPropertyName("total_output_tokens")] public long? TotalOutputTokens { get; set; }
    [JsonPropertyName("context_window_size")] public long? ContextWindowSize { get; set; }
}

internal sealed class SlRateLimits
{
    [JsonPropertyName("five_hour")] public SlRateWindow? FiveHour { get; set; }
    [JsonPropertyName("seven_day")] public SlRateWindow? SevenDay { get; set; }
}

internal sealed class SlRateWindow
{
    [JsonPropertyName("used_percentage")] public double? UsedPercentage { get; set; }
    // Claude Code sends resets_at as a Unix timestamp (seconds), not an ISO string.
    [JsonPropertyName("resets_at")] public long? ResetsAt { get; set; }
}

/// <summary>Usage file the board reads (camelCase). Matches Vigil.Sessions.UsageRecord.</summary>
internal sealed class UsageOut
{
    public string? SessionId { get; set; }
    public string? Ts { get; set; }
    public UsageContextOut? Context { get; set; }
    public UsageWindowOut? FiveHour { get; set; }
    public UsageWindowOut? SevenDay { get; set; }
}

internal sealed class UsageContextOut
{
    public double? UsedPercentage { get; set; }
    public long? TotalInputTokens { get; set; }
    public long? TotalOutputTokens { get; set; }
    public long? ContextWindowSize { get; set; }
}

internal sealed class UsageWindowOut
{
    public double? UsedPercentage { get; set; }
    public string? ResetsAt { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HookInput))]
[JsonSerializable(typeof(SpoolOut))]
[JsonSerializable(typeof(SubagentOut))]
[JsonSerializable(typeof(StatuslineInput))]
[JsonSerializable(typeof(UsageOut))]
internal partial class BeaconJsonContext : System.Text.Json.Serialization.JsonSerializerContext
{
}
