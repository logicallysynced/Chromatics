using Chromatics.Helpers;

namespace Chromatics.Tests.Extensions.Usb;

/// <summary>Takes the packets that EVisionKeyboardController.cpp in OpenRGB sends.</summary>
internal sealed class EVisionSimulator(string path = @"\\?\hid#vid_0c45&pid_652f&mi_01&col05#8&1a2b3c4d&0&0004#{hid}", int productId = 0x652F, string product = "Sonix Board")
    : FakeUsbDevice(path, 0x0C45, productId, "SONiX", product)
{
    // Places in the matrix without a key.
    private static readonly int[] _unused = [13, 17, 18, 19, 20, 75, 77, 78, 79, 83, 85, 96, 98, 100, 112, 114, 115, 116, 117, 118, 122, 125];

    private byte[]? _session;

    public ushort UsagePage { get; init; } = 0xFF1C;
    public ushort ReportLength { get; init; } = 64;

    /// <summary>What is in the flash. Kept without power.</summary>
    public byte[] Flash { get; private set; } = [.. Enumerable.Repeat((byte)9, 378)];

    public int FlashWrites { get; private set; }

    /// <summary>A frame began and its end did not arrive.</summary>
    public bool IsHalfWritten => _session != null;

    /// <summary>Packets that get no answer, one each.</summary>
    public int Unanswered { get; set; }

    /// <summary>Runs when the third packet with colours arrives.</summary>
    public Action? InTheMiddle { get; set; }

    public override HidCapabilities.HIDP_CAPS Capabilities => new() { UsagePage = UsagePage, InputReportByteLength = ReportLength, OutputReportByteLength = ReportLength };

    public bool Shows(byte r, byte g, byte b) =>
        Flash.Chunk(3).Index().All(led => _unused.Contains(led.Index) || led.Item.AsSpan().SequenceEqual([r, g, b]));

    protected override byte[]? Receive(byte[] report)
    {
        Assert.Equal((64, 0x04), (report.Length, report[0]));
        if (Unanswered > 0)
        {
            Unanswered--;
            return null;
        }

        switch (report[3])
        {
            case 0x01:
                Assert.Equal((0x01, 0x00), (report[1], report[2]));
                _session = [.. Flash];
                break;
            case 0x02:
                Assert.Equal((0x02, 0x00), (report[1], report[2]));
                Assert.NotNull(_session);
                (Flash, _session) = (_session, null);
                FlashWrites++;
                break;
            case 0x11:
                Assert.Equal(report[3..].Sum(b => b), report[1] | (report[2] << 8));
                Assert.NotNull(_session);
                var offset = report[5] | (report[6] << 8);
                if (offset == 2 * 54) InTheMiddle?.Invoke();
                report.AsSpan(8, report[4]).CopyTo(_session.AsSpan(offset));
                break;
            default:
                Assert.Fail($"Unknown command {report[3]:X2}");
                break;
        }
        return report;
    }
}
