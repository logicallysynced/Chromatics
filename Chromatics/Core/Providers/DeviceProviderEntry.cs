using Chromatics.Models;
using System;
using System.Threading;
using System.Threading.Tasks;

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
        /// Fills the provider from the settings and returns it, or returns null
        /// when the user has not finished setting it up. Runs at launch and on
        /// every enable, so it must be safe to repeat.
        /// </summary>
        public required Func<SettingsModel, object> Prepare { get; init; }

        /// <summary>Finds a failure the provider keeps to itself after loading.</summary>
        public Func<Exception> FindProblem { get; init; }

        public Action AfterLoad { get; init; }

        /// <summary>
        /// The provider puts lights back when it is disposed. That can take
        /// seconds, so these close side by side on exit.
        /// </summary>
        public bool RestoresLights { get; init; }

        internal object Current { get; set; }

        internal ProviderLoad LastLoad { get; set; }

        internal Lock Gate { get; } = new();

        internal Task LastChange { get; set; } = Task.CompletedTask;
    }

    public enum ProviderLoadState
    {
        Loaded,

        /// <summary>The provider reported an error. It may still work for some devices.</summary>
        Failed,

        /// <summary>The user has not finished setting it up.</summary>
        NotSetUp,

        /// <summary>Its library could not be loaded, or its setup failed.</summary>
        Blocked,
    }

    public sealed record ProviderLoad(ProviderLoadState State, int Devices = 0, Exception Error = null);
}
