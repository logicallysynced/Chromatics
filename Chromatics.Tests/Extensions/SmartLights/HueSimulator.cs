using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Chromatics.Tests.Extensions.SmartLights;

/// <summary>A Hue bridge. It sits where the network would be, so nothing is sent. The properties are about the first bulb.</summary>
internal sealed class HueSimulator(int bulbs = 1) : HttpMessageHandler
{
    private readonly Bulb[] _bulbs = [.. Enumerable.Range(1, bulbs).Select(i => new Bulb(i, i == 1 ? "Hue bulb" : $"Hue bulb {i}"))];

    private JObject _state => _bulbs[0].State;

    public const string Address = "127.0.0.1";

    public volatile bool IsAway;

    /// <summary>Takes requests and never answers them, like a bridge without power.</summary>
    public volatile bool IsHanging;

    /// <summary>Like <see cref="IsHanging"/>, but only when it is asked about one bulb.</summary>
    public volatile bool IsHangingOnBulbs;

    /// <summary>The user removed Chromatics in the Hue app.</summary>
    public volatile bool IsPairingGone;

    /// <summary>When each request came in.</summary>
    public ConcurrentQueue<DateTime> Requests { get; } = new();

    /// <summary>Makes every bulb a white one. Those refuse a request with a colour.</summary>
    public void TakeColoursAway()
    {
        foreach (var bulb in _bulbs) bulb.State.Remove("color");
    }

    /// <summary>Whether the bulb has power.</summary>
    public volatile bool IsBulbConnected = true;

    /// <summary>How many of the next writes the bridge refuses.</summary>
    public int WritesToRefuse;

    /// <summary>How many of the next writes the bridge accepts, but answers with an error and does not apply.</summary>
    public volatile int WritesWithErrors;

    public volatile int Errors;

    public ConcurrentQueue<string> Writes { get; } = new();

    public bool IsOn
    {
        get { lock (_state) return (bool)_state["on"]!["on"]!; }
        set { lock (_state) _state["on"]!["on"] = value; }
    }

    public double Brightness { get { lock (_state) return (double)_state["dimming"]!["brightness"]!; } }

    public double X { get { lock (_state) return (double)_state["color"]!["xy"]!["x"]!; } }

    public void ShowOwnColour()
    {
        lock (_state) _state["color"] = Color(0.5, 0.4);
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(DateTime.UtcNow);
        if (IsHanging || (IsHangingOnBulbs && request.Method == HttpMethod.Get && _bulbs.Any(b => request.RequestUri!.AbsolutePath.EndsWith(b.Id)))) await Task.Delay(Timeout.Infinite, cancellationToken);
        if (IsAway) throw new HttpRequestException("No route to the bridge.");
        if (IsPairingGone) return Answer(HttpStatusCode.Forbidden, "");

        var path = request.RequestUri!.AbsolutePath;
        if (request.Method == HttpMethod.Put)
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (WritesToRefuse > 0)
            {
                WritesToRefuse--;
                return Answer(HttpStatusCode.ServiceUnavailable, "<html>busy</html>");
            }

            if (WritesWithErrors > 0)
            {
                WritesWithErrors--;
                Errors++;
                return Answer(HttpStatusCode.OK, """{"errors":[{"description":"device (light) has communication issues, command may not have effect"}],"data":[]}""");
            }

            var change = JObject.Parse(body);
            var target = _bulbs.Single(b => path.EndsWith(b.Id)).State;
            lock (target)
            {
                if (change["color"] != null && target["color"] == null)
                {
                    Errors++;
                    return Answer(HttpStatusCode.OK, """{"errors":[{"description":"attribute (color) is not available"}],"data":[]}""");
                }
                target.Merge(change);
            }
            Writes.Enqueue(body);
            return Data(new JObject { ["rid"] = path[(path.LastIndexOf('/') + 1)..], ["rtype"] = "light" });
        }

        if (path.EndsWith("/device"))
            return Data([.. _bulbs.Select(b => new JObject { ["id"] = b.Device, ["type"] = "device", ["product_data"] = new JObject { ["model_id"] = "LCA001" } })]);
        if (path.EndsWith("/zigbee_connectivity"))
            return Data([.. _bulbs.Select(b => new JObject { ["id"] = Guid.NewGuid().ToString(), ["type"] = "zigbee_connectivity", ["owner"] = b.Owner, ["status"] = IsBulbConnected ? "connected" : "connectivity_issue" })]);

        return Data([.. _bulbs.Where(b => path.EndsWith("/light") || path.EndsWith(b.Id)).Select(b => b.Describe())]);
    }

    // The ids stay the same, or a saved device of an earlier test gets in the way.
    private sealed class Bulb(int number, string name)
    {
        public readonly string Id = new Guid(number, 1, 0, new byte[8]).ToString();
        public readonly string Device = new Guid(number, 2, 0, new byte[8]).ToString();

        public readonly JObject State = new()
        {
            ["on"] = new JObject { ["on"] = true },
            ["dimming"] = new JObject { ["brightness"] = 40.0 },
            ["color"] = Color(0.5, 0.4),
        };

        public JObject Owner => new() { ["rid"] = Device, ["rtype"] = "device" };

        public JObject Describe()
        {
            JObject light;
            lock (State) light = (JObject)State.DeepClone();
            (light["id"], light["type"], light["owner"]) = (Id, "light", Owner);
            light["metadata"] = new JObject { ["name"] = name };
            return light;
        }
    }

    private static JObject Color(double x, double y) => new() { ["xy"] = new JObject { ["x"] = x, ["y"] = y } };

    private static HttpResponseMessage Data(params JObject[] items) =>
        Answer(HttpStatusCode.OK, new JObject { ["errors"] = new JArray(), ["data"] = new JArray(items.Cast<object>().ToArray()) }.ToString());

    private static HttpResponseMessage Answer(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
