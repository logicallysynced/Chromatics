#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Core;

/// <summary>Looks for an update while Chromatics sits in the tray after starting there.</summary>
public static class TrayUpdateCheck
{
    /// <summary>
    /// Returns the update, or null when there is none or the window has opened, which
    /// does its own check. Closing the window to the tray does not start this again. Right after Windows starts there is often no network
    /// yet, so a check that could not finish is repeated.
    /// </summary>
    public static async Task<T?> RunAsync<T>(Func<Task<(T? Update, bool Completed)>> check, Func<bool> hasWindowOpened, TimeSpan pause, CancellationToken stop)
        where T : class
    {
        while (!hasWindowOpened())
        {
            var (update, completed) = await check();
            if (hasWindowOpened()) return null;
            if (update != null || completed) return update;
            await Task.Delay(pause, stop);
        }
        return null;
    }
}
