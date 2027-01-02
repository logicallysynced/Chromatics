namespace Chromatics.Extensions.RGB.NET.Devices.Hue;

/// <param name="ip">The address of the bridge. The provider changes it when the bridge moved.</param>
/// <param name="appKey">The app name to register with.</param>
public class HueClientDefinition(string ip, string appKey)
{
    public string Ip { get; set; } = ip;
    public string AppKey { get; } = appKey;
}
