using System;

namespace Chromatics.Extensions.RGB.NET.Decorators
{
    /// <summary>
    /// Joins small audio packets into blocks big enough to analyse. Windows
    /// delivers about 10 ms at a time, which is shorter than one FFT window.
    /// </summary>
    public sealed class AudioFrameCollector
    {
        private readonly byte[] _block;
        private int _filled;

        public AudioFrameCollector(int framesPerBlock, int bytesPerFrame)
        {
            _block = new byte[framesPerBlock * bytesPerFrame];
        }

        /// <summary>
        /// Calls <paramref name="onBlock"/> for each block the packet completes.
        /// The block is reused, so it is only valid during the call.
        /// </summary>
        public void Add(ReadOnlySpan<byte> packet, Action<byte[]> onBlock)
        {
            while (!packet.IsEmpty)
            {
                int count = Math.Min(packet.Length, _block.Length - _filled);
                packet[..count].CopyTo(_block.AsSpan(_filled));
                packet = packet[count..];
                _filled += count;

                if (_filled < _block.Length) return;
                _filled = 0;
                onBlock(_block);
            }
        }
    }
}
