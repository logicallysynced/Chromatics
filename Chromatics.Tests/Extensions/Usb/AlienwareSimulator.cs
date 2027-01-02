using System.Diagnostics;
using Chromatics.Helpers;

namespace Chromatics.Tests.Extensions.Usb;

/// <summary>Takes the packets that alienfx-tools sends, from AlienRGB_SDK.cpp and alienrgb-controls.h.</summary>
internal abstract class AlienwareSimulator(string path, int vendorId, int productId, string product, int lights)
    : FakeUsbDevice(path, vendorId, productId, "Alienware", product)
{
    /// <summary>What the lights show. They keep it after the app is gone.</summary>
    public (byte R, byte G, byte B)[] Shown { get; } = [.. Enumerable.Repeat(((byte)9, (byte)9, (byte)9), lights)];

    /// <summary>Saved devices are remembered by name and outlast a test, so every model needs its own.</summary>
    protected static string Name(string product, int productId) => productId == 1 ? product : $"{product} {productId:X4}";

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
internal sealed class AlienwareZones(string path = "zones", int productId = 0x0550, string product = "AW-ELC", int reportLength = 34, int lights = 16)
    : AlienwareSimulator(path, 0x187C, productId, product, lights)
{
    private List<(int, (byte, byte, byte))>? _sequence;

    /// <summary>For how many of the next status reads it is busy. It loses what it gets meanwhile.</summary>
    public int BusyReads;

    public int ControlReports { get; private set; }

    protected override byte[] ReadInput()
    {
        var status = new byte[34];
        status[2] = (byte)(BusyReads-- > 0 ? 0x22 : 0x21);
        return status;
    }

    protected override void ReceiveControl(byte[] report)
    {
        ControlReports++;
        if (BusyReads <= 0) Receive(report);
    }

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { OutputReportByteLength = (ushort)reportLength, InputReportByteLength = (ushort)reportLength };

    protected override byte[]? Receive(byte[] report)
    {
        Assert.Equal((34, 0x00, 0x03), (report.Length, report[0], report[1]));
        if (report[2] == 0x21) Assert.Equal((0xFF, 0xFF), (report[5], report[6]));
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
                Assert.DoesNotContain(_sequence, light => light.Item2 == (report[3], report[4], report[5]));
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
/// <param name="productId">The default is a keyboard that Chromatics has no table for.</param>
internal sealed class AlienwareNotebookKeys(string path = "notebook", ushort usage = 0xCC, int productId = 0x0001, int lights = 100, int featureLength = 65) : AlienwareSimulator(path, 0x0D62, productId, Name("Notebook Keys", productId), lights)
{
    private readonly List<(int, (byte, byte, byte))> _sent = [];
    private bool _isLooped;
    private int _ready;

    /// <summary>Some models do not answer.</summary>
    public bool IsMute { get; init; }

    protected override byte[]? ReadFeature()
    {
        Assert.Equal(2, _ready);
        return IsMute ? null : new byte[featureLength];
    }

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { Usage = usage, FeatureReportByteLength = (ushort)featureLength };

    protected override void ReceiveFeature(byte[] report)
    {
        Assert.Equal((featureLength, 0xCC), (report.Length, report[0]));
        switch (report[1], report[2])
        {
            case (0x94, 0): _ready = 1; break;
            case (0x93, 0) when _ready == 1: _ready = 2; break;
            case (0x8C, 0x02):
                Assert.Equal(2, _ready);
                for (var i = 4; i + 3 < report.Length; i += 4)
                    if (report[i] > 0) _sent.Add((report[i] - 1, (report[i + 1], report[i + 2], report[i + 3])));
                _isLooped = false;
                break;
            case (0x8C, 0x13): _isLooped = true; break;
            case (0x8B, 0x01):
                if (_isLooped) Show(_sent);
                _sent.Clear();
                _ready = 0;
                break;
            default:
                Assert.Fail($"Unknown command {report[1]:X2} {report[2]:X2}");
                break;
        }
    }
}

/// <summary>A keyboard with its own cable.</summary>
/// <param name="productId">The default is a keyboard that Chromatics has no table for.</param>
internal sealed class AlienwareDeskKeys(string path = "desk", ushort outputLength = 65, int productId = 0x0001, int lights = 105) : AlienwareSimulator(path, 0x04F2, productId, Name("Desk Keys", productId), lights)
{
    private int _expected;
    private int _packet;
    private long _announced;
    private long _lastPacket;

    /// <summary>The shortest waits around an announcement, in milliseconds.</summary>
    public (double Before, double After) Pauses { get; private set; } = (double.MaxValue, double.MaxValue);

    /// <summary>How long it takes for one packet.</summary>
    public TimeSpan PacketTime { get; init; }

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { OutputReportByteLength = outputLength, FeatureReportByteLength = 65 };

    protected override void ReceiveFeature(byte[] report)
    {
        Assert.Equal((65, 0x01, 0x0E), (report.Length, report[0], report[1]));
        (_expected, _packet) = (report[2], 0);
        _announced = Stopwatch.GetTimestamp();
        if (_lastPacket > 0) Pauses = Pauses with { Before = Math.Min(Pauses.Before, Stopwatch.GetElapsedTime(_lastPacket).TotalMilliseconds) };
    }

    protected override byte[]? Receive(byte[] report)
    {
        Assert.Equal((65, 0x01, 0x0E), (report.Length, report[0], report[1]));
        Assert.Equal(++_packet, report[4]);
        if (_packet == 1) Pauses = Pauses with { After = Math.Min(Pauses.After, Stopwatch.GetElapsedTime(_announced).TotalMilliseconds) };
        if (PacketTime > TimeSpan.Zero) Thread.Sleep(PacketTime);
        _lastPacket = Stopwatch.GetTimestamp();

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
