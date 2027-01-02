using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.ColorCorrections;
using RGB.NET.Core;

namespace Chromatics.Tests.Extensions;

public class BrightnessCorrectionTests
{
    [Theory]
    [InlineData(100, 200)]
    [InlineData(50, 100)]
    [InlineData(0, 0)]
    [InlineData(150, 200)]
    [InlineData(-10, 0)]
    public void ScalesColourAndKeepsAlpha(int percent, int expected)
    {
        var correction = new BrightnessCorrection { BrightnessPercent = percent };
        Color[] colors = [Rgb.Of(200, 200, 200)];

        correction.Apply(default, colors);

        Assert.Equal(expected, colors[0].R8);
        Assert.Equal(255, colors[0].A8);
    }
}
