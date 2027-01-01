using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Layers;
using Chromatics.Tests.Effects;
using RGB.NET.Core;

namespace Chromatics.Tests.Layers;

[Collection("Effects")]
public class DeletedLayerTests
{
    private const int Kept = 90011, Deleted = 90012;

    [Fact]
    public void ADeletedLayerLeavesTheDevice()
    {
        var variant = new EffectVariant("keyboard") { Keyboard = KeyboardLocalization.qwerty };
        var (surface, leds) = TestBoard.Create(variant.DeviceType, variant.Keys(), new ManualClock());
        using var _ = surface;

        EffectLedGroup Register(int id)
        {
            var group = new EffectLedGroup(surface, leds);
            RGBController.RegisterLiveLayerGroup(id, group);
            return group;
        }

        var factory = LayerProcessorFactory.Instance;
        var kept = Register(Kept);
        var deleted = Register(Deleted);
        try
        {
            factory.ForgetDeletedLayers([Kept, Deleted]);
            Assert.NotNull(deleted.Surface);

            factory.ForgetDeletedLayers([Kept]);
            Assert.Null(deleted.Surface);
            Assert.False(RGBController.GetLiveLayerGroups().ContainsKey(Deleted));
            Assert.NotNull(kept.Surface);
        }
        finally
        {
            factory.ForgetDeletedLayers([]);
        }
        Assert.Null(kept.Surface);
    }
}
