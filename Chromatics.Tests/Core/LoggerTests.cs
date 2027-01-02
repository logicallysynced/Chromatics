using Chromatics.Core;
using Chromatics.Enums;

namespace Chromatics.Tests.Core;

[Collection("Console")]
public class LoggerTests
{
    // Saved devices get their names from these, and the newest name has to win.
    [Fact]
    public void LogFiles_StartWithTheOldest()
    {
        var folder = Directory.CreateTempSubdirectory("chromatics-log-").FullName;
        try
        {
            Assert.Empty(Logger.LogFiles());
            Logger.SetLogDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "verbose.log"), new string('x', 11 * 1024 * 1024));
            Logger.WriteConsole(LoggerTypes.System, "after the full log", forwardToSentry: false);

            Assert.Equal(2, Logger.LogFiles().Count);
            Assert.StartsWith("xxx", File.ReadLines(Logger.LogFiles()[0]).First());
            Assert.Contains("after the full log", File.ReadAllText(Logger.LogFiles()[1]));
        }
        finally
        {
            Logger.SetLogDirectory(null);
            Directory.Delete(folder, true);
        }
    }
}
