using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vigil.Models;

/// <summary>
/// One account rate-limit window (5-hour or 7-day) as shown on the board: how much budget is
/// left and when it refills. The bar tracks the <em>remaining</em> fraction (it depletes as you
/// use), and <see cref="ColorKey"/> shifts green→amber→red as the remaining budget runs low.
/// </summary>
public sealed class BudgetWindow : INotifyPropertyChanged
{
    private bool _hasData;
    public bool HasData { get => _hasData; private set => Set(ref _hasData, value); }

    private double _usedPercent;
    public double UsedPercent
    {
        get => _usedPercent;
        private set
        {
            if (Set(ref _usedPercent, value))
            {
                Raise(nameof(RemainingPercent));
                Raise(nameof(RemainingText));
                Raise(nameof(BarFraction));
                Raise(nameof(ColorKey));
            }
        }
    }

    public double RemainingPercent => Math.Clamp(100 - UsedPercent, 0, 100);
    public string RemainingText => $"{(int)Math.Round(RemainingPercent)}%";
    public double BarFraction => Math.Clamp(RemainingPercent / 100.0, 0, 1);

    /// <summary>Status colour key (reused via StatusBrush): green plenty, amber low, red critical.</summary>
    public string ColorKey => RemainingPercent <= 10 ? "Dead"
                            : RemainingPercent <= 25 ? "Permission"
                            : "Working";

    private DateTimeOffset? _resetsAt;

    private string _resetsInText = "";
    public string ResetsInText { get => _resetsInText; private set => Set(ref _resetsInText, value); }

    /// <summary>Update the used-percentage and reset time from a fresh statusline read.</summary>
    public void Update(double usedPercent, DateTimeOffset? resetsAt)
    {
        UsedPercent = usedPercent;
        _resetsAt = resetsAt;
        HasData = true;
        RefreshReset();
    }

    /// <summary>Recompute the "N분 후 초기화" countdown against the current time.</summary>
    public void RefreshReset()
    {
        if (_resetsAt is not DateTimeOffset at) { ResetsInText = ""; return; }

        var d = at - DateTimeOffset.UtcNow;
        if (d <= TimeSpan.Zero) { ResetsInText = "곧 초기화"; return; }

        ResetsInText = d.TotalDays >= 1 ? $"{(int)d.TotalDays}일 후 초기화"
                     : d.TotalHours >= 1 ? $"{(int)d.TotalHours}시간 {d.Minutes}분 후 초기화"
                     : $"{d.Minutes}분 후 초기화";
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
