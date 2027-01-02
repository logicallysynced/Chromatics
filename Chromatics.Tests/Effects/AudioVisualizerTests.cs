using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using NAudio.Wave;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

public sealed class AudioVisualizerTests : IDisposable
{
    private static readonly Color _quiet = Rgb.Of(0, 255, 0), _loud = Rgb.Of(255, 0, 0);

    private readonly List<FakeSource> _sources = [];
    private readonly AudioLoopback _audio;
    private WaveFormat _format = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
    private bool _isMissing;

    public AudioVisualizerTests() => _audio = new AudioLoopback(Open, TimeSpan.FromMilliseconds(20));

    public void Dispose()
    {
        lock (_sources) foreach (var source in _sources) source.Dispose();
    }

    [Theory]
    [InlineData(32, true)]
    [InlineData(16, false)]
    [InlineData(24, false)]
    [InlineData(32, false)]
    public async Task Sound_LightsTheBarsFromTheBottom(int bits, bool isFloat)
    {
        _format = isFloat ? WaveFormat.CreateIeeeFloatWaveFormat(48000, 2) : new WaveFormat(48000, bits, 2);
        var stage = new EffectStage(new EffectVariant("keyboard") { Keyboard = Chromatics.Enums.KeyboardLocalization.qwerty });
        var effect = Show(stage);

        await PlayAsync(stage);

        Assert.NotEqual([0, 0, 0], stage.ColourOf(stage.Leds.Single(l => l.Id == LedId.Keyboard_LeftCtrl)));
        Assert.Equal([0, 0, 0], stage.ColourOf(stage.Leds.Single(l => l.Id == LedId.Keyboard_Escape)));
        stage.Group.RemoveDecorator(effect);
    }

    [Fact]
    public async Task ADeviceWithOneRow_LightsUpToo()
    {
        var stage = new EffectStage(new EffectVariant("one light") { StripLights = 1 });
        var effect = Show(stage);

        await PlayAsync(stage);

        Assert.Equal([255, 0, 0], stage.ColourOf(stage.Leds[0]));
        stage.Group.RemoveDecorator(effect);
    }

    [Fact]
    public async Task Devices_ShareOneCapture_ThatClosesAfterTheLast()
    {
        var first = _audio.Listen(_ => { });
        var second = _audio.Listen(_ => { });
        await Wait.UntilAsync(() => Started() == 1);

        first.Dispose();
        first.Dispose();
        await Task.Delay(60, TestContext.Current.CancellationToken);
        Assert.False(Source(0).IsDisposed);

        second.Dispose();
        await Wait.UntilAsync(() => Source(0).IsDisposed);
        Assert.Equal(1, Started());

        using var again = _audio.Listen(_ => { });
        await Wait.UntilAsync(() => Started() == 2);
    }

    [Fact]
    public async Task TheCapture_StartsAgain_WhenTheSoundMovesOrComesBack()
    {
        int heard = 0;
        using var listening = _audio.Listen(_ => Interlocked.Increment(ref heard));
        await Wait.UntilAsync(() => Started() == 1);

        _isMissing = true;
        Source(0).HasEnded = true;
        await Wait.UntilAsync(() => Source(0).IsDisposed);
        await Task.Delay(60, TestContext.Current.CancellationToken);
        Assert.Equal(1, Started());

        _isMissing = false;
        await Wait.UntilAsync(() => Started() == 2);
        Source(1).Play();
        Assert.True(heard > 0);
    }

    private AudioVisualizerEffect Show(EffectStage stage)
    {
        var effect = new AudioVisualizerEffect(stage.Group, [_quiet, _loud], stage.Surface, audio: _audio);
        stage.Show(nameof(AudioVisualizerEffect), effect);
        return effect;
    }

    private async Task PlayAsync(EffectStage stage)
    {
        await Wait.UntilAsync(() => Started() == 1);
        for (int frame = 0; frame < 20; frame++)
        {
            Source(0).Play();
            stage.Step(0.05);
        }
    }

    private IAudioSource Open()
    {
        if (_isMissing) throw new InvalidOperationException("no output");
        var source = new FakeSource(_format);
        lock (_sources) _sources.Add(source);
        return source;
    }

    private int Started()
    {
        lock (_sources) return _sources.Count(s => s.IsStarted);
    }

    private FakeSource Source(int index)
    {
        lock (_sources) return _sources[index];
    }

    private sealed class FakeSource(WaveFormat format) : IAudioSource
    {
        private AudioReceivedHandler? _onReceived;

        public WaveFormat Format => format;
        public bool HasEnded { get; set; }
        public bool IsStarted => _onReceived != null;
        public bool IsDisposed { get; private set; }

        public void Start(AudioReceivedHandler onReceived) => Volatile.Write(ref _onReceived, onReceived);
        public void Dispose() => IsDisposed = true;

        // Clicks hold every frequency.
        public void Play()
        {
            int frames = format.SampleRate / 20, width = format.BitsPerSample / 8;
            var audio = new byte[frames * format.BlockAlign];
            for (int i = 200; i < frames * format.Channels; i += 200)
            {
                byte[] sample = format.Encoding == WaveFormatEncoding.IeeeFloat
                    ? BitConverter.GetBytes(0.9f)
                    : BitConverter.GetBytes((int)(0.9 * int.MaxValue))[(4 - width)..];
                sample.CopyTo(audio, i * width);
            }

            _onReceived!(audio);
        }
    }
}
