using System;

namespace Vigil.Sessions;

/// <summary>
/// DTO for a single <c>%LOCALAPPDATA%\Vigil\sessions\&lt;id&gt;.json</c> file, as written by the
/// beacon. Deserialized case-insensitively.
/// </summary>
public sealed class SpoolRecord
{
    public string? SessionId { get; set; }
    public string? Status { get; set; }
    public DateTimeOffset? StatusSince { get; set; }
    public string? Event { get; set; }
    public string? Cwd { get; set; }
    public string? TranscriptPath { get; set; }
    public string? Message { get; set; }
    public string? ToolName { get; set; }
    public string? ToolDetail { get; set; }

    /// <summary>Owning claude.exe PID and its creation FILETIME (as a string), for liveness.</summary>
    public int? ClaudePid { get; set; }
    public string? ClaudeStartedAt { get; set; }
}
