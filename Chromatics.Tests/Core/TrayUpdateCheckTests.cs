using Chromatics.Core;

namespace Chromatics.Tests.Core;

public class TrayUpdateCheckTests
{
    private int _checks;
    private bool _isOpen;

    private Task<string?> Run(params (string? Update, bool Completed)[] answers) =>
        TrayUpdateCheck.RunAsync(() => Task.FromResult(answers[_checks++]), () => _isOpen, TimeSpan.Zero, TestContext.Current.CancellationToken);

    [Fact]
    public async Task AnUpdate_IsReported()
    {
        Assert.Equal("4.6.0", await Run(("4.6.0", true)));
        Assert.Equal(1, _checks);
    }

    [Fact]
    public async Task WithoutAnUpdate_ItLooksOnce()
    {
        Assert.Null(await Run((null, true)));
        Assert.Equal(1, _checks);
    }

    [Fact]
    public async Task WithoutANetwork_ItLooksAgain()
    {
        Assert.Equal("4.6.0", await Run((null, false), (null, false), ("4.6.0", true)));
        Assert.Equal(3, _checks);
    }

    // The beta feed can be down while the stable one has an update.
    [Fact]
    public async Task AnUpdateFromOneFeed_IsEnough() => Assert.Equal("4.6.0", await Run(("4.6.0", false)));

    [Fact]
    public async Task OnceTheWindowIsOpen_ItLeavesTheCheckToTheWindow()
    {
        var result = await TrayUpdateCheck.RunAsync(() =>
        {
            _checks++;
            _isOpen = true;
            return Task.FromResult<(string?, bool)>(("4.6.0", true));
        }, () => _isOpen, TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.Null(result);

        Assert.Null(await Run(("4.6.0", true)));
        Assert.Equal(1, _checks);
    }
}
