using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using Chromatics.Extensions.RGB.NET.Devices.LIFX.Protocol;

namespace Chromatics.Tests.Extensions.SmartLights;

// Runs alone, because it listens for failed tasks in the whole process.
[CollectionDefinition("Failed tasks", DisableParallelization = true)]
public sealed class FailedTasks;

[Collection("Failed tasks")]
public sealed class LifxDiscoveryTests
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ASearchThatEndsWhileListening_LeavesNoFailedTask()
    {
        var unobserved = new List<string>();
        void Listen(object? _, UnobservedTaskExceptionEventArgs e)
        {
            lock (unobserved) unobserved.Add(e.Exception.GetBaseException().ToString());
        }

        TaskScheduler.UnobservedTaskException += Listen;
        try
        {
            await ListenAndCloseAsync();
            for (var i = 0; i < 5; i++)
            {
                await Task.Delay(50, Cancel);
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
        finally { TaskScheduler.UnobservedTaskException -= Listen; }

        lock (unobserved) Assert.Empty(unobserved);
    }

    [Fact]
    public async Task AReplyBeforeTheEnd_IsReturned()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var light = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var receive = LifxDiscovery.ReceiveUntilAsync(udp, new TaskCompletionSource().Task);

        await light.SendAsync(new byte[] { 1, 2, 3 }, (IPEndPoint)udp.Client.LocalEndPoint!, Cancel);

        var reply = await receive.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.Equal(new byte[] { 1, 2, 3 }, reply!.Value.Buffer);
    }

    // A method of its own, so nothing keeps the abandoned task alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task ListenAndCloseAsync()
    {
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var end = new TaskCompletionSource();
        var receive = LifxDiscovery.ReceiveUntilAsync(udp, end.Task);
        end.SetResult();
        Assert.Null(await receive);
    }
}
