using Chromatics.Extensions.RGB.NET.Decorators;

namespace Chromatics.Tests.Extensions;

public class AudioFrameCollectorTests
{
    // Windows delivers at most 480 frames at a time at 48 kHz, and the
    // visualizer needs 1,024. Dropping short packets left it dark.
    [Fact]
    public void ShortPackets_BuildAFullBlock()
    {
        const int bytesPerFrame = 8;
        var collector = new AudioFrameCollector(2400, bytesPerFrame);
        int blocks = 0;

        for (int i = 0; i < 10; i++)
            collector.Add(new byte[480 * bytesPerFrame], _ => blocks++);

        Assert.Equal(2, blocks);
    }

    [Fact]
    public void UnevenPackets_KeepEveryByteInOrder()
    {
        var collector = new AudioFrameCollector(4, 1);
        var seen = new List<byte>();

        foreach (byte[] packet in new byte[][] { [1, 2, 3], [], [4, 5], [6, 7, 8, 9, 10, 11, 12, 13] })
            collector.Add(packet, block => seen.AddRange(block));

        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, seen);
    }
}
