using Chromatics.Helpers;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf;
using Chromatics.Models;
using Newtonsoft.Json;

namespace Chromatics.Tests.Helpers;

public class LogRedactorTests
{
    private const string Home = @"C:\Users\Someone";

    // Serialises the real model, so renaming a secret field fails here.
    private static string Settings() => JsonConvert.SerializeObject(new SettingsModel
    {
        deviceHueBridgeClientKey = "hue-secret",
        deviceHueBridgeIP = "192.168.1.5",
        deviceNanoleafAdoptedDevices = [new NanoleafAdoptedDevice { AuthToken = "leaf-secret" }],
    }, Formatting.Indented);

    [Fact]
    public void Settings_LoseTheirKeysAndStayReadable()
    {
        var result = new LogRedactor([Settings()], Home).Redact(Settings());

        Assert.DoesNotContain("secret", result);
        var model = JsonConvert.DeserializeObject<SettingsModel>(result)!;
        Assert.Equal("[removed]", model.deviceHueBridgeClientKey);
        Assert.Equal("192.168.1.5", model.deviceHueBridgeIP);
    }

    [Fact]
    public void Logs_LoseKeysKnownFromSettings()
    {
        var result = new LogRedactor([Settings()], Home).Redact("GET http://10.0.0.2:16021/api/v1/leaf-secret/state failed");

        Assert.Equal("GET http://10.0.0.2:16021/api/v1/[removed]/state failed", result);
    }

    [Fact]
    public void OldLogs_LoseAHueKeyThatIsNoLongerInSettings()
    {
        var result = new LogRedactor([], Home).Redact("Registered with Hue Bridge: old-secret\r\nnext line");

        Assert.Equal("Registered with Hue Bridge: [removed]\r\nnext line", result);
    }

    [Theory]
    [InlineData(@"Loaded C:\Users\Someone\AppData\x", @"Loaded %USERPROFILE%\AppData\x")]
    [InlineData(@"Loaded c:\users\someone\AppData\x", @"Loaded %USERPROFILE%\AppData\x")]
    [InlineData(@"""C:\\Users\\Someone\\x""", @"""%USERPROFILE%\\x""")]
    public void HomeFolder_IsReplaced(string text, string expected) =>
        Assert.Equal(expected, new LogRedactor([], Home).Redact(text));

    [Fact]
    public void DamagedSettings_StillLoseTheirKeys()
    {
        var damaged = Settings()[..^20];

        Assert.DoesNotContain("secret", new LogRedactor([damaged], Home).Redact(damaged));
    }

    [Theory]
    [InlineData("Corsair:serial:SER12345/ch0/1", "SER12345")]
    [InlineData("LIFX:serial:d073d5001122", "d073d5001122")]
    [InlineData("PhilipsHue:bridge:001788fffe123456:abcd-ef", "001788fffe123456")]
    [InlineData("OpenRGB:server:main/location:10.1.2.3:99/serial:XYZ987/zone:0/segment:1", "XYZ987")]
    [InlineData("OpenRGB:server:main/location:10.1.2.3:99/serial:XYZ987/zone:0", "10.1.2.3")]
    [InlineData("PlayStation:path:\\\\?\\hid#vid_054c", "\\\\?\\hid#vid_054c")]
    public void Logs_LoseHardwareIdsKnownFromTheDevicesFile(string hardwareId, string secret)
    {
        var devices = JsonConvert.SerializeObject(new { devices = new[] { new { hardwareId } } });

        var result = new LogRedactor([devices], Home).Redact($"Lost {secret} again");

        Assert.Equal("Lost [removed] again", result);
    }

    // These are ordinary words. Removing them would make the log useless.
    [Theory]
    [InlineData("Razer:Mouse|Naga", "Razer Mouse Naga")]
    [InlineData("Asus:model:ROG Strix/0", "ROG Strix")]
    [InlineData("Corsair:id:1234", "1234 lights")]
    public void Logs_KeepWordsThatOnlyNameAModelOrSlot(string hardwareId, string line)
    {
        var devices = JsonConvert.SerializeObject(new { hardwareId });

        Assert.Equal(line, new LogRedactor([devices], Home).Redact(line));
    }
}
