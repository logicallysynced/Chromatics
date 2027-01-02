using Chromatics.Helpers;

namespace Chromatics.Tests.Extensions.Usb;

/// <summary>What the lighting part of QMK keeps in memory.</summary>
internal abstract class QmkSimulator(string path, int vendorId, string product, int reportBytes) : FakeUsbDevice(path, vendorId, 0x0001, "Maker", product)
{
    private readonly int _reportBytes = reportBytes;

    public byte Mode { get; set; } = 7;
    public byte Speed { get; set; } = 90;
    public byte Hue { get; set; } = 30;
    public byte Sat { get; set; } = 200;
    public byte Val { get; set; } = 120;

    public (int Mode, int Speed, int Hue, int Sat, int Val) Lighting => (Mode, Speed, Hue, Sat, Val);

    /// <summary>Commands that get no answer.</summary>
    public HashSet<byte> Ignored { get; } = [];

    /// <summary>The command of every report.</summary>
    public List<byte> Commands { get; } = [];

    public override HidCapabilities.HIDP_CAPS Capabilities => new()
    {
        UsagePage = 0xFF60,
        Usage = 0x61,
        InputReportByteLength = (ushort)(_reportBytes + 1),
        OutputReportByteLength = (ushort)(_reportBytes + 1),
    };

    protected sealed override byte[]? Receive(byte[] report)
    {
        Assert.Equal(_reportBytes + 1, report.Length);
        lock (Commands) Commands.Add(report[1]);
        if (Ignored.Contains(report[1])) return null;
        return Handle(report[1..]) is { } reply ? [0, .. reply] : null;
    }

    protected abstract byte[]? Handle(byte[] data);
}

/// <summary>Follows quantum/via.c.</summary>
internal sealed class ViaSimulator(string path = "via", int vendorId = 0x1111) : QmkSimulator(path, vendorId, "Via Board", 32)
{
    /// <summary>Firmware without a light for every key answers that it does not know the command.</summary>
    public bool HasMatrix { get; init; } = true;

    private byte _lastMode = 7;

    protected override byte[]? Handle(byte[] data)
    {
        switch (data[0])
        {
            case 0x01:
                (data[1], data[2]) = (0, 12);
                break;
            case 0x07 or 0x08 when !HasMatrix || data[1] != 3:
                data[0] = 0xFF;
                break;
            case 0x08:
                switch (data[2])
                {
                    case 1: data[3] = Val; break;
                    case 2: data[3] = Mode; break;
                    case 3: data[3] = Speed; break;
                    case 4: (data[3], data[4]) = (Hue, Sat); break;
                }
                break;
            case 0x07:
                // While the lighting is off the firmware ignores everything but the effect.
                if (data[2] == 2) (Mode, _lastMode) = (data[3], data[3] == 0 ? _lastMode : data[3]);
                else if (Mode == 0) break;
                else if (data[2] == 1) Val = data[3];
                else if (data[2] == 3) Speed = data[3];
                else if (data[2] == 4) (Hue, Sat) = (data[3], data[4]);
                break;
            default:
                data[0] = 0xFF;
                break;
        }
        return data;
    }
}

/// <summary>Follows quantum/openrgb.c. Each key gives its position and the low byte of its keycode.</summary>
internal sealed class OpenRgbQmkSimulator(string path = "openrgb", int vendorId = 0x2222, params (byte X, byte Y, byte Keycode)[] keys)
    : QmkSimulator(path, vendorId, "Key Board", 64)
{
    /// <summary>The effect that shows the colours from the PC.</summary>
    private const byte DirectMode = 1;

    /// <summary>How many effects the firmware has. It refuses higher numbers.</summary>
    public int Effects { get; init; } = 45;

    /// <summary>Questions about the keys that get no answer, one each.</summary>
    public Queue<bool> LostPages { get; } = new();

    /// <summary>The next answer about the keys comes after the app gave up waiting.</summary>
    public bool IsNextPageLate { get; set; }

    private byte[]? _late;

    protected override void OnTimeout()
    {
        if (Interlocked.Exchange(ref _late, null) is { } late) Answer([0, .. late]);
    }

    /// <summary>Kept until the keyboard loses power, also after the app that sent them is gone.</summary>
    public (byte R, byte G, byte B)[] Colors { get; } = [.. keys.Select(_ => ((byte)0, (byte)0, (byte)255))];

    /// <summary>What a user sees on the keys, or null while the keyboard runs its own effect.</summary>
    public (byte R, byte G, byte B)[]? Shown => Mode == DirectMode ? [.. Colors] : null;

    protected override byte[]? Handle(byte[] data)
    {
        var reply = new byte[64];
        reply[0] = data[0];
        switch (data[0])
        {
            case 0x01: reply[1] = 0x0C; break;
            case 0x03:
                (reply[1], reply[2]) = ((byte)keys.Length, 90);
                "Board"u8.CopyTo(reply.AsSpan(3));
                "Maker"u8.CopyTo(reply.AsSpan(9));
                break;
            case 0x04: (reply[1], reply[2], reply[3], reply[4], reply[5]) = (Mode, Speed, Hue, Sat, Val); break;
            case 0x05:
                if (LostPages.TryDequeue(out var isLost) && isLost) return null;
                for (var i = 0; i < data[2]; i++)
                {
                    var led = data[1] + i;
                    if (led >= keys.Length) reply[i * 7 + 3] = 25;
                    else (reply[i * 7 + 1], reply[i * 7 + 2], reply[i * 7 + 3], reply[i * 7 + 7]) = (keys[led].X, keys[led].Y, 4, keys[led].Keycode);
                }
                break;
            case 0x06: (reply[1], reply[2], reply[3]) = (1, 2, 3); break;
            case 0x07:
                Assert.Equal(0, data[6]); // saving wears out the memory of the keyboard
                var isRefused = data[4] >= Effects;
                if (!isRefused) (Hue, Sat, Val, Mode, Speed) = (data[1], data[2], data[3], data[4], data[5]);
                reply[^2] = (byte)(isRefused ? 25 : 50);
                break;
            case 0x09:
                for (var i = 0; i < data[2]; i++) Colors[data[1] + i] = (data[3 + i * 3], data[4 + i * 3], data[5 + i * 3]);
                return null;
        }
        reply[^1] = 100;
        if (data[0] == 0x05 && IsNextPageLate)
        {
            IsNextPageLate = false;
            _late = reply;
            return null;
        }
        return reply;
    }
}
