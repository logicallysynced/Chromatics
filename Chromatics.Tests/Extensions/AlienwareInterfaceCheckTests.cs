using Chromatics.Extensions.RGB.NET.Devices.Alienware.Protocol;

namespace Chromatics.Tests.Extensions;

public class AlienwareInterfaceCheckTests
{
    private const int Alienware = 0x187C;
    private const int Darfon = 0x0D62;
    private const int Chicony = 0x04F2;

    [Theory]
    [InlineData(Alienware, 0x01, 34, true)]
    [InlineData(Alienware, 0x01, 12, true)]   // older, and named in the log
    [InlineData(Alienware, 0x01, 65, false)]  // monitor
    [InlineData(Alienware, 0x01, 0, false)]
    [InlineData(Darfon, 0xCC, 0, true)]
    [InlineData(Darfon, 0x06, 2, false)]   // ordinary keyboard
    [InlineData(Darfon, 0xCC, 65, false)]
    [InlineData(Chicony, 0x01, 65, true)]
    [InlineData(Chicony, 0x06, 2, false)]  // ordinary keyboard
    [InlineData(Chicony, 0x02, 0, false)]  // ordinary mouse
    [InlineData(0x046D, 0xCC, 65, false)]
    public void OnlyLightingInterfacesAreAccepted(int vendorId, int usage, int outputLength, bool expected) =>
        Assert.Equal(expected, AlienwareInterfaceCheck.IsLighting(vendorId, (ushort)usage, (ushort)outputLength));
}
