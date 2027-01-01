using Chromatics.Core;
using Chromatics.Extensions.RGB.NET.Devices.EVision.Protocol;
using HidSharp;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.IO;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.EVision
{
    /// <summary>
    /// Sends whole frames to one keyboard. Each one is written to its flash
    /// memory, so a frame that shows nothing new is never sent. The keyboard cannot
    /// tell which effect it showed before, so none is put back.
    /// </summary>
    public class EVisionUpdateQueue(DeviceUpdateLoop loop, EVisionClientDefinition def, HidStream stream) : OwnUpdateQueue(loop)
    {
        private readonly Lock _lock = new();

        // The colours the keyboard should show. Three bytes for each light.
        private readonly byte[] _colors = new byte[EVisionKeyboardProtocol.ColorBufferSize];

        // Whether it shows them. What it showed before Chromatics is unknown.
        private bool _isSent;

        private readonly byte[] _report = new byte[EVisionKeyboardProtocol.ReportLength];
        private readonly byte[] _answer = new byte[EVisionKeyboardProtocol.ReportLength];

        protected override void ResetCache()
        {
            lock (_lock) _isSent = false;
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;

                foreach (var (key, color) in changed)
                {
                    var slot = (int)key - (int)LedId.Custom1;
                    if (slot is < 0 or >= EVisionKeyboardProtocol.TotalLeds) continue;

                    ToRgb255(color, out var r, out var g, out var b);
                    var led = _colors.AsSpan(slot * 3, 3);
                    if (led[0] == r && led[1] == g && led[2] == b) continue;

                    (led[0], led[1], led[2]) = (r, g, b);
                    _isSent = false;
                }
                if (_isSent) return true;

                try
                {
                    SendFrame();
                    return _isSent = true;
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException)
                {
                    // A late answer would be taken for the next one, so a missing one also ends the connection.
                    Logger.WriteVerbose($"[EVision] {def.Product}: write failed ({ex.Message}).");
                    LoseConnection();
                    return false;
                }
            }
        }

        private void SendFrame()
        {
            EVisionKeyboardProtocol.BuildBegin(_report);
            Send();
            for (var chunk = 0; chunk < EVisionKeyboardProtocol.ChunksPerFrame; chunk++)
            {
                EVisionKeyboardProtocol.BuildDataChunk(_report, _colors, chunk);
                Send();
            }
            EVisionKeyboardProtocol.BuildEnd(_report);
            Send();
        }

        // The keyboard ignores a report that comes before the answer to the last one is read.
        private void Send()
        {
            stream.Write(_report);
            stream.ReadExactly(_answer);
        }
    }
}
