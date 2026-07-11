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
}

internal sealed class ToolInput
{
    [JsonPropertyName("command")] public string? Command { get; set; }
    [JsonPropertyName("file_path")] public string? FilePath { get; set; }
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

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(HookInput))]
[JsonSerializable(typeof(SpoolOut))]
internal partial class BeaconJsonContext : System.Text.Json.Serialization.JsonSerializerContext
{
}
