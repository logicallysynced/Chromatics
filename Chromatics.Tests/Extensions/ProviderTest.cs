using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Devices;
using Chromatics.Layers;
using Chromatics.Tests.Effects;
using RGB.NET.Core;
using DeviceHelper = Chromatics.Helpers.DeviceHelper;

namespace Chromatics.Tests.Extensions;

/// <summary>Runs a whole provider against a simulated light or device.</summary>
public abstract class ProviderTest : IDisposable
{
    private readonly RGBSurface _surface = TestBoard.Surface();
    private readonly List<Guid> _disabled = [];
    private EffectLedGroup? _group;

    protected static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public virtual void Dispose()
    {
        foreach (var id in _disabled) MappingLayers.SetDeviceDisabled(id, false);
        _surface.Dispose();
    }

    /// <summary>What the Mappings tab saves for a device that is turned off there.</summary>
    protected void TurnOffInMappings(string deviceName)
    {
        var id = DeviceHelper.GenerateDeviceGuid(deviceName);
        _disabled.Add(id);
        MappingLayers.SetDeviceDisabled(id, true);
    }

    protected async Task StartAsync(IRGBDeviceProvider provider) =>
        await _surface.AddProviderAsync(provider, cancellationToken: Cancel);

    protected IReadOnlyList<IRGBDevice> Devices => [.. _surface.Devices];

    /// <summary>Paints every LED, or those the function gives a colour.</summary>
    protected void Paint(Func<Led, Color> color)
    {
        foreach (var led in _surface.Devices.SelectMany(d => d.Leds).ToList())
            _ = new EffectLedGroup(_surface, [led]) { Brush = new SolidColorBrush(color(led)) };
        _surface.Update();
    }

    protected void Paint(Color color)
    {
        _group?.Detach();
        _group = new EffectLedGroup(_surface, _surface.Devices.SelectMany(d => d.Leds)) { Brush = new SolidColorBrush(color) };
        _surface.Update();
    }

    protected void NextFrame() => _surface.Update();

    /// <summary>What RGBController does when the user turns a device off in the Mappings tab, and on again.</summary>
    protected static async Task TurnOffAsync(ISwitchableDevice device)
    {
        device.Pause();
        await device.RestoreAsync();
    }

    /// <summary>Two quick clicks. What they start runs in the background, so it overlaps.</summary>
    protected static async Task TurnOffAndRightBackOnAsync(ISwitchableDevice device)
    {
        device.Pause();
        var restore = device.RestoreAsync();
        device.Resume();
        await Task.WhenAll(restore, device.WakeAsync());
    }

    protected async Task TurnOnAsync(ISwitchableDevice device)
    {
        device.Resume();
        NextFrame();

        // Long enough for the colour to reach a light that is still off.
        await Task.Delay(200, Cancel);
        await device.WakeAsync();
    }
}
