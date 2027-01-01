#nullable enable annotations

using Chromatics.Core;
using Chromatics.Enums;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;

namespace Chromatics.Extensions.RGB.NET;

/// <summary>Sends RGB.NET's warnings to the console tab and its other messages to verbose.log.</summary>
public sealed class ConsoleLoggerFactory : ILoggerFactory, ILogger
{
    // DeviceHost reports these in plainer words: a slow start, a failed connect,
    // a lost session, a device list that failed, and failed writes. A failed
    // write is retried, and the device counts as lost if that does not help.
    private static readonly int[] _reportedByHost = [2002, 2011, 2014, 2020, 3010, 3011];

    public ILogger CreateLogger(string categoryName) => this;

    public void AddProvider(ILoggerProvider provider) { }

    public void Dispose() { }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    // Debug messages repeat on every retry and would fill the log.
    public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Information and < LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        var message = formatter(state, exception);
        if (exception != null) message += $" {exception.Message}";

        if (logLevel < LogLevel.Warning || _reportedByHost.Contains(eventId.Id))
            Logger.WriteVerbose($"[RGB.NET] {message}");
        else
            Logger.WriteConsole(logLevel >= LogLevel.Error ? LoggerTypes.Error : LoggerTypes.Devices, message, forwardToSentry: false);
    }
}
