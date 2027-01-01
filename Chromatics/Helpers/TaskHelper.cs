#nullable enable annotations

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Helpers;

public static class TaskHelper
{
    /// <summary>
    /// For a task that nobody waits for any longer. Chromatics closes with the
    /// crash dialog when one fails and no code looks at the error.
    /// </summary>
    public static void OnLateFailure(this Task task, Action<Exception> report) =>
        task.ContinueWith(t => report(t.Exception!.GetBaseException()), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
}
