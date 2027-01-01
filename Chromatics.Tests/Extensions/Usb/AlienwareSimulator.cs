using Chromatics.Helpers;

namespace Chromatics.Tests.Extensions.Usb;

/// <summary>Takes the packets that alienfx-tools sends, from AlienRGB_SDK.cpp and alienrgb-controls.h.</summary>
internal abstract class AlienwareSimulator(string path, int vendorId, int productId, string product, int lights)
    : FakeUsbDevice(path, vendorId, productId, "Alienware", product)
{
    /// <summary>What the lights show. They keep it after the app is gone.</summary>
    public (byte R, byte G, byte B)[] Shown { get; } = [.. Enumerable.Repeat(((byte)9, (byte)9, (byte)9), lights)];

    public int Frames { get; private set; }

    public int LightsSent { get; private set; }

    public bool Shows(byte r, byte g, byte b) => Shown.All(light => light == (r, g, b));

    protected void Show(IEnumerable<(int Light, (byte, byte, byte) Color)> colors)
    {
        foreach (var (light, color) in colors)
        {
            Shown[light] = color;
            LightsSent++;
        }
        Frames++;
    }

    protected override byte[]? Receive(byte[] report) => throw new IOException("This interface takes no output reports.");
}

/// <summary>Zones of a case or an older laptop.</summary>
internal sealed class AlienwareZones(string path = "zones", int productId = 0x0550, string product = "AW-ELC", int reportLength = 34)
    : AlienwareSimulator(path, 0x187C, productId, product, 16)
{
    private List<(int, (byte, byte, byte))>? _sequence;

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { OutputReportByteLength = (ushort)reportLength, InputReportByteLength = (ushort)reportLength };

    protected override byte[]? Receive(byte[] report)
    {
        Assert.Equal((34, 0x00, 0x03), (report.Length, report[0], report[1]));
        switch (report[2], report[4])
        {
            case (0x21, 4): _sequence = null; break;
            case (0x21, 1): _sequence = []; break;
            case (0x21, 3):
                Assert.NotNull(_sequence);
                Show(_sequence);
                _sequence = null;
                break;
            case (0x27, _):
                Assert.NotNull(_sequence);
                _sequence.AddRange(report.Skip(8).Take(report[7]).Select(light => ((int)light, (report[3], report[4], report[5]))));
                break;
            default:
                Assert.Fail($"Unknown command {report[2]:X2} {report[4]}");
                break;
        }
        return null;
    }
}

/// <summary>The keyboard of a laptop. Lights are numbered from 1.</summary>
internal sealed class AlienwareNotebookKeys(string path = "notebook", ushort usage = 0xCC) : AlienwareSimulator(path, 0x0D62, 0x1A1C, "Notebook Keys", 100)
{
    private readonly List<(int, (byte, byte, byte))> _sent = [];
    private bool _isLooped;

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { Usage = usage, FeatureReportByteLength = 65 };

    protected override void ReceiveFeature(byte[] report)
    {
        Assert.Equal((65, 0xCC), (report.Length, report[0]));
        switch (report[1], report[2])
        {
            case (0x8C, 0x02):
                for (var i = 4; i + 3 < report.Length; i += 4)
                    if (report[i] > 0) _sent.Add((report[i] - 1, (report[i + 1], report[i + 2], report[i + 3])));
                _isLooped = false;
                break;
            case (0x8C, 0x13): _isLooped = true; break;
            case (0x8B, 0x01):
                if (_isLooped) Show(_sent);
                _sent.Clear();
                break;
            default:
                Assert.Fail($"Unknown command {report[1]:X2} {report[2]:X2}");
                break;
        }
    }
}

/// <summary>A keyboard with its own cable.</summary>
internal sealed class AlienwareDeskKeys(string path = "desk", ushort outputLength = 65) : AlienwareSimulator(path, 0x04F2, 0x1830, "Desk Keys", 105)
{
    private int _expected;
    private int _packet;

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { OutputReportByteLength = outputLength, FeatureReportByteLength = 65 };

    protected override void ReceiveFeature(byte[] report)
    {
        Assert.Equal((65, 0x01, 0x0E), (report.Length, report[0], report[1]));
        (_expected, _packet) = (report[2], 0);
    }

    protected override byte[]? Receive(byte[] report)
    {
        Assert.Equal((65, 0x01, 0x0E), (report.Length, report[0], report[1]));
        Assert.Equal(++_packet, report[4]);

        var count = Math.Min(4, _expected);
        Assert.True(count > 0, "More lights than announced");
        Show(Enumerable.Range(0, count).Select(i => report.AsSpan(5 + i * 15, 15).ToArray()).Select(block =>
        {
            Assert.Equal(0x81, block[1]); // one steady colour
            return ((int)block[0], (block[6], block[7], block[8]));
        }));
        _expected -= count;
        return null;
    }
}
