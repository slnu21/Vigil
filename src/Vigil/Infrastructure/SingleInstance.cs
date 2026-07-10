using System;
using System.Threading;

namespace Vigil.Infrastructure;

/// <summary>
/// Ensures a single running instance via a named <see cref="Mutex"/>, so a second launch
/// never double-registers the AppBar. (Ported from OrbitDock/Pulsar.)
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly bool _owns;

    public bool IsFirstInstance { get; }

    public SingleInstance(string name)
    {
        _mutex = new Mutex(initiallyOwned: true, name + ".mutex", out bool createdNew);
        IsFirstInstance = createdNew;
        _owns = createdNew;
    }

    public void Dispose()
    {
        if (_owns)
        {
            try { _mutex.ReleaseMutex(); } catch { /* not owned anymore */ }
        }
        _mutex.Dispose();
    }
}
