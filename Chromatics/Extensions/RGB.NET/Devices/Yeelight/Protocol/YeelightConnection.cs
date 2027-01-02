using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol
{
    // Single TCP connection to one Yeelight bulb on its LAN control port
    // (55443). Wraps a TcpClient and exposes the small subset of JSON-over-
    // TCP commands Chromatics actually paints with: set_rgb, set_bright,
    // set_power, set_ct_abx.
    //
    // Music Mode caveat (load-bearing for paint rate):
    //
    //   Yeelight's LAN protocol caps outbound commands at 60 per minute
    //   per bulb in the normal direction. That's well below any usable
    //   paint rate. Music Mode flips the direction - we tell the bulb our
    //   IP + a listening TCP port via `set_music`, the bulb opens a TCP
    //   connection BACK to us, and that reverse channel has no rate cap.
    //   Once Music Mode is on we can send 60+Hz updates without the bulb
    //   silently dropping frames.
    //
    //   Set up by YeelightConnection.EnterMusicModeAsync. If Music Mode
    //   fails (firewall blocks the reverse TCP, NAT in the way for a
    //   user on a corporate LAN, etc.) we fall back to the outbound
    //   connection. YeelightCommandLimiter counts what goes out there, and
    //   YeelightUpdateQueue waits for it.
    //
    // JSON wire format example (one line, newline-terminated):
    //
    //   {"id":1,"method":"set_rgb","params":[16711680,"smooth",30]}\r\n
    public sealed class YeelightConnection : IDisposable
    {
        // Yeelight's LAN protocol terminator. Every command is one JSON
        // object followed by CR+LF. The bulb parses one line at a time.
        private static readonly byte[] LineTerminator = new byte[] { 0x0D, 0x0A };

        // We use Smooth transitions with a tiny duration (30ms). Sudden
        // jumps in colour look harsh on Yeelight Color 1S / Color 1 because
        // the firmware step-functions otherwise; 30ms smooth blends frames
        // into a continuous gradient without adding perceptible lag at
        // 30Hz paint cadence. Smooth durations below 30ms are silently
        // rounded up to 30 by the firmware.
        private const int SmoothDurationMs = 30;

        private readonly IPEndPoint _endpoint;
        private readonly YeelightCommandLimiter _limiter;
        private TcpClient _client;
        private NetworkStream _stream;
        private TcpClient _musicClient;
        private NetworkStream _musicStream;
        private int _nextId;
        private volatile bool _isDisposed;

        /// <param name="limiter">Shared by every connection to the same light, which keeps its count when we reconnect.</param>
        public YeelightConnection(IPEndPoint endpoint, YeelightCommandLimiter limiter = null)
        {
            _limiter = limiter ?? new YeelightCommandLimiter(TimeProvider.System);
            _endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        }

        public IPEndPoint Endpoint => _endpoint;
        public bool IsConnected => _client?.Connected == true;
        public bool IsMusicMode => _musicClient?.Connected == true;

        /// <summary>How long until the light takes this many commands. Always zero in Music Mode.</summary>
        public TimeSpan GetDelay(int commands) => _musicStream != null ? TimeSpan.Zero : _limiter.GetDelay(commands);

        // Establish the outbound control channel. Idempotent - if we're
        // already connected, no-op. Caller should not assume Music Mode is
        // on; use EnterMusicModeAsync separately and let it fall back.
        public async Task ConnectAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            if (IsConnected) return;
            _client?.Dispose();
            _client = new TcpClient { NoDelay = true };
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            try
            {
                await _client.ConnectAsync(_endpoint.Address, _endpoint.Port, cts.Token).ConfigureAwait(false);
                WatchForPowerCuts(_client.Client);
                _stream = _client.GetStream();
            }
            catch
            {
                _client?.Dispose();
                _client = null;
                _stream = null;
                throw;
            }
        }

        // Hand the bulb our IP + a local listening TCP port; the bulb will
        // open a TCP connection back to us. Returns true if Music Mode is
        // active afterwards. Falls back gracefully on any failure - the
        // outbound channel remains usable.
        //
        // We accept the reverse connection synchronously up to `acceptTimeout`,
        // then store the resulting socket. From that point on, command sends
        // go down the reverse channel; the outbound channel stays open as
        // a control / fallback path.
        public async Task<bool> EnterMusicModeAsync(IPAddress localAddress, TimeSpan acceptTimeout, CancellationToken cancellationToken = default)
        {
            if (!IsConnected) return false;
            if (localAddress == null) throw new ArgumentNullException(nameof(localAddress));

            // Only on the address the bulb is told to call.
            var listener = new TcpListener(localAddress, 0);
            try
            {
                listener.Start();
                int listenPort = ((IPEndPoint)listener.LocalEndpoint).Port;

                // Fire `set_music` on the outbound channel. Params:
                //   action: 1 (turn music mode on)
                //   host:   our IP as the bulb sees us
                //   port:   our listening port
                int id = NextId();
                string payload = $"{{\"id\":{id},\"method\":\"set_music\",\"params\":[1,\"{localAddress}\",{listenPort}]}}";
                await SendRawAsync(_stream, payload, cancellationToken).ConfigureAwait(false);

                // Wait for the bulb to dial back. Yeelight bulbs typically
                // connect in <500ms when on the same subnet.
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(acceptTimeout);

                Task<TcpClient> acceptTask = AcceptFromLampAsync(listener, cts.Token);
                Task winner = await Task.WhenAny(acceptTask, Task.Delay(acceptTimeout, cts.Token)).ConfigureAwait(false);

                if (winner == acceptTask && acceptTask.IsCompletedSuccessfully)
                {
                    _musicClient = acceptTask.Result;
                    _musicClient.NoDelay = true;
                    WatchForPowerCuts(_musicClient.Client);
                    _musicStream = _musicClient.GetStream();
                    return true;
                }

                // Accept lost the race - observe the task and discard any
                // late-arriving connection so the socket isn't leaked.
                _ = acceptTask.ContinueWith(
                    t => { try { t.Result?.Dispose(); } catch { /* discard */ } },
                    TaskContinuationOptions.OnlyOnRanToCompletion);

                // Reverse connect didn't happen in time. Tell the bulb to
                // turn Music Mode back off so we don't sit in a half-state.
                try
                {
                    int offId = NextId();
                    string off = $"{{\"id\":{offId},\"method\":\"set_music\",\"params\":[0]}}";
                    await SendRawAsync(_stream, off, cancellationToken).ConfigureAwait(false);
                }
                catch { /* best-effort cleanup */ }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                try { listener.Stop(); } catch { /* ignore */ }
            }
        }

        // Another device that connects first would get the colours, and the lamp would stay dark.
        private async Task<TcpClient> AcceptFromLampAsync(TcpListener listener, CancellationToken cancellationToken)
        {
            while (true)
            {
                var client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
                if (client.Client.RemoteEndPoint is IPEndPoint remote && remote.Address.Equals(_endpoint.Address)) return client;
                client.Dispose();
            }
        }

        // A bulb whose power is cut says nothing, and a connection without
        // traffic would look alive forever. Windows then asks it every few
        // seconds and closes the connection when no answer comes.
        private static void WatchForPowerCuts(Socket socket)
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, 10);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, 2);
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, 5);
        }

        /// <summary>Calls back once when the bulb is gone. Not when we close the connection ourselves.</summary>
        public void WatchForLoss(Action onLost) => _ = ReadUntilLostAsync(_musicStream ?? _stream, onLost);

        private async Task ReadUntilLostAsync(NetworkStream stream, Action onLost)
        {
            // The replies only confirm commands, so they are dropped.
            var buffer = new byte[1024];
            try
            {
                while (await stream.ReadAsync(buffer).ConfigureAwait(false) > 0) { }
            }
            catch (Exception ex) when (ex is System.IO.IOException or ObjectDisposedException) { }

            if (!_isDisposed) onLost();
        }

        /// <summary>
        /// Asks for the values of some properties. Empty for one the bulb does not
        /// have. Null without an answer. Only before Music Mode and
        /// <see cref="WatchForLoss"/>, which use the same replies.
        /// </summary>
        public async Task<string[]> GetPropertiesAsync(string[] names, TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            int id = NextId();
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(timeout);
            try
            {
                await SendRawAsync(_stream, JsonConvert.SerializeObject(new { id, method = "get_prop", @params = names }), deadline.Token).ConfigureAwait(false);

                var received = new StringBuilder();
                var buffer = new byte[1024];
                while (true)
                {
                    int count = await _stream.ReadAsync(buffer, deadline.Token).ConfigureAwait(false);
                    if (count == 0) return null;
                    received.Append(Encoding.UTF8.GetString(buffer, 0, count));

                    // The bulb also announces changes here, one JSON object a line.
                    var lines = received.ToString().Split("\r\n");
                    received.Clear().Append(lines[^1]);
                    foreach (var line in lines[..^1])
                        if (line.Length > 0 && JObject.Parse(line) is var reply && (int?)reply["id"] == id)
                            return reply["result"] is JArray values && values.Count == names.Length ? values.ToObject<string[]>() : null;
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Shows a saved colour again. The light has to be on for that.</summary>
        public async Task ShowAsync(YeelightLightState state, bool isBackground, CancellationToken cancellationToken = default)
        {
            var prefix = isBackground ? "bg_" : "";
            await SendCommandAsync(state.Mode switch
            {
                YeelightColorMode.Temperature => $"{{\"id\":{NextId()},\"method\":\"{prefix}set_ct_abx\",\"params\":[{state.Kelvin},\"smooth\",{SmoothDurationMs}]}}",
                YeelightColorMode.Hsv => $"{{\"id\":{NextId()},\"method\":\"{prefix}set_hsv\",\"params\":[{state.Hue},{state.Saturation},\"smooth\",{SmoothDurationMs}]}}",
                _ => $"{{\"id\":{NextId()},\"method\":\"{prefix}set_rgb\",\"params\":[{Math.Max(1, state.Rgb)},\"smooth\",{SmoothDurationMs}]}}",
            }, cancellationToken).ConfigureAwait(false);

            if (isBackground) await SetBackgroundBrightnessAsync(state.Brightness, cancellationToken).ConfigureAwait(false);
            else await SetBrightnessAsync(state.Brightness, cancellationToken).ConfigureAwait(false);
        }

        // Send one packed 24-bit RGB value. Encoded as `(R<<16) | (G<<8) | B`,
        // matching the protocol's `set_rgb` integer parameter.
        public Task SetRgbAsync(byte r, byte g, byte b, CancellationToken cancellationToken = default)
        {
            int packed = (r << 16) | (g << 8) | b;
            // Yeelight rejects rgb=0 (it's the "uninitialised" sentinel in
            // their state machine). Map it to (0,0,1) which is visually
            // indistinguishable from off but accepted by firmware.
            if (packed == 0) packed = 1;
            int id = NextId();
            string payload = $"{{\"id\":{id},\"method\":\"set_rgb\",\"params\":[{packed},\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        public Task SetBrightnessAsync(int percent, CancellationToken cancellationToken = default)
        {
            percent = Math.Clamp(percent, 1, 100);
            int id = NextId();
            string payload = $"{{\"id\":{id},\"method\":\"set_bright\",\"params\":[{percent},\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        public Task SetPowerAsync(bool on, CancellationToken cancellationToken = default)
        {
            int id = NextId();
            string state = on ? "on" : "off";
            string payload = $"{{\"id\":{id},\"method\":\"set_power\",\"params\":[\"{state}\",\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        // Background-light variants for dual-element bulbs (Bedside Lamp 2,
        // some ceiling lights). The bulb routes `bg_set_*` commands to the
        // secondary light element while `set_*` keeps driving the main one,
        // so calling both in the same frame addresses them independently.
        // Bulbs that don't have a background element silently ignore these.
        public Task SetBackgroundRgbAsync(byte r, byte g, byte b, CancellationToken cancellationToken = default)
        {
            int packed = (r << 16) | (g << 8) | b;
            if (packed == 0) packed = 1;
            int id = NextId();
            string payload = $"{{\"id\":{id},\"method\":\"bg_set_rgb\",\"params\":[{packed},\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        public Task SetBackgroundBrightnessAsync(int percent, CancellationToken cancellationToken = default)
        {
            percent = Math.Clamp(percent, 1, 100);
            int id = NextId();
            string payload = $"{{\"id\":{id},\"method\":\"bg_set_bright\",\"params\":[{percent},\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        public Task SetBackgroundPowerAsync(bool on, CancellationToken cancellationToken = default)
        {
            int id = NextId();
            string state = on ? "on" : "off";
            string payload = $"{{\"id\":{id},\"method\":\"bg_set_power\",\"params\":[\"{state}\",\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        // Colour temperature in Kelvin (1700-6500 range per Yeelight spec).
        // Used when the incoming colour is grey-scale; produces better white
        // light than synthesising RGB(255,255,255) which the bulb interprets
        // as full RGB and rendering with a slight tint.
        public Task SetColorTemperatureAsync(int kelvin, CancellationToken cancellationToken = default)
        {
            kelvin = Math.Clamp(kelvin, 1700, 6500);
            int id = NextId();
            string payload = $"{{\"id\":{id},\"method\":\"set_ct_abx\",\"params\":[{kelvin},\"smooth\",{SmoothDurationMs}]}}";
            return SendCommandAsync(payload, cancellationToken);
        }

        // Best-effort write to whichever channel is active (Music Mode if up,
        // outbound otherwise). Throws on a fully-broken connection; caller
        // is expected to surface that to the UpdateQueue which will mark the
        // device for reconnect.
        private Task SendCommandAsync(string payload, CancellationToken cancellationToken)
        {
            NetworkStream target = _musicStream ?? _stream;
            if (target == null) throw new InvalidOperationException("Yeelight connection is not open.");
            return SendRawAsync(target, payload, cancellationToken);
        }

        private async Task SendRawAsync(NetworkStream stream, string payload, CancellationToken cancellationToken)
        {
            if (stream != _musicStream) _limiter.Count();

            // In one piece, or two commands sent at once get mixed up.
            byte[] bytes = [.. Encoding.UTF8.GetBytes(payload), .. LineTerminator];
            await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        private int NextId() => Interlocked.Increment(ref _nextId);

        public void Dispose()
        {
            _isDisposed = true;
            try { _musicStream?.Dispose(); } catch { /* ignore */ }
            try { _musicClient?.Dispose(); } catch { /* ignore */ }
            try { _stream?.Dispose(); } catch { /* ignore */ }
            try { _client?.Dispose(); } catch { /* ignore */ }
        }
    }
}
