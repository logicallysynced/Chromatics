using Chromatics.Core;
using Chromatics.Enums;
using NAudio.CoreAudioApi;
using NAudio.Dsp;
using NAudio.Wave;
using System;
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Decorators
{
    /// <summary>What the PC plays, as raw sound.</summary>
    public interface IAudioSource : IDisposable
    {
        WaveFormat Format { get; }

        /// <summary>True once no more sound will come, or Windows plays on another device.</summary>
        bool HasEnded { get; }

        /// <summary>The bytes are only valid during the call, which comes on another thread.</summary>
        void Start(AudioReceivedHandler onReceived);
    }

    public delegate void AudioReceivedHandler(ReadOnlySpan<byte> audio);

    /// <summary>
    /// Listens to what the PC plays and hands out its spectrum. All devices share
    /// one capture. It runs while anybody listens, and starts again when the
    /// sound moves to another output.
    /// </summary>
    public sealed class AudioLoopback
    {
        /// <summary>How many magnitudes a spectrum has.</summary>
        public const int Bins = FftLength / 2;

        // The bars fall a little with every analysis, so this rate is part of
        // how the effect looks.
        private const int AnalysesPerSecond = 20;
        private const int FftLength = 1024;

        public static AudioLoopback Default { get; } = new(() => new WasapiSource(), TimeSpan.FromSeconds(2));

        private readonly Func<IAudioSource> _open;
        private readonly TimeSpan _checkEvery;
        private readonly Lock _lock = new();
        private ImmutableList<Action<float[]>> _listeners = [];
        private CancellationTokenSource _running;
        private bool _hasReported;

        public AudioLoopback(Func<IAudioSource> open, TimeSpan checkEvery)
        {
            _open = open;
            _checkEvery = checkEvery;
        }

        /// <summary>
        /// Calls back on the capture thread with each spectrum until the result is
        /// disposed. The array is reused, so it is only valid during the call.
        /// </summary>
        public IDisposable Listen(Action<float[]> onSpectrum)
        {
            lock (_lock)
            {
                _listeners = _listeners.Add(onSpectrum);
                if (_running == null)
                {
                    _running = new CancellationTokenSource();
                    var token = _running.Token;
                    // Opening and closing a capture can take a while, and the caller is the game loop.
                    new Thread(() => Run(token)) { IsBackground = true, Name = "AudioLoopback" }.Start();
                }
            }

            return new Listener(this, onSpectrum);
        }

        private void Stop(Action<float[]> onSpectrum)
        {
            lock (_lock)
            {
                _listeners = _listeners.Remove(onSpectrum);
                if (!_listeners.IsEmpty || _running == null) return;
                _running.Cancel();
                _running = null;
            }
        }

        private void Run(CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using var source = _open();
                    var analysis = new Analysis(source.Format, spectrum => Publish(spectrum, stop));
                    source.Start(analysis.Add);
                    while (!stop.WaitHandle.WaitOne(_checkEvery) && !source.HasEnded) { }
                }
                catch (Exception ex)
                {
                    Report(ex);
                    stop.WaitHandle.WaitOne(_checkEvery);
                }
            }
        }

        private void Publish(float[] spectrum, CancellationToken stop)
        {
            // A new capture can already be running while this one closes.
            if (stop.IsCancellationRequested) return;
            foreach (var listener in _listeners) listener(spectrum);
        }

        private void Report(Exception ex)
        {
            // It tries again every few seconds.
            if (_hasReported) return;
            _hasReported = true;
            Logger.WriteConsole(LoggerTypes.Error, $"The Audio Visualizer can't hear what your PC is playing, and will keep trying: {ex.Message}", forwardToSentry: false);
        }

        private sealed class Listener(AudioLoopback owner, Action<float[]> onSpectrum) : IDisposable
        {
            private int _isDisposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _isDisposed, 1) == 0) owner.Stop(onSpectrum);
            }
        }

        private sealed class Analysis
        {
            private static readonly float[] _window = CreateWindow();

            private readonly AudioFrameCollector _collector;
            private readonly Action<float[]> _onSpectrum;
            private readonly int _channels, _bytesPerSample;
            private readonly bool _isFloat;
            private readonly Complex[] _fft = new Complex[FftLength];
            private readonly float[] _spectrum = new float[Bins];

            public Analysis(WaveFormat format, Action<float[]> onSpectrum)
            {
                var plain = format is WaveFormatExtensible extensible ? extensible.ToStandardWaveFormat() : format;
                _isFloat = plain.Encoding == WaveFormatEncoding.IeeeFloat && plain.BitsPerSample == 32;
                if (!_isFloat && (plain.Encoding != WaveFormatEncoding.Pcm || plain.BitsPerSample is not (16 or 24 or 32)))
                    throw new NotSupportedException($"The sound format {plain.Encoding} with {plain.BitsPerSample} bits is not supported.");

                _channels = format.Channels;
                _bytesPerSample = plain.BitsPerSample / 8;
                _onSpectrum = onSpectrum;
                _collector = new AudioFrameCollector(Math.Max(FftLength, format.SampleRate / AnalysesPerSecond), _channels * _bytesPerSample);
            }

            public void Add(ReadOnlySpan<byte> audio) => _collector.Add(audio, Analyse);

            private void Analyse(byte[] block)
            {
                for (int i = 0; i < FftLength; i++)
                {
                    float sum = 0;
                    for (int channel = 0; channel < _channels; channel++)
                        sum += Sample(block.AsSpan((i * _channels + channel) * _bytesPerSample, _bytesPerSample));
                    _fft[i] = new Complex { X = sum / _channels * _window[i], Y = 0 };
                }

                FastFourierTransform.FFT(true, (int)Math.Log2(FftLength), _fft);

                for (int i = 0; i < Bins; i++)
                    _spectrum[i] = (float)Math.Sqrt(_fft[i].X * _fft[i].X + _fft[i].Y * _fft[i].Y);

                _onSpectrum(_spectrum);
            }

            private float Sample(ReadOnlySpan<byte> bytes) => _bytesPerSample switch
            {
                2 => BinaryPrimitives.ReadInt16LittleEndian(bytes) / 32768f,
                3 => ((bytes[0] << 8 | bytes[1] << 16 | bytes[2] << 24) >> 8) / 8388608f,
                _ when _isFloat => BinaryPrimitives.ReadSingleLittleEndian(bytes),
                _ => BinaryPrimitives.ReadInt32LittleEndian(bytes) / 2147483648f,
            };

            private static float[] CreateWindow()
            {
                var window = new float[FftLength];
                for (int i = 0; i < FftLength; i++)
                    window[i] = 0.54f - 0.46f * (float)Math.Cos(2 * Math.PI * i / (FftLength - 1));
                return window;
            }
        }

        private sealed class WasapiSource : IAudioSource
        {
            private readonly MMDeviceEnumerator _devices = new();
            private readonly WasapiRecorder _recorder;
            private readonly string _deviceId;
            private volatile bool _hasStopped;

            public WasapiSource()
            {
                try
                {
                    using var device = _devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
                    _deviceId = device.ID;
                    _recorder = new WasapiRecorderBuilder().WithDevice(device).WithLoopbackCapture().Build();
                    _recorder.RecordingStopped += (_, _) => _hasStopped = true;
                }
                catch
                {
                    _devices.Dispose();
                    throw;
                }
            }

            public WaveFormat Format => _recorder.WaveFormat;

            public bool HasEnded
            {
                get
                {
                    if (_hasStopped) return true;
                    using var device = _devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Console);
                    return device.ID != _deviceId;
                }
            }

            public void Start(AudioReceivedHandler onReceived)
            {
                _recorder.DataAvailable += (buffer, _, _, _) => onReceived(buffer);
                _recorder.StartRecording();
            }

            public void Dispose()
            {
                _recorder.Dispose();
                _devices.Dispose();
            }
        }
    }
}
