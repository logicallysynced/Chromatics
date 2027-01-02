using Chromatics.Core;

namespace Chromatics.Tests.Core;

public sealed class GameHealthTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("chromatics-health").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void AReadErrorThatRepeats_IsLoggedOnceInFiveMinutes()
    {
        var error = new InvalidOperationException(Guid.NewGuid().ToString());
        var start = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.True(GameHealth.LogReadError(error, start));
        Assert.False(GameHealth.LogReadError(error, start.AddMinutes(4)));
        Assert.True(GameHealth.LogReadError(new InvalidOperationException(Guid.NewGuid().ToString()), start.AddMinutes(4)));
        Assert.True(GameHealth.LogReadError(error, start.AddMinutes(5)));
    }

    [Fact]
    public void TheVersionComesFromTheGameFolder()
    {
        Assert.Null(GameHealth.VersionIn(null));
        Assert.Null(GameHealth.VersionIn(_folder));

        Directory.CreateDirectory(Path.Combine(_folder, "game"));
        File.WriteAllText(Path.Combine(_folder, "game", "ffxivgame.ver"), "2026.11.25.0000.0000\r\n");
        Assert.Equal(GameHealth.CheckedVersion, GameHealth.VersionIn(_folder));
    }
}
