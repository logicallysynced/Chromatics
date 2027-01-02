using Chromatics.Extensions.RGB.NET.Decorators;

namespace Chromatics.Tests.Extensions;

public class EffectRandomTests
{
    // Recollection moves either way, so both have to come up.
    [Fact]
    public void CoinFlip_LandsOnBothSides()
    {
        var flips = Enumerable.Range(0, 200).Select(_ => EffectRandom.CoinFlip()).ToList();

        Assert.Contains(true, flips);
        Assert.Contains(false, flips);
    }
}
