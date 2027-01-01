using RGB.NET.Core;
using RGB.NET.Core.Provider;

namespace Chromatics.Extensions.RGB.NET.Devices;

internal static class LedUpdateExtensions
{
    public static void Deconstruct(this LedUpdate<LedId> update, out LedId key, out Color color)
    {
        key = update.Key;
        color = update.Color;
    }
}
