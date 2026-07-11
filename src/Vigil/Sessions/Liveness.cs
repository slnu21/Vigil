using System;
using System.Diagnostics;

namespace Vigil.Sessions;

/// <summary>
/// Checks whether a session's owning claude.exe is still alive, guarding against PID reuse by
/// comparing the process creation time recorded by the beacon.
/// </summary>
public static class Liveness
{
    // 2 seconds in 100-ns FILETIME ticks — generous slack for any conversion rounding.
    private const long TickTolerance = 20_000_000;

    public static bool IsOwnerAlive(int pid, string? startedAtFileTime)
    {
        if (pid <= 0) return true;   // unknown owner (e.g. legacy spool): don't reap
        try
        {
            using var p = Process.GetProcessById(pid);   // throws if not running
            if (!long.TryParse(startedAtFileTime, out long expected))
                return true;   // no recorded start time to verify against

            long actual = p.StartTime.ToFileTime();
            return Math.Abs(actual - expected) <= TickTolerance;   // mismatch ⇒ reused PID ⇒ dead
        }
        catch (ArgumentException) { return false; }   // no such process
        catch (InvalidOperationException) { return false; }
        catch { return true; }   // access denied etc.: don't falsely reap
    }
}
