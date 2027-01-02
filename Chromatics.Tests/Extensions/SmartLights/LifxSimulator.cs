using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Chromatics.Tests.Extensions.SmartLights;

/// <summary>A LIFX light on a local port. Written from the LIFX protocol pages, without our own packet code.</summary>
internal sealed class LifxSimulator : IDisposable
{
    public const string Mac = "d0:73:d5:01:02:03";

    public static readonly Hsbk WarmWhite = new(0, 0, 32768, 2700);
    public static readonly Hsbk Red = new(0, 65535, 65535, 3500);

    private readonly UdpClient _udp = new(new IPEndPoint(IPAddress.Loopback, 0));
    private readonly Hsbk[] _zones;

    public LifxSimulator(int zones = 1)
    {
        _zones = [.. Enumerable.Repeat(WarmWhite, zones)];
        Endpoint = (IPEndPoint)_udp.Client.LocalEndPoint!;
        _ = ListenAsync();
    }

    public IPEndPoint Endpoint { get; }

    public volatile bool IsOn = true;

    /// <summary>Cut from the mains.</summary>
    public volatile bool IsUnplugged;

    /// <summary>Old strips do not know the message that asks for every zone.</summary>
    public bool TellsZones { get; init; } = true;

    /// <summary>A grid of lights. Its zones are the cells, row by row.</summary>
    public bool IsMatrix { get; init; }

    /// <summary>Message types of which the next packet gets lost.</summary>
    public ConcurrentQueue<int> ToLose { get; init; } = [];

    public ConcurrentQueue<int> Received { get; } = new();

    public Hsbk[] Zones
    {
        get { lock (_zones) return [.. _zones]; }
        set { lock (_zones) value.CopyTo(_zones, 0); }
    }

    public void Dispose() => _udp.Dispose();

    private async Task ListenAsync()
    {
        while (true)
        {
            UdpReceiveResult packet;
            try { packet = await _udp.ReceiveAsync(); }
            catch (ObjectDisposedException) { return; }
            catch (SocketException) { continue; }

            if (IsUnplugged) continue;
            if (ToLose.TryPeek(out var type) && type == BinaryPrimitives.ReadUInt16LittleEndian(packet.Buffer.AsSpan(32)) && ToLose.TryDequeue(out _)) continue;
            Handle(packet.Buffer, packet.RemoteEndPoint);
        }
    }

    private void Handle(byte[] packet, IPEndPoint sender)
    {
        int type = BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(32));
        var payload = packet.AsSpan(36);
        lock (_zones)
        {
            switch (type)
            {
                case 101: // Get
                    var light = new byte[52];
                    _zones[0].Write(light);
                    BinaryPrimitives.WriteUInt16LittleEndian(light.AsSpan(10), IsOn ? ushort.MaxValue : (ushort)0);
                    Reply(packet, 107, light, sender);
                    break;
                case 102: // SetColor
                    Array.Fill(_zones, Hsbk.Read(payload[1..]));
                    break;
                case 117: // SetLightPower
                    IsOn = BinaryPrimitives.ReadUInt16LittleEndian(payload) > 0;
                    break;
                case 510: // SetExtendedColorZones
                    int first = BinaryPrimitives.ReadUInt16LittleEndian(payload[5..]);
                    for (var i = 0; i < payload[7]; i++) _zones[first + i] = Hsbk.Read(payload[(8 + i * 8)..]);
                    break;
                case 715 when IsMatrix: // Set64
                    for (var i = 0; i < _zones.Length; i++) _zones[i] = Hsbk.Read(payload[(10 + i * 8)..]);
                    break;
                case 511 when TellsZones && !IsMatrix && _zones.Length > 1: // GetExtendedColorZones
                    var zones = new byte[5 + 82 * 8];
                    BinaryPrimitives.WriteUInt16LittleEndian(zones, (ushort)_zones.Length);
                    zones[4] = (byte)_zones.Length;
                    for (var i = 0; i < _zones.Length; i++) _zones[i].Write(zones.AsSpan(5 + i * 8));
                    Reply(packet, 512, zones, sender);
                    break;
            }
        }
        Received.Enqueue(type);
    }

    private void Reply(byte[] request, ushort type, byte[] payload, IPEndPoint to)
    {
        byte[] reply = [.. request.AsSpan(0, 36), .. payload];
        BinaryPrimitives.WriteUInt16LittleEndian(reply, (ushort)reply.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(reply.AsSpan(32), type);
        _udp.Send(reply, to);
    }

    public readonly record struct Hsbk(ushort Hue, ushort Saturation, ushort Brightness, ushort Kelvin)
    {
        public static Hsbk Read(ReadOnlySpan<byte> from) => new(
            BinaryPrimitives.ReadUInt16LittleEndian(from), BinaryPrimitives.ReadUInt16LittleEndian(from[2..]),
            BinaryPrimitives.ReadUInt16LittleEndian(from[4..]), BinaryPrimitives.ReadUInt16LittleEndian(from[6..]));

        public void Write(Span<byte> to)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(to, Hue);
            BinaryPrimitives.WriteUInt16LittleEndian(to[2..], Saturation);
            BinaryPrimitives.WriteUInt16LittleEndian(to[4..], Brightness);
            BinaryPrimitives.WriteUInt16LittleEndian(to[6..], Kelvin);
        }
    }
}
