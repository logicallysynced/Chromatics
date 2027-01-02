#nullable enable annotations

using Chromatics.Core;
using Chromatics.Enums;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>
/// Sends RGB.NET's warnings to the console tab. Its other messages and the full
/// details of every error go to verbose.log.
/// </summary>
public sealed class ConsoleLoggerFactory : ILoggerFactory, ILogger
{
    // DeviceHost reports these in plainer words: a slow start, a failed connect,
    // a lost session, a device list that failed, and failed writes. A failed
    // write is retried, and the device counts as lost if that does not help.
    private static readonly int[] _reportedByHost = [2002, 2011, 2014, 2020, 3010, 3011];

    // Written on every retry, so they would fill the log while a vendor app is closed.
    private static readonly int[] _repeating = [2012, 2013, 2022, 2037, 2039, 2042, 7005, 7006, 7008, 14007];

    // A device that keeps failing throws the same error each time.
    private readonly ConcurrentDictionary<string, bool> _detailed = new();

    // Some messages hold a number that is different each time.
    private const int MaxDetailed = 500;

    public ILogger CreateLogger(string categoryName) => this;

    public void AddProvider(ILoggerProvider provider) { }

    public void Dispose() { }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Debug and < LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel) || _repeating.Contains(eventId.Id)) return;

        var message = $"[RGB.NET] {formatter(state, exception)}";
        if (exception != null) message += $" {exception.GetBaseException().Message}";

        if (logLevel < LogLevel.Warning || _reportedByHost.Contains(eventId.Id))
            Logger.WriteVerbose(message);
        else
            Logger.WriteConsole(logLevel >= LogLevel.Error ? LoggerTypes.Error : LoggerTypes.Devices, message, forwardToSentry: false);

        if (exception != null && _detailed.Count < MaxDetailed && _detailed.TryAdd($"{eventId.Id} {exception.GetType()} {exception.Message}", true))
            Logger.WriteVerbose($"[RGB.NET] {exception}");
    }
}
