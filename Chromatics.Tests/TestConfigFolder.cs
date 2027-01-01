using System.Runtime.CompilerServices;
using Chromatics.Helpers;

namespace Chromatics.Tests;

/// <summary>
/// Keeps tests out of the real settings folder. The whole run saves to a
/// temporary one from before the first test, and a test can ask for its own.
/// </summary>
internal sealed class TestConfigFolder : IDisposable
{
    private static readonly string _shared = Directory.CreateTempSubdirectory("chromatics-tests-").FullName;

    public TestConfigFolder() => FileOperationsHelper.SetConfigDirectoryOverride(Path);

    public string Path { get; } = Directory.CreateTempSubdirectory("chromatics-test-").FullName;

    // A save can still be running on another thread, so the folder can be in use or come back.
    public void Dispose()
    {
        FileOperationsHelper.SetConfigDirectoryOverride(_shared);
        try { Directory.Delete(Path, true); }
        catch (IOException) { }
    }

    [ModuleInitializer]
    internal static void RedirectEveryTest()
    {
        FileOperationsHelper.SetConfigDirectoryOverride(_shared);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(_shared, true); }
            catch (IOException) { }
        };
    }
}
