using Chromatics.Helpers;

namespace Chromatics.Tests.Extensions.Usb;

/// <summary>Takes the packets that RedragonMouseController.cpp in OpenRGB sends. Nothing shows until an apply.</summary>
internal sealed class RedragonSimulator(string path = @"\\?\hid#vid_04d9&pid_fc30&mi_02&col03#8&1a2b3c4d&0&0002#{hid}", int productId = 0xFC30, string product = "Cobra Mouse")
    : FakeUsbDevice(path, 0x04D9, productId, "Redragon", product)
{
    private readonly Dictionary<int, byte> _written = new() { [0x002C] = 3, [0x0449] = 9, [0x044A] = 9, [0x044B] = 9, [0x044C] = 1, [0x044E] = 8 };
    private Dictionary<int, byte> _applied = [];

    public ushort UsagePage { get; init; } = 0xFFA0;
    public ushort ReportLength { get; init; } = 16;
    public int Applies { get; private set; }

    /// <summary>The colour on the mouse, or null while it runs its own effect.</summary>
    public (byte R, byte G, byte B)? Shown =>
        _applied.TryGetValue(0x044E, out var effect) && effect == 2 && _applied[0x002C] == 0 && _applied[0x044C] == 1
            ? (_applied[0x0449], _applied[0x044A], _applied[0x044B])
            : null;

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { UsagePage = UsagePage, FeatureReportByteLength = ReportLength };

    protected override byte[]? Receive(byte[] report) => throw new IOException("The mouse only takes feature reports.");

    protected override void ReceiveFeature(byte[] report)
    {
        Assert.Equal(((int)ReportLength, 0x02), (report.Length, report[0]));
        switch (report[1])
        {
            case 0xF3:
                for (var i = 0; i < report[4]; i++) _written[(report[2] | (report[3] << 8)) + i] = report[8 + i];
                break;
            case 0xF1:
                Assert.Equal((0x02, 0x04), (report[2], report[3]));
                _applied = new(_written);
                Applies++;
                break;
            default:
                Assert.Fail($"Unknown command {report[1]:X2}");
                break;
        }
    }
}
