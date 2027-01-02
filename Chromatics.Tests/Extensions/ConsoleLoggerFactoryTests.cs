using Chromatics.Extensions.RGB.NET;
using Microsoft.Extensions.Logging;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;

namespace Chromatics.Tests.Extensions;

[Collection("Console")]
public sealed class ConsoleLoggerFactoryTests : IDisposable
{
    private readonly ConsoleLog _log = new();

    public void Dispose() => _log.Dispose();

    [Theory]
    [InlineData(LogLevel.Critical, true, false)]
    [InlineData(LogLevel.Error, true, false)]
    [InlineData(LogLevel.Warning, true, false)]
    [InlineData(LogLevel.Information, false, true)]
    [InlineData(LogLevel.Debug, false, true)]
    [InlineData(LogLevel.Trace, false, false)]
    [InlineData(LogLevel.None, false, false)]
    public void Levels_GoToTheRightPlace(LogLevel level, bool console, bool verbose)
    {
        new ConsoleLoggerFactory().CreateLogger("any").Log(level, "hello");

        Assert.Equal(console ? ["[RGB.NET] hello"] : [], _log.Lines);
        Assert.Equal(verbose ? ["[RGB.NET] hello"] : [], _log.Verbose);
    }

    [Fact]
    public void Exceptions_ShowTheirReasonAndSaveTheDetailsOnce()
    {
        var logger = new ConsoleLoggerFactory().CreateLogger("any");
        var error = new InvalidOperationException("Could not write.", new IOException("cable out"));

        logger.LogError(error, "Write failed.");
        logger.LogError(error, "Write failed.");

        Assert.Equal(["[RGB.NET] Write failed. cable out", "[RGB.NET] Write failed. cable out"], _log.Lines);
        Assert.Equal(["[RGB.NET] System.InvalidOperationException: Could not write."], _log.Verbose);
    }

    [Fact]
    public async Task Retries_AreNotWrittenEachTime()
    {
        var options = new DebugDeviceProviderOptions { SessionRetry = { InitialDelay = TimeSpan.FromMilliseconds(5), MaxDelay = TimeSpan.FromMilliseconds(5) } };
        var counter = new CountingFactory(new ConsoleLoggerFactory());
        await using var provider = new DebugDeviceProvider(options, counter);

        provider.SimulateSessionLost();
        await provider.StartAsync(TestContext.Current.CancellationToken);
        await Wait.UntilAsync(() => counter.Retries > 3);

        Assert.DoesNotContain(_log.Verbose, line => line.Contains("again in") || line.Contains("still fails"));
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

        Assert.Empty(_log.Lines);
        Assert.Contains(_log.Verbose, line => line.Contains("failed to connect its session"));
        Assert.Contains(_log.Verbose, line => line.Contains("lost its session"));
    }

    /// <summary>Counts the retry messages RGB.NET sends, to prove there were some.</summary>
    private sealed class CountingFactory(ILoggerFactory inner) : ILoggerFactory, ILogger
    {
        private readonly ILogger _inner = inner.CreateLogger("any");
        private int _retries;

        public int Retries => Volatile.Read(ref _retries);

        public ILogger CreateLogger(string categoryName) => this;
        public void AddProvider(ILoggerProvider provider) { }
        public void Dispose() { }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => _inner.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (eventId.Id is 2012 or 2013) Interlocked.Increment(ref _retries);
            _inner.Log(logLevel, eventId, state, exception, formatter);
        }
    }
}
