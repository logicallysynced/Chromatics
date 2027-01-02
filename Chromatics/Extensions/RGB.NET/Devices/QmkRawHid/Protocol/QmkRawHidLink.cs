using HidSharp;
using System;
using System.Diagnostics;

namespace Chromatics.Extensions.RGB.NET.Devices.QmkRawHid.Protocol
{
    /// <summary>Sends commands to a QMK keyboard and finds the answer that belongs to a question.</summary>
    internal sealed class QmkRawHidLink
    {
        private readonly HidStream _stream;
        private readonly byte[] _request;
        private readonly byte[] _reply;
        private bool _isAnswerMissing;

        /// <param name="inputReportLength">As Windows reports it, with the report id byte in front.</param>
        /// <param name="outputReportLength">As Windows reports it, with the report id byte in front.</param>
        public QmkRawHidLink(HidStream stream, int inputReportLength, int outputReportLength)
        {
            _stream = stream;
            _stream.ReadTimeout = _stream.WriteTimeout = QmkRawHidConstants.ResponseTimeoutMs;
            _reply = new byte[inputReportLength];
            _request = new byte[outputReportLength];
        }

        public delegate void Build(Span<byte> payload);

        public int PayloadBytes => _request.Length - 1;

        public void Send(Build build)
        {
            build(_request.AsSpan(1));
            _stream.Write(_request);
        }

        /// <summary>
        /// Waits for the answer that starts like the question. Others can come
        /// first: VIA answers every command, and Windows gives each app the
        /// answers to all apps.
        /// </summary>
        /// <param name="echo">How many bytes of the question the answer repeats.</param>
        /// <returns>The answer, valid until the next question. Empty if the keyboard does not know the command.</returns>
        /// <exception cref="TimeoutException">No answer came.</exception>
        public ReadOnlySpan<byte> Ask(int echo, Build build)
        {
            if (_isAnswerMissing) Drain();
            Send(build);
            _isAnswerMissing = true;
            var question = _request.AsSpan(1, echo);
            var watch = Stopwatch.StartNew();
            do
            {
                var reply = _reply.AsSpan(0, _stream.Read(_reply, 0, _reply.Length));
                if (reply.Length <= echo) continue;

                reply = reply[1..];
                if (reply.StartsWith(question))
                {
                    _isAnswerMissing = false;
                    return reply;
                }
                if (echo > 1 && reply[0] == ViaProtocol.Id_Unhandled && reply[1..].StartsWith(question[1..]))
                {
                    _isAnswerMissing = false;
                    return [];
                }
            }
            while (watch.ElapsedMilliseconds < QmkRawHidConstants.ResponseTimeoutMs);
            throw new TimeoutException("The keyboard did not answer.");
        }

        // An answer that is only late would pass for the answer to the next question.
        private void Drain()
        {
            var watch = Stopwatch.StartNew();
            try
            {
                while (_stream.Read(_reply, 0, _reply.Length) >= 0 && watch.ElapsedMilliseconds < QmkRawHidConstants.ResponseTimeoutMs) { }
            }
            catch (TimeoutException) { /* nothing left */ }
        }
    }
}
