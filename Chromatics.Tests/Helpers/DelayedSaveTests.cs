using Chromatics.Helpers;

namespace Chromatics.Tests.Helpers;

public class DelayedSaveTests
{
    private int _saves;

    private DelayedSave Create(TimeSpan delay) => new(() => Interlocked.Increment(ref _saves), delay);

    [Fact]
    public async Task ABurstOfChangesIsSavedOnce()
    {
        using var save = Create(TimeSpan.FromMilliseconds(200));

        for (var i = 0; i < 20; i++) save.Request();
        Assert.Equal(0, Volatile.Read(ref _saves));

        await Wait.UntilAsync(() => Volatile.Read(ref _saves) > 0);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal(1, Volatile.Read(ref _saves));
    }

    [Fact]
    public void FlushSavesAtOnceAndOnlyWhenSomethingWaits()
    {
        using var save = Create(TimeSpan.FromHours(1));

        save.Flush();
        Assert.Equal(0, _saves);

        save.Request();
        save.Flush();
        save.Flush();
        Assert.Equal(1, _saves);
    }

    [Fact]
    public void AFailedSaveDoesNotStopTheApp()
    {
        using var save = new DelayedSave(() => throw new IOException("disk full"), TimeSpan.FromHours(1));

        save.Request();
        save.Flush();
    }
}
