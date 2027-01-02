namespace Chromatics.Tests;

/// <summary>Waits for something another thread does.</summary>
internal static class Wait
{
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task UntilAsync(Func<bool> condition, bool orFail = true)
    {
        var end = DateTime.UtcNow + Patience;
        while (!condition() && DateTime.UtcNow < end) await Task.Delay(5, Cancel);
        if (orFail) Assert.True(condition(), "Timed out waiting.");
    }

    public static Task<T> For<T>(Task<T> task) => task.WaitAsync(Patience, Cancel);

    public static Task For(Task task) => task.WaitAsync(Patience, Cancel);
}
