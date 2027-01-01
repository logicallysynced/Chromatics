using System.Collections.Concurrent;
using Chromatics.Core;
using Chromatics.Models;

namespace Chromatics.Tests;

/// <summary>Collects what the app writes to the console tab, without the time.</summary>
internal sealed class ConsoleLog : IDisposable
{
    private readonly ConcurrentQueue<string> _lines = new();

    private readonly string _folder = Directory.CreateTempSubdirectory("chromatics-log-").FullName;

    public ConsoleLog()
    {
        Logger.SetLogDirectory(_folder);
        Logger.OnConsoleLogged += Add;
    }

    public IReadOnlyList<string> Lines => [.. _lines];

    /// <summary>What only went to verbose.log.</summary>
    public IReadOnlyList<string> Verbose
    {
        get
        {
            const string mark = "[VERBOSE] ";
            var file = Path.Combine(_folder, "verbose.log");
            if (!File.Exists(file)) return [];

            using var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite));
            return [.. reader.ReadToEnd().Split(Environment.NewLine).Where(l => l.Contains(mark)).Select(l => l[(l.IndexOf(mark) + mark.Length)..])];
        }
    }

    public void Clear() => _lines.Clear();

    public void Dispose()
    {
        Logger.OnConsoleLogged -= Add;
        Logger.SetLogDirectory(null);
        Directory.Delete(_folder, true);
    }

    private void Add(object source, OnConsoleLoggedEventArgs e) => _lines.Enqueue(e.Message[(e.Message.IndexOf(']') + 2)..]);
}

/// <summary>For tests that check every line. They run alone, because the console is shared.</summary>
[CollectionDefinition("Console", DisableParallelization = true)]
public class ConsoleCollection;
