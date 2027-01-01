using System.IO.Compression;
using System.Runtime.CompilerServices;

namespace Chromatics.Tests.Effects;

[CollectionDefinition("Effects", DisableParallelization = true)]
public class EffectsCollection;

[Collection("Effects")]
public class EffectGoldenTests
{
    // Rounding differs by a step or two between processors and RGB.NET versions.
    private const int Tolerance = 2;

    public static TheoryData<string> Names() => [.. EffectRecorder.Effects().Select(t => t.Name)];

    [Theory]
    [MemberData(nameof(Names))]
    public void LooksTheSameAsRecorded(string name)
    {
        var effect = EffectRecorder.Effects().Single(t => t.Name == name);
        var recorded = EffectRecorder.Record(effect);
        byte[] actual = [.. recorded.SelectMany(r => r.Colours)];

        if (Environment.GetEnvironmentVariable("CHROMATICS_RECORD") is { Length: > 0 } target)
        {
            using var output = new GZipStream(File.Create(Path.Combine(target, name + ".gz")), CompressionLevel.SmallestSize);
            output.Write(actual);
            return;
        }

        var expected = Load(name);
        Assert.Equal(expected.Length, actual.Length);

        int start = 0;
        foreach (var (variant, leds, colours) in recorded)
        {
            for (int i = 0; i < colours.Length; i++)
            {
                int off = Math.Abs(expected[start + i] - colours[i]);
                Assert.True(off <= Tolerance,
                    $"{name} ({variant}) is off by {off} of 255 at frame {i / 3 / leds}, LED {i / 3 % leds}: " +
                    $"recorded {expected[start + i]}, got {colours[i]}.");
            }
            start += colours.Length;
        }
    }

    [Fact]
    public void EveryRecordingBelongsToAnEffect() =>
        Assert.Equal(
            EffectRecorder.Effects().Select(t => t.Name).Order(),
            Directory.GetFiles(Folder(), "*.gz").Select(Path.GetFileNameWithoutExtension).Order());

    private static byte[] Load(string name)
    {
        using var input = new GZipStream(File.OpenRead(Path.Combine(Folder(), name + ".gz")), CompressionMode.Decompress);
        using var memory = new MemoryStream();
        input.CopyTo(memory);
        return memory.ToArray();
    }

    private static string Folder([CallerFilePath] string file = "") => Path.Combine(Path.GetDirectoryName(file)!, "Golden");
}
