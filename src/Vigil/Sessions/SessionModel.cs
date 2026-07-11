using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace Vigil.Sessions;

/// <summary>
/// A live session shown as one card. Updated in place from successive <see cref="SpoolRecord"/>s
/// so the UI keeps a stable item (no flicker) as status changes.
/// </summary>
public sealed class SessionModel : INotifyPropertyChanged
{
    public string SessionId { get; }

    public SessionModel(string sessionId) => SessionId = sessionId;

    private SessionStatus _status = SessionStatus.Idle;
    public SessionStatus Status
    {
        get => _status;
        private set { if (Set(ref _status, value)) { Raise(nameof(StatusLabel)); Raise(nameof(StatusKey)); Raise(nameof(StripeKey)); Raise(nameof(SortRank)); } }
    }

    private DateTimeOffset _statusSince = DateTimeOffset.UtcNow;
    public DateTimeOffset StatusSince
    {
        get => _statusSince;
        private set { if (Set(ref _statusSince, value)) RefreshElapsed(); }
    }

    private string? _cwd;
    public string? Cwd
    {
        get => _cwd;
        private set { if (Set(ref _cwd, value)) { Raise(nameof(ProjectName)); Raise(nameof(Initial)); Raise(nameof(MetaLine)); } }
    }

    private string? _toolName;
    public string? ToolName { get => _toolName; private set { if (Set(ref _toolName, value)) Raise(nameof(HasTool)); } }

    private string? _toolDetail;
    public string? ToolDetail { get => _toolDetail; private set { if (Set(ref _toolDetail, value)) Raise(nameof(HasTool)); } }

    public string? TranscriptPath { get; private set; }
    public string? Message { get; private set; }

    // ---- liveness (owning claude.exe) ----
    public int? ClaudePid { get; private set; }
    public string? ClaudeStartedAt { get; private set; }

    // ---- Phase 5 (transcript tail) fills these; null-safe for now ----
    private string? _title;
    public string? Title { get => _title; set { if (Set(ref _title, value)) Raise(nameof(HasTitle)); } }

    private string? _branch;
    public string? Branch { get => _branch; set { if (Set(ref _branch, value)) Raise(nameof(MetaLine)); } }

    // ---- context usage ----
    // Two sources: the statusline read (exact, matches the terminal) and the transcript tail
    // (approximate, always available). The statusline value wins while it's fresh; the transcript
    // is the fallback so a session with no recent render still shows a ctx figure.
    private static readonly TimeSpan StatuslineFresh = TimeSpan.FromSeconds(90);
    private DateTime _ctxStatuslineAtUtc = DateTime.MinValue;

    private double? _ctxFraction;
    public double? CtxFraction
    {
        get => _ctxFraction;
        private set { if (Set(ref _ctxFraction, value)) { Raise(nameof(HasCtx)); Raise(nameof(CtxPercentText)); } }
    }

    public bool HasCtx => CtxFraction is not null;
    public string CtxPercentText => CtxFraction is double f ? $"{(int)Math.Round(f * 100)}%" : "";

    private string _ctxTokensText = "";
    /// <summary>"74k / 200k" style context fill, when the statusline provided token counts.</summary>
    public string CtxTokensText
    {
        get => _ctxTokensText;
        private set { if (Set(ref _ctxTokensText, value)) Raise(nameof(HasCtxTokens)); }
    }

    public bool HasCtxTokens => !string.IsNullOrEmpty(CtxTokensText);

    /// <summary>File mtime of the last transcript read, so we only re-parse on change.</summary>
    public DateTime LastTranscriptMtime { get; private set; } = DateTime.MinValue;

    /// <summary>Apply a transcript tail read (title/branch/ctx). Called on the UI thread.</summary>
    public void ApplyTranscript(TranscriptInfo info, DateTime mtime)
    {
        LastTranscriptMtime = mtime;
        if (!string.IsNullOrWhiteSpace(info.Title)) Title = info.Title;
        if (!string.IsNullOrWhiteSpace(info.Branch)) Branch = info.Branch;
        // Don't clobber a fresh, exact statusline reading with the tail heuristic.
        if (info.CtxFraction is not null && DateTime.UtcNow - _ctxStatuslineAtUtc > StatuslineFresh)
            CtxFraction = info.CtxFraction;
    }

    /// <summary>Apply the exact context fill from a statusline render (preferred over the tail).</summary>
    public void ApplyUsageContext(double usedPercentage, long? inTokens, long? windowSize, DateTimeOffset tsUtc)
    {
        _ctxStatuslineAtUtc = tsUtc.UtcDateTime;
        CtxFraction = Math.Clamp(usedPercentage / 100.0, 0, 1);
        CtxTokensText = inTokens is long it && windowSize is long ws && ws > 0
            ? $"{Kilo(it)} / {Kilo(ws)}"
            : "";
    }

    private static string Kilo(long n) => n >= 1000 ? $"{n / 1000.0:0.#}k" : n.ToString();

    // ---- derived display ----
    public string StatusLabel => SessionStatusInfo.Label(Status);
    public string StatusKey => SessionStatusInfo.ColorKey(Status);

    /// <summary>Left stripe colour key; idle has no stripe.</summary>
    public string StripeKey => Status == SessionStatus.Idle ? "None" : SessionStatusInfo.ColorKey(Status);

    public int SortRank => (int)Status;

    public string ProjectName =>
        string.IsNullOrEmpty(Cwd) ? "?" : (Path.GetFileName(Cwd!.TrimEnd('\\', '/')) is { Length: > 0 } n ? n : Cwd!);

    /// <summary>Single-letter rail badge (first char of the project name, uppercased).</summary>
    public string Initial => ProjectName is { Length: > 0 } p ? p.Substring(0, 1).ToUpperInvariant() : "?";

    public string MetaLine => string.IsNullOrEmpty(Branch) ? ProjectName : $"{ProjectName} · {Branch}";

    public bool HasTitle => !string.IsNullOrWhiteSpace(Title);
    public bool HasTool => !string.IsNullOrWhiteSpace(ToolName);

    private string _elapsedText = "0:00";
    public string ElapsedText { get => _elapsedText; private set => Set(ref _elapsedText, value); }

    public void RefreshElapsed() =>
        ElapsedText = SessionStatusInfo.Elapsed(DateTimeOffset.UtcNow - StatusSince);

    /// <summary>Apply the latest spool record. Only bumps StatusSince when the status actually changes.</summary>
    public void Apply(SpoolRecord r)
    {
        // Dead is terminal: the owner process is gone, so a stale spool must not resurrect it.
        if (Status == SessionStatus.Dead) return;

        var newStatus = SessionStatusInfo.Parse(r.Status);
        var since = r.StatusSince ?? DateTimeOffset.UtcNow;

        ClaudePid = r.ClaudePid;
        ClaudeStartedAt = r.ClaudeStartedAt;
        Cwd = r.Cwd;
        TranscriptPath = r.TranscriptPath;
        Message = r.Message;
        ToolName = r.ToolName;
        ToolDetail = r.ToolDetail;

        if (newStatus != Status)
        {
            Status = newStatus;
            StatusSince = since;
        }
        else
        {
            // Same status: keep the earliest known start so elapsed doesn't reset on refreshes.
            if (since < StatusSince) StatusSince = since;
        }
        RefreshElapsed();
    }

    /// <summary>Mark the session dead (owner process gone) without removing the card yet.</summary>
    public void MarkDead()
    {
        if (Status != SessionStatus.Dead)
        {
            Status = SessionStatus.Dead;
            StatusSince = DateTimeOffset.UtcNow;
            RefreshElapsed();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Raise([CallerMemberName] string? n = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    private bool Set<T>(ref T field, T value, [CallerMemberName] string? n = null)
    {
        if (Equals(field, value)) return false;
        field = value;
        Raise(n);
        return true;
    }
}
