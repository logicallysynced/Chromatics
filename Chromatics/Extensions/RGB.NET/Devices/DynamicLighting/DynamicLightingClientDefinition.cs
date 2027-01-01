#nullable enable annotations

namespace Chromatics.Extensions.RGB.NET.Devices.DynamicLighting
{
    /// <param name="DeviceId">The Windows device path. It contains the USB port.</param>
    /// <param name="DisplayName">The name Windows gives it, often without the maker.</param>
    public sealed record DynamicLightingClientDefinition(string DeviceId, string? DisplayName, ILamps Lamps);
}
