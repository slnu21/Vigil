using System;
using System.Windows.Threading;

namespace Vigil.Sprites;

/// <summary>
/// One shared animation clock for every pet on screen — a single ~15 Hz timer instead of one per
/// pet. Each <see cref="PixelPet"/> advances its own clip on the ticks.
/// </summary>
public static class PetClock
{
    public const int BaseHz = 15;

    private static readonly DispatcherTimer Timer = new()
    {
        Interval = TimeSpan.FromMilliseconds(1000.0 / BaseHz),
    };

    public static event Action? Tick;

    static PetClock()
    {
        Timer.Tick += (_, _) => Tick?.Invoke();
    }

    public static void EnsureRunning()
    {
        if (!Timer.IsEnabled) Timer.Start();
    }
}
