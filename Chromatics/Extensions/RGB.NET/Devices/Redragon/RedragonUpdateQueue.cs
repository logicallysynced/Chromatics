using Chromatics.Core;
using Chromatics.Extensions.RGB.NET.Devices.Redragon.Protocol;
using HidSharp;
using RGB.NET.Core;
using RGB.NET.Core.Provider;
using System;
using System.IO;
using System.Threading;

namespace Chromatics.Extensions.RGB.NET.Devices.Redragon
{
    /// <summary>Sends the one colour of a mouse. The mouse cannot tell which effect it showed before, so none is put back.</summary>
    public class RedragonUpdateQueue(DeviceUpdateLoop loop, RedragonClientDefinition def, HidStream stream) : OwnUpdateQueue(loop)
    {
        private readonly Lock _lock = new();

        // Windows refuses a feature report that is shorter than the longest one of the interface.
        private readonly byte[] _report = new byte[Math.Max(RedragonMouseProtocol.ReportLength, stream.Device.GetMaxFeatureReportLength())];

        private bool _isReady;
        private (byte R, byte G, byte B)? _sentColor;

        protected override void ResetCache()
        {
            lock (_lock)
            {
                _isReady = false;
                _sentColor = null;
            }
        }

        protected override bool Paint(ReadOnlySpan<LedUpdate<LedId>> changed)
        {
            lock (_lock)
            {
                if (IsSilent) return true;

                ToRgb255(changed[0].Color, out var r, out var g, out var b);
                if (_sentColor == (r, g, b)) return true;

                _sentColor = null;
                try
                {
                    if (!_isReady) TakeOver();

                    RedragonMouseProtocol.BuildSetColor(_report, r, g, b);
                    SendAndApply();
                    _sentColor = (r, g, b);
                    return true;
                }
                catch (Exception ex) when (ex is IOException or ObjectDisposedException or TimeoutException)
                {
                    Logger.WriteVerbose($"[Redragon] {def.Product}: write failed ({ex.Message}).");
                    if (ex is not TimeoutException) LoseConnection();
                    return false;
                }
            }
        }

        // An effect of the mouse, such as a rainbow, would paint over the colours.
        private void TakeOver()
        {
            RedragonMouseProtocol.BuildSetProfile(_report, 0);
            SendAndApply();
            RedragonMouseProtocol.BuildSetMode(_report, RedragonMouseProtocol.Mode_Static);
            SendAndApply();
            _isReady = true;
        }

        private void SendAndApply()
        {
            stream.SetFeature(_report);
            RedragonMouseProtocol.BuildApply(_report);
            stream.SetFeature(_report);
        }
    }
}
