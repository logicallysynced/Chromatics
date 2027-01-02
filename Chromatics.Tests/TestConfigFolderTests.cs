using System.Runtime.CompilerServices;
using Chromatics.Helpers;

namespace Chromatics.Tests;

[Collection("MappingLayers")]
public class TestConfigFolderTests
{
    private static readonly string _real = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chromatics");

    [Fact]
    public void TheRealSettingsFolder_IsOutOfReach()
    {
        Assert.NotEqual(_real, FileOperationsHelper.GetConfigDirectory());

        using (new TestConfigFolder()) Assert.NotEqual(_real, FileOperationsHelper.GetConfigDirectory());
        Assert.NotEqual(_real, FileOperationsHelper.GetConfigDirectory());

        Assert.ThrowsAny<ArgumentException>(() => FileOperationsHelper.SetConfigDirectoryOverride(null));
        Assert.ThrowsAny<ArgumentException>(() => FileOperationsHelper.SetConfigDirectoryOverride(""));
        Assert.NotEqual(_real, FileOperationsHelper.GetConfigDirectory());
    }

    // The folder is set for the whole process, so two of these at once would mix up their files.
    [Fact]
    public void TestsThatChangeTheFolder_NeverOverlap()
    {
        string[] safe = ["MappingLayers", "Effects", "Language"];
        var unsafeFiles = Directory.EnumerateFiles(SourceFolder(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{System.IO.Path.DirectorySeparatorChar}obj{System.IO.Path.DirectorySeparatorChar}"))
            .Select(file => (Name: System.IO.Path.GetFileName(file), Text: File.ReadAllText(file)))
            .Where(file => file.Text.Contains("[Fact]") || file.Text.Contains("[Theory]"))
            .Where(file => file.Text.Contains("TestConfigFolder()") || file.Text.Contains("TestConfigFolder _") || file.Text.Contains("new LayerBench("))
            .Where(file => !safe.Any(name => file.Text.Contains($"[Collection(\"{name}\")]")))
            .Select(file => file.Name);

        Assert.Empty(unsafeFiles);
    }

    private static string SourceFolder([CallerFilePath] string sourceFile = "") => System.IO.Path.GetDirectoryName(sourceFile)!;
}
