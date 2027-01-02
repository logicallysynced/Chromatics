using Chromatics.Enums;
using Chromatics.Layers;
using Newtonsoft.Json;
using RGB.NET.Core;

namespace Chromatics.Tests.Mapping;

public class LayerRequestTests
{
    private readonly Layer _layer = new("1", 1, 0, LayerType.BaseLayer, Guid.NewGuid(), RGBDeviceType.Keyboard, 0, 1, true, [], false, LayerModes.None);

    [Fact]
    public void RequestDuringAFrame_IsKeptForTheNextOne()
    {
        _layer.requestUpdate = true;
        _layer.BeginFrame();
        Assert.True(_layer.requestUpdate);

        // The UI asks while the processors draw. Effect layers run several.
        _layer.requestUpdate = true;
        _layer.requestUpdate = false;
        _layer.requestUpdate = false;
        Assert.True(_layer.requestUpdate);

        _layer.BeginFrame();
        _layer.requestUpdate = false;
        Assert.False(_layer.requestUpdate);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SavedFiles_KeepTheRequest(bool requested)
    {
        _layer.requestUpdate = requested;
        var json = JsonConvert.SerializeObject(_layer);

        Assert.Contains($"\"requestUpdate\":{(requested ? "true" : "false")}", json);
        Assert.Equal(requested, JsonConvert.DeserializeObject<Layer>(json)!.requestUpdate);
        Assert.DoesNotContain("_requests", json);
    }
}
