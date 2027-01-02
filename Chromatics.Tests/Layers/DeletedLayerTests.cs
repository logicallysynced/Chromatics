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
    private static Layer Layer(int id) => new("1", id, 0, LayerType.DynamicLayer, Guid.Empty, RGBDeviceType.Keyboard, 0, 1, true, [], false, LayerModes.None);

    [Fact]
    public void ADeletedLayerLeavesTheDevice()
    {
        var variant = new EffectVariant("keyboard") { Keyboard = KeyboardLocalization.qwerty };
        var (surface, leds) = TestBoard.Create(variant.DeviceType, variant.Keys(), new ManualClock());
        using var _ = surface;

        EffectLedGroup Register(Layer layer)
        {
            var group = new EffectLedGroup(surface, leds);
            RGBController.RegisterLiveLayerGroup(layer.layerID, group);
            return group;
        }

        var factory = LayerProcessorFactory.Instance;
        Layer keptLayer = Layer(90011), deletedLayer = Layer(90012);
        var kept = Register(keptLayer);
        var deleted = Register(deletedLayer);
        try
        {
            factory.ForgetDeletedLayers([keptLayer, deletedLayer]);
            Assert.NotNull(deleted.Surface);

            factory.ForgetDeletedLayers([keptLayer]);
            Assert.Null(deleted.Surface);
            Assert.False(RGBController.GetLiveLayerGroups().ContainsKey(deletedLayer.layerID));
            Assert.NotNull(kept.Surface);
        }
        finally
        {
            factory.ForgetDeletedLayers([]);
        }
        Assert.Null(kept.Surface);
    }

    // Import replaces every layer while the game loop runs, and the ids start over.
    [Fact]
    public void AnotherLayerWithTheSameId_StartsOver()
    {
        var factory = LayerProcessorFactory.Instance;
        Layer before = Layer(90013), after = Layer(90013);
        var group = new EffectLedGroup(null, []);
        try
        {
            factory.ForgetDeletedLayers([before]);
            before.BeginFrame();
            before.requestUpdate = false;
            RGBController.RegisterLiveLayerGroup(before.layerID, group);

            factory.ForgetDeletedLayers([before]);
            Assert.False(before.requestUpdate);
            Assert.True(RGBController.GetLiveLayerGroups().ContainsKey(before.layerID));

            factory.ForgetDeletedLayers([after]);
            Assert.True(after.requestUpdate);
            Assert.False(RGBController.GetLiveLayerGroups().ContainsKey(after.layerID));
        }
        finally
        {
            factory.ForgetDeletedLayers([]);
        }
    }
}
