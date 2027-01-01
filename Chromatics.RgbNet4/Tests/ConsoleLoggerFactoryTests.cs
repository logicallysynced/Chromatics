using Chromatics.Core;
using Chromatics.Extensions.RGB.NET;
using Microsoft.Extensions.Logging;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;

namespace Chromatics.Tests.Extensions;

[Collection("Console")]
public class ConsoleLoggerFactoryTests
{
    public ConsoleLoggerFactoryTests() => Logger.Clear();

    [Theory]
    [InlineData(LogLevel.Critical, true, false)]
    [InlineData(LogLevel.Error, true, false)]
    [InlineData(LogLevel.Warning, true, false)]
    [InlineData(LogLevel.Information, false, true)]
    [InlineData(LogLevel.Debug, false, false)]
    [InlineData(LogLevel.None, false, false)]
    public void Levels_GoToTheRightPlace(LogLevel level, bool console, bool verbose)
    {
        new ConsoleLoggerFactory().CreateLogger("any").Log(level, "hello");

        Assert.Equal(console ? ["hello"] : [], Logger.Console);
        Assert.Equal(verbose ? ["[RGB.NET] hello"] : [], Logger.Verbose);
    }

    [Fact]
    public void Exceptions_AddTheirReason()
    {
        new ConsoleLoggerFactory().CreateLogger("any").LogError(new IOException("cable out"), "Write failed.");
        Assert.Equal(["Write failed. cable out"], Logger.Console);
    }

    // The ids are RGB.NET's own. This fails if a new version changes them.
    [Fact]
    public async Task ConnectFailuresAndLostSessions_AreLeftToTheHost()
    {
        var options = new DebugDeviceProviderOptions { SessionRetry = { InitialDelay = TimeSpan.FromMilliseconds(10) } };
        await using var provider = new DebugDeviceProvider(options, new ConsoleLoggerFactory());
        var lost = new TaskCompletionSource();
        provider.StateChanged += (_, e) => { if (e.NewState == ProviderState.Lost) lost.TrySetResult(); };

        provider.SimulateSessionLost();
        await provider.StartAsync(TestContext.Current.CancellationToken);
        provider.SimulateSessionRestored();
        while (provider.State != ProviderState.Ready) await Task.Delay(5, TestContext.Current.CancellationToken);
        provider.SimulateSessionLost();
        await lost.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Empty(Logger.Console);
        Assert.Contains(Logger.Verbose, line => line.Contains("failed to connect its session"));
        Assert.Contains(Logger.Verbose, line => line.Contains("lost its session"));
    }
}
