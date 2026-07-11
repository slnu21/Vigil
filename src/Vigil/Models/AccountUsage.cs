using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vigil.Models;

/// <summary>
/// The account's Claude.ai subscription budget: the 5-hour and 7-day rate-limit windows, fed from
/// the newest statusline usage read (the values are account-wide, so the most recent render wins).
/// <see cref="HasData"/> is false until a statusline has rendered at least once with rate limits.
/// </summary>
public sealed class AccountUsage : INotifyPropertyChanged
{
    public BudgetWindow FiveHour { get; } = new();
    public BudgetWindow SevenDay { get; } = new();

    private bool _hasData;
    public bool HasData { get => _hasData; private set => Set(ref _hasData, value); }

    private DateTimeOffset _asOfUtc;

    private string _asOfText = "";
    /// <summary>"HH:mm 기준" freshness stamp of the newest read (local time).</summary>
    public string AsOfText { get => _asOfText; private set => Set(ref _asOfText, value); }

    /// <summary>Apply the newest statusline rate-limit read. Ignores windows with no percentage.</summary>
    public void Update(double? fiveUsed, DateTimeOffset? fiveReset,
                       double? sevenUsed, DateTimeOffset? sevenReset, DateTimeOffset asOfUtc)
    {
        bool any = false;
        if (fiveUsed is double f) { FiveHour.Update(f, fiveReset); any = true; }
        if (sevenUsed is double s) { SevenDay.Update(s, sevenReset); any = true; }
        if (!any) return;

        _asOfUtc = asOfUtc;
        AsOfText = $"{asOfUtc.ToLocalTime():HH:mm} 기준";
        HasData = true;
    }

    /// <summary>Recompute both windows' reset countdowns (call on the 1 Hz tick).</summary>
    public void RefreshResets()
    {
        FiveHour.RefreshReset();
        SevenDay.RefreshReset();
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
