using Chromatics.Core;

namespace Chromatics.Tests.Core;

// Exit stops the game loop for good, so this runs after every other test.
[CollectionDefinition("Exit", DisableParallelization = true)]
public class ExitCollection;

[Collection("Exit")]
public class GameControllerTests
{
    [Fact]
    public void Exit_WithoutSetup_DoesNotThrow()
    {
        // Regression: `Exit()` -> `StopGameLoop()` used to NRE at the
        // `_configuration.ProcessModel.Process?.Dispose()` line whenever the app
        // was closed before the FFXIV connection had populated `_configuration`.
        // Shutdown must be safe in every lifecycle state.
        var ex = Record.Exception(() => GameController.Exit());
        Assert.Null(ex);
    }

    [Fact]
    public void IsGameConnected_BeforeSetup_ReturnsFalse()
    {
        Assert.False(GameController.IsGameConnected());
    }

    [Fact]
    public void GetGameData_BeforeSetup_ReturnsNull()
    {
        Assert.Null(GameController.GetGameData());
    }

    [Theory]
    [InlineData(1, 30)]
    [InlineData(2, 60)]
    [InlineData(4, 240)]
    [InlineData(6, 600)]
    [InlineData(5000, 600)]
    public void RetryDelay_DoublesUpToTenMinutes(int giveUps, int seconds)
    {
        Assert.Equal(seconds, GameController.RetryDelay(giveUps).TotalSeconds);
    }

    // A short gap in the player data is no logout.
    [Theory]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 5)]
    [InlineData(true, true, 150)]
    public void TheTitleScreen_IsBelievedAfterAWhile(bool isInGame, bool isTeleporting, int ticks)
    {
        Assert.Equal(ticks, GameController.TitleTicksNeeded(isInGame, isTeleporting));
    }
}
