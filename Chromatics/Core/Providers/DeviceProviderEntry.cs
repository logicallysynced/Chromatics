using Chromatics.Models;
using System;

namespace Chromatics.Core.Providers
{
    // No field or property here may name an RGB.NET or vendor type. Windows App
    // Control can block those libraries, and Settings and the first-run wizard
    // read these entries outside the guard. That is why providers are objects.
    public sealed class DeviceProviderEntry
    {
        public required string Name { get; init; }

        public required Func<SettingsModel, bool> IsEnabled { get; init; }

        public required Action<SettingsModel, bool> SetEnabled { get; init; }

        /// <summary>
        /// Creates the provider from the settings, or returns null when the user
        /// has not finished setting it up. Runs at launch and on every enable.
        /// </summary>
        public required Func<SettingsModel, object> Prepare { get; init; }

        /// <summary>Tells the user what to check when the provider finds nothing.</summary>
        public string NoDevicesHint { get; init; }
    }

    public enum ProviderLoadState
    {
        Loaded,

        /// <summary>It cannot connect, for example because the vendor app is closed. It keeps trying.</summary>
        Waiting,

        /// <summary>The user has not finished setting it up.</summary>
        NotSetUp,

        /// <summary>Its library could not be loaded, its setup failed, or it was turned off again.</summary>
        Blocked,
    }

    public sealed record ProviderLoad(ProviderLoadState State, int Devices = 0);
}
