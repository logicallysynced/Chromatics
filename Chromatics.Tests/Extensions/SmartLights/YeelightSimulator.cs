using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Chromatics.Tests.Extensions.SmartLights;

/// <summary>A Yeelight lamp on a local port, with its second light and Music Mode. Written from the Yeelight protocol document.</summary>
internal sealed class YeelightSimulator : IDisposable
{
    private readonly ConcurrentBag<TcpClient> _connections = [];
    private readonly ConcurrentDictionary<string, string> _state = new();
    private readonly int _port;
    private TcpListener? _listener;

    public YeelightSimulator()
    {
        Reset();
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        _port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = AcceptAsync(_listener);
    }

    public IPEndPoint Endpoint => new(IPAddress.Loopback, _port);

    /// <summary>Says nothing when asked what it shows.</summary>
    public bool IsMute { get; init; }

    public string this[string property]
    {
        get => _state[property];
        set => _state[property] = value;
    }

    public ConcurrentQueue<string> Commands { get; } = new();

    /// <summary>Lines that were not one JSON object.</summary>
    public ConcurrentQueue<string> Garbage { get; } = new();

    public int MusicConnections;

    /// <summary>Another device on the network connects before the lamp does.</summary>
    public bool HasStranger { get; init; }

    public volatile bool WasStrangerRefused;

    /// <summary>How many more commands it takes outside of Music Mode. It ignores the rest.</summary>
    public int CommandsLeft = 60;

    public void CutPower()
    {
        _listener?.Stop();
        _listener = null;
        while (_connections.TryTake(out var connection)) connection.Dispose();
    }

    public void ReturnPower()
    {
        Reset();
        _listener = new TcpListener(IPAddress.Loopback, _port);
        _listener.Start();
        _ = AcceptAsync(_listener);
    }

    public void Dispose() => CutPower();

    /// <summary>Warm white at half brightness, as after a power cut.</summary>
    private void Reset()
    {
        foreach (var prefix in (string[])["", "bg_"])
        {
            _state[prefix + "power"] = "on";
            _state[prefix == "" ? "color_mode" : "bg_lmode"] = "2";
            _state[prefix + "rgb"] = "16777215";
            _state[prefix + "ct"] = "2700";
            _state[prefix + "hue"] = "0";
            _state[prefix + "sat"] = "0";
            _state[prefix + "bright"] = "50";
        }
    }

    private async Task AcceptAsync(TcpListener listener)
    {
        while (true)
        {
            try { _ = ServeAsync(await listener.AcceptTcpClientAsync()); }
            catch (Exception ex) when (ex is ObjectDisposedException or SocketException or InvalidOperationException) { return; }
        }
    }

    private async Task ServeAsync(TcpClient connection, bool isMusic = false)
    {
        _connections.Add(connection);
        try
        {
            var stream = connection.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            while (await reader.ReadLineAsync() is { } line)
                if (!isMusic && Interlocked.Decrement(ref CommandsLeft) < 0) continue;
                else if (Handle(line) is { } reply) await stream.WriteAsync(Encoding.UTF8.GetBytes(reply + "\r\n"));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
    }

    private string? Handle(string line)
    {
        JObject command;
        try { command = JObject.Parse(line); }
        catch (Newtonsoft.Json.JsonException)
        {
            Garbage.Enqueue(line);
            return null;
        }

        var method = (string)command["method"]!;
        var values = (JArray)command["params"]!;
        Commands.Enqueue(method);

        if (method == "get_prop")
        {
            if (IsMute) return null;
            var result = new JArray(values.Select(v => _state.GetValueOrDefault((string)v!, "")));

            // Lamps announce changes on the same connection, also right before an answer.
            return "{\"method\":\"props\",\"params\":{\"power\":\"on\"}}\r\n" + new JObject { ["id"] = command["id"], ["result"] = result }.ToString(Newtonsoft.Json.Formatting.None);
        }

        if (method == "set_music")
        {
            if ((int)values[0] == 1) _ = CallBackAsync((string)values[1]!, (int)values[2]);
        }
        else if (!Set(method, values))
            return $"{{\"id\":{command["id"]},\"error\":{{\"code\":-5001,\"message\":\"invalid command\"}}}}";

        return $"{{\"id\":{command["id"]},\"result\":[\"ok\"]}}";
    }

    private async Task CallBackAsync(string host, int port)
    {
        if (HasStranger)
        {
            var stranger = new TcpClient(new IPEndPoint(IPAddress.Parse("127.0.0.2"), 0));
            await stranger.ConnectAsync(host, port);
            _connections.Add(stranger);
            _ = Task.Run(async () =>
            {
                try { WasStrangerRefused = await stranger.GetStream().ReadAsync(new byte[1]) == 0; }
                catch (IOException) { WasStrangerRefused = true; }
            });
        }

        var connection = new TcpClient();
        await connection.ConnectAsync(host, port);
        Interlocked.Increment(ref MusicConnections);
        await ServeAsync(connection, isMusic: true);
    }

    private bool Set(string method, JArray values)
    {
        var prefix = method.StartsWith("bg_") ? "bg_" : "";
        var mode = prefix == "" ? "color_mode" : "bg_lmode";
        var value = (string)values[0]!;
        if (method == prefix + "set_power")
        {
            _state[prefix + "power"] = value;
            return true;
        }

        // A light that is off takes no colour.
        if (_state[prefix + "power"] == "off") return false;

        switch (method[prefix.Length..])
        {
            case "set_rgb" when value != "0": (_state[prefix + "rgb"], _state[mode]) = (value, "1"); return true;
            case "set_ct_abx": (_state[prefix + "ct"], _state[mode]) = (value, "2"); return true;
            case "set_hsv": (_state[prefix + "hue"], _state[prefix + "sat"], _state[mode]) = (value, (string)values[1]!, "3"); return true;
            case "set_bright": _state[prefix + "bright"] = value; return true;
            default: return false;
        }
    }
}
