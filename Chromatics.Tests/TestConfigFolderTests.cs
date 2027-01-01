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
}
