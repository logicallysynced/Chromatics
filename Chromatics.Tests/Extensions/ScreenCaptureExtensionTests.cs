using Chromatics.Extensions;

namespace Chromatics.Tests.Extensions;

public sealed class ScreenCaptureExtensionTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> _threads = new();
    private int _samples;

    private ScreenCaptureExtension.ScreenColor Sample()
    {
        _threads[Environment.CurrentManagedThreadId] = true;
        Interlocked.Increment(ref _samples);
        return new ScreenCaptureExtension.ScreenColor();
    }

    private static void WaitFor(Func<bool> done, string what) =>
        Assert.True(SpinWait.SpinUntil(done, Patience), what);

    [Fact]
    public void AskingStartsOneCapture_HoweverOftenItIsAsked()
    {
        using var capture = new ScreenCaptureExtension(Sample, TimeSpan.FromMinutes(1));
        Assert.Null(capture.GetScreenColours());

        WaitFor(() => capture.GetScreenColours() != null && _samples >= 4, "No samples came.");
        Assert.Single(_threads);
    }

    [Fact]
    public void TheCaptureEndsWhenNobodyAsks_AndStartsAgain()
    {
        using var capture = new ScreenCaptureExtension(Sample, TimeSpan.FromMilliseconds(300));
        WaitFor(() => capture.GetScreenColours() != null, "No samples came.");

        int last;
        do
        {
            last = _samples;
            Thread.Sleep(1000);
        }
        while (_samples != last && last < 20);
        Assert.Equal(last, _samples);

        Assert.Null(capture.GetScreenColours());
        WaitFor(() => _samples > last, "The capture did not start again.");
    }

    [Fact]
    public void ADisposedCaptureStaysOff()
    {
        var capture = new ScreenCaptureExtension(Sample, TimeSpan.FromMinutes(1));
        capture.Dispose();
        capture.Dispose();

        Assert.Null(capture.GetScreenColours());
        Assert.Equal(0, _samples);
    }

    [Fact]
    public void AFailedSampleDoesNotEndTheCapture()
    {
        using var capture = new ScreenCaptureExtension(
            () => Interlocked.Increment(ref _samples) < 3 ? throw new InvalidOperationException() : new(), TimeSpan.FromMinutes(1));

        WaitFor(() => capture.GetScreenColours() != null, "The capture gave up.");
    }
}
