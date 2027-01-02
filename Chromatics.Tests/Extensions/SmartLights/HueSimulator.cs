using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Newtonsoft.Json.Linq;

namespace Chromatics.Tests.Extensions.SmartLights;

/// <summary>A Hue bridge with one bulb. It sits where the network would be, so nothing is sent.</summary>
internal sealed class HueSimulator : HttpMessageHandler
{
    private static readonly string _light = Guid.NewGuid().ToString();
    private static readonly string _device = Guid.NewGuid().ToString();
    private readonly JObject _state = new()
    {
        ["on"] = new JObject { ["on"] = true },
        ["dimming"] = new JObject { ["brightness"] = 40.0 },
        ["color"] = Color(0.5, 0.4),
    };

    public volatile bool IsAway;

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
        if (IsAway) throw new HttpRequestException("No route to the bridge.");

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

            lock (_state) _state.Merge(JObject.Parse(body));
            Writes.Enqueue(body);
            return Data(new JObject { ["rid"] = _light, ["rtype"] = "light" });
        }

        if (path.EndsWith("/device"))
            return Data(new JObject { ["id"] = _device, ["type"] = "device", ["product_data"] = new JObject { ["model_id"] = "LCA001" } });
        if (path.EndsWith("/zigbee_connectivity"))
            return Data(new JObject { ["id"] = Guid.NewGuid().ToString(), ["type"] = "zigbee_connectivity", ["owner"] = Owner(), ["status"] = IsBulbConnected ? "connected" : "connectivity_issue" });

        JObject light;
        lock (_state) light = (JObject)_state.DeepClone();
        light["id"] = _light;
        light["type"] = "light";
        light["owner"] = Owner();
        light["metadata"] = new JObject { ["name"] = "Hue bulb" };
        return Data(light);
    }

    private static JObject Owner() => new() { ["rid"] = _device, ["rtype"] = "device" };

    private static JObject Color(double x, double y) => new() { ["xy"] = new JObject { ["x"] = x, ["y"] = y } };

    private static HttpResponseMessage Data(JObject item) =>
        Answer(HttpStatusCode.OK, new JObject { ["errors"] = new JArray(), ["data"] = new JArray(item) }.ToString());

    private static HttpResponseMessage Answer(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
}
