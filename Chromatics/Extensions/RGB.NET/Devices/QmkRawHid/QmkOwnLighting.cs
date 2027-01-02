#nullable enable annotations

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid;

/// <summary>What a keyboard showed before Chromatics. It outlives the connection, because a keyboard opened again shows our colours.</summary>
public sealed class QmkOwnLighting
{
    /// <summary>Null if the keyboard did not say.</summary>
    public QmkLighting? Lighting { get; private set; }

    /// <summary>Whether the keyboard was asked. It is asked only once, before the first colour.</summary>
    public bool IsRead { get; private set; }

    public void Set(QmkLighting? lighting) => (Lighting, IsRead) = (lighting, true);

    public void Forget() => (Lighting, IsRead) = (null, false);
}

/// <summary>Effect, speed and colour as the firmware stores them.</summary>
public readonly record struct QmkLighting(byte Mode, byte Speed, byte Hue, byte Sat, byte Val);
