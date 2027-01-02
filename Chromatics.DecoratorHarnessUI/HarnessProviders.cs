using System.IO;
using Avalonia.Controls;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Helpers;
using Chromatics.Models;
using Chromatics.Views;

namespace Chromatics.DecoratorHarnessUI;

public sealed record ProviderItem(string Name, Func<SettingsModel, object?> Create);

/// <summary>The app's device providers, set up from a copy of the user's settings.</summary>
public static class HarnessProviders
{
    private const string LifxName = "LIFX";

    public static ProviderItem[] All { get; } =
    [
        new("Razer", ProviderSetup.Razer),
        new("Logitech", _ => ProviderSetup.Logitech()),
        new("Corsair", _ => ProviderSetup.Corsair()),
        new("CoolerMaster", _ => ProviderSetup.CoolerMaster()),
        new("Asus", _ => ProviderSetup.Asus()),
        new("MSI", _ => ProviderSetup.Msi()),
        new("SteelSeries", _ => ProviderSetup.SteelSeries()),
        new("Wooting", _ => ProviderSetup.Wooting()),
        new("Novation", _ => ProviderSetup.Novation()),
        new("OpenRGB", ProviderSetup.OpenRgb),
        new("PlayStation", _ => ProviderSetup.PlayStation()),
        new("Dynamic Lighting", _ => ProviderSetup.DynamicLighting()),
        new("Hue", ProviderSetup.Hue),
        new(LifxName, ProviderSetup.Lifx),
        new("Nanoleaf", ProviderSetup.Nanoleaf),
        new("Yeelight", ProviderSetup.Yeelight),
        new("QMK", ProviderSetup.Qmk),
        new("Alienware", ProviderSetup.Alienware),
        new("Redragon", _ => ProviderSetup.Redragon()),
        new("EVision", _ => ProviderSetup.EVision()),
    ];

    /// <summary>
    /// Points the app's code at a temporary folder with a copy of the user's
    /// settings. Smart lights need the pairing in there, and some providers save
    /// what they find, which must not reach the real file.
    /// </summary>
    public static void UseCopyOfSettings() => UseCopyOfSettings(FileOperationsHelper.UserConfigDirectory);

    /// <param name="real">The folder to copy from. It is only read, and it does not have to exist.</param>
    public static void UseCopyOfSettings(string real)
    {
        var copy = Directory.CreateTempSubdirectory("chromatics-harness-").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(copy, true); }
            catch (IOException) { }
        };

        FileOperationsHelper.SetConfigDirectoryOverride(copy);

        const string name = "settings.chromatics4";
        var (source, target) = (Path.Combine(real, name), Path.Combine(copy, name));
        if (!File.Exists(source)) return;
        try
        {
            File.Copy(source, target);
            AppSettings.LoadSettings();
        }
        finally
        {
            // It holds the keys of smart lights.
            File.Delete(target);
        }
    }

    /// <summary>Lets the user pick lights if the provider cannot start without. False if they cancel.</summary>
    public static async Task<bool> PrepareAsync(ProviderItem provider, Window? owner)
    {
        var settings = AppSettings.GetSettings();
        if (provider.Name != LifxName || settings.deviceLifxAdoptedDevices is { Count: > 0 } || owner is null) return true;

        var dialog = new LifxAdoptionDialog();
        await dialog.ShowDialog(owner);
        if (dialog.Saved) settings.deviceLifxAdoptedDevices = [.. dialog.SelectedDevices];
        return dialog.Saved;
    }
}
