using Chromatics.Helpers;
using Chromatics.Models;
using Microsoft.Win32;

namespace Chromatics.Tests.Helpers;

// Runs against a throwaway registry key, never the real Windows startup list.
public sealed class WindowsStartupTests : IDisposable
{
    private const string ExePath = @"C:\Program Files\Chromatics\Chromatics.exe";
    private readonly string _keyPath = $@"Software\ChromaticsTests-{Guid.NewGuid():N}";
    private readonly RegistryKey _runKey;

    public WindowsStartupTests() => _runKey = Registry.CurrentUser.CreateSubKey(_keyPath, writable: true);

    public void Dispose()
    {
        _runKey.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
    }

    [Fact]
    public void Set_QuotesThePathAndRemovesItAgain()
    {
        WindowsStartup.Set(_runKey, true, ExePath);
        Assert.Equal($"\"{ExePath}\"", _runKey.GetValue("Chromatics4"));

        WindowsStartup.Set(_runKey, false, ExePath);
        WindowsStartup.Set(_runKey, false, ExePath);
        Assert.Null(_runKey.GetValue("Chromatics4"));
    }

    // Before the fix, "start minimised" was the switch that wrote the entry.
    [Fact]
    public void Repair_TrayUserWhoStartsWithWindows_KeepsDoingSo()
    {
        _runKey.SetValue("Chromatics4", ExePath);
        var settings = new SettingsModel { trayonstartup = true };

        WindowsStartup.RepairSwitches(settings, _runKey, ExePath);

        Assert.True(settings.winstart);
        Assert.True(settings.trayonstartup);
        Assert.True(settings.startupSwitchesRepaired);
    }

    [Fact]
    public void Repair_UserWhoseSwitchDidNothing_NowStartsWithWindows()
    {
        var settings = new SettingsModel { winstart = true };

        WindowsStartup.RepairSwitches(settings, _runKey, ExePath);

        Assert.NotNull(_runKey.GetValue("Chromatics4"));
    }

    // A portable or debug copy can be the first to run the repair.
    [Fact]
    public void Repair_KeepsPointingAtACopyThatStillExists()
    {
        var installed = Environment.ProcessPath!;
        _runKey.SetValue("Chromatics4", installed);

        WindowsStartup.RepairSwitches(new SettingsModel(), _runKey, ExePath);

        Assert.Equal($"\"{installed}\"", _runKey.GetValue("Chromatics4"));
    }

    [Fact]
    public void Repair_ReplacesAnEntryWhoseFileIsGone()
    {
        _runKey.SetValue("Chromatics4", @"C:\Gone\Chromatics.exe");

        WindowsStartup.RepairSwitches(new SettingsModel(), _runKey, ExePath);

        Assert.Equal($"\"{ExePath}\"", _runKey.GetValue("Chromatics4"));
    }

    [Fact]
    public void Repair_UserWithNeither_IsLeftAlone()
    {
        var settings = new SettingsModel();

        WindowsStartup.RepairSwitches(settings, _runKey, ExePath);

        Assert.False(settings.winstart);
        Assert.Null(_runKey.GetValue("Chromatics4"));
    }
}
