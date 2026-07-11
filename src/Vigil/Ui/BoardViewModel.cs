using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Vigil.Models;
using Vigil.Sessions;

namespace Vigil.Ui;

/// <summary>
/// Backs <see cref="BoardWindow"/>: holds the live session cards, reconciles them from spool
/// snapshots, and exposes the hero/footer summary. All mutation happens on the UI thread.
/// </summary>
public sealed class BoardViewModel : INotifyPropertyChanged
{
    public ObservableCollection<SessionModel> Sessions { get; } = new();

    private int _waitingCount;
    public int WaitingCount
    {
        get => _waitingCount;
        private set { if (Set(ref _waitingCount, value)) Raise(nameof(HasWaiting)); }
    }

    public bool HasWaiting => WaitingCount > 0;

    /// <summary>Account-wide 5h/7d subscription budget, fed from statusline usage reads.</summary>
    public AccountUsage Usage { get; } = new();

    private bool _hasSessions;
    public bool HasSessions { get => _hasSessions; private set => Set(ref _hasSessions, value); }

    private string _footerText = "";
    public string FooterText { get => _footerText; private set => Set(ref _footerText, value); }

    /// <summary>Merge a spool snapshot into the card list, updating in place and dropping vanished sessions.</summary>
    public void Reconcile(IReadOnlyList<SpoolRecord> records)
    {
        var seen = new HashSet<string>();

        foreach (var r in records)
        {
            if (r.SessionId is not { Length: > 0 } id) continue;
            seen.Add(id);

            var existing = FindById(id);
            if (existing is null)
            {
                var model = new SessionModel(id);
                model.Apply(r);
                Sessions.Add(model);
            }
            else
            {
                existing.Apply(r);
            }
        }

        // Drop sessions whose spool file is gone (SessionEnd removed it).
        for (int i = Sessions.Count - 1; i >= 0; i--)
            if (!seen.Contains(Sessions[i].SessionId))
                Sessions.RemoveAt(i);

        RecomputeSummary();
    }

    /// <summary>
    /// Merge a usage snapshot: the newest record drives the account-wide 5h/7d budget, and each
    /// record's exact context fill is routed to its matching session card (preferred over the tail).
    /// </summary>
    public void ReconcileUsage(IReadOnlyList<UsageRecord> records)
    {
        if (records.Count == 0) return;

        // Account rate limits are the same for every session, so the most recent read wins.
        UsageRecord? newest = null;
        foreach (var r in records)
        {
            if (r.FiveHour is null && r.SevenDay is null) continue;
            if (newest is null || (r.Ts ?? DateTimeOffset.MinValue) > (newest.Ts ?? DateTimeOffset.MinValue))
                newest = r;
        }
        if (newest is not null)
            Usage.Update(
                newest.FiveHour?.UsedPercentage, newest.FiveHour?.ResetsAt,
                newest.SevenDay?.UsedPercentage, newest.SevenDay?.ResetsAt,
                newest.Ts ?? DateTimeOffset.UtcNow);

        // Per-session exact context.
        foreach (var r in records)
        {
            if (r.SessionId is not { Length: > 0 } id) continue;
            if (r.Context?.UsedPercentage is not double used) continue;
            FindById(id)?.ApplyUsageContext(
                used, r.Context.TotalInputTokens, r.Context.ContextWindowSize,
                r.Ts ?? DateTimeOffset.UtcNow);
        }
    }

    /// <summary>1 Hz: recompute each card's elapsed label and the budget reset countdowns.</summary>
    public void TickElapsed()
    {
        foreach (var s in Sessions) s.RefreshElapsed();
        Usage.RefreshResets();
    }

    private void RecomputeSummary()
    {
        int waiting = 0;
        foreach (var s in Sessions)
            if (SessionStatusInfo.NeedsUser(s.Status)) waiting++;

        WaitingCount = waiting;
        HasSessions = Sessions.Count > 0;
        FooterText = Sessions.Count == 0 ? "" : $"{Sessions.Count}개 세션";
    }

    private SessionModel? FindById(string id)
    {
        foreach (var s in Sessions)
            if (s.SessionId == id) return s;
        return null;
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
