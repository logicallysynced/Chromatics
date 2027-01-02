#nullable enable
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Layers;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>
    /// Moves a user's saved layers to RGB.NET 4.0 as their devices are found.
    /// This owns the order of every step, so callers only report devices.
    /// </summary>
    public sealed class DeviceUpgrade
    {
        private readonly Lock _lock = new();
        private readonly DeviceMatcher _matcher;
        private readonly Dictionary<string, (FoundDevice Device, IReadOnlyList<LedId> Lights)> _found = [];
        private bool? _backedUp;

        /// <summary>Create this after <see cref="MappingLayers.LoadMappings"/> and before any device is added.</summary>
        /// <param name="logs">Oldest first. Only read when some saved layers have no known device.</param>
        public DeviceUpgrade(IEnumerable<string> logs)
        {
            var records = FileOperationsHelper.LoadDeviceRecords();
            var unknown = MappingLayers.GetSavedDevices().Except(records.devices.Select(record => record.guid)).ToHashSet();
            var names = unknown.Count > 0 ? DeviceLog.Read(logs, unknown) : new Dictionary<Guid, LoggedDevice>();
            _matcher = new DeviceMatcher(records, DeviceMatcher.SavedIn(MappingLayers.GetLayers().Values, MappingLayers.GetSavedDevices(), names));
        }

        /// <summary>Call this before the device gets any default layers.</summary>
        /// <param name="lights">The device's light ids, in the order the device lists them.</param>
        /// <returns>The id to use for the device's layers.</returns>
        public Guid Add(FoundDevice device, IReadOnlyList<LedId> lights)
        {
            lock (_lock)
            {
                var seen = OldNames.Describe(device);
                var firstTime = !_found.ContainsKey(seen.Id);
                _found[seen.Id] = (device, lights);
                var guid = _matcher.Find(seen);
                if (Convert(guid, device, lights)) MappingLayers.SaveMappings();
                if (firstTime) SaveRecords();
                if (firstTime && _matcher.WasAsked && !HasLayers(guid) && Questions().Any(question => question.Options.Any(option => option.Id == seen.Id)))
                    Logger.WriteConsole(LoggerTypes.Devices, $"{device.Name} has no saved layers of its own, but there are saved layers without a device. To use them, choose Match devices in Settings.");
                return guid;
            }
        }

        private static bool HasLayers(Guid guid) => MappingLayers.GetLayers().Values.Any(layer => layer.deviceGuid == guid);

        /// <summary>The layer id of a device that was added, by its hardware id.</summary>
        public Guid? IdOf(string hardwareId)
        {
            lock (_lock) return _found.ContainsKey(hardwareId) ? _matcher.IdOf(hardwareId) : null;
        }

        public bool ShouldAsk => _matcher.ShouldAsk && Questions().Count > 0;

        public IReadOnlyList<DeviceQuestion> Questions()
        {
            // Importing a file removes the layers of devices that are not connected.
            var left = MappingLayers.GetLayers().Values.Select(layer => layer.deviceGuid).ToHashSet();
            return [.. _matcher.Questions().Where(question => left.Contains(question.Saved.Guid))];
        }

        /// <summary>Gives saved layers to the devices the user chose. Those devices lose the layers they had.</summary>
        /// <param name="answers">Saved id to hardware id, as the window returns them.</param>
        /// <returns>The devices whose id changed.</returns>
        public IReadOnlyList<DeviceMove> Answer(IReadOnlyDictionary<Guid, string> answers)
        {
            lock (_lock)
            {
                if (answers.Count > 0 && !BackUp()) return [];

                var moves = _matcher.Answer(answers);
                foreach (var move in moves)
                {
                    MappingLayers.RemoveDevice(move.From);
                    var (device, lights) = _found[move.Device.Id];
                    Convert(move.To, device, lights);
                }
                if (moves.Count > 0) MappingLayers.SaveMappings();
                SaveRecords();
                return moves;
            }
        }

        public void AskLater()
        {
            lock (_lock)
            {
                _matcher.AskLater();
                SaveRecords();
            }
        }

        // Layers are always saved before this. If the app closes in between,
        // the next start finds the same devices by name again.
        private void SaveRecords() => FileOperationsHelper.SaveDeviceRecords(_matcher.Snapshot());

        /// <returns>Whether there is something to save.</returns>
        private bool Convert(Guid guid, FoundDevice device, IReadOnlyList<LedId> lights)
        {
            if (device.EarlierLights.Count > 0)
            {
                MappingLayers.RegisterNewLights(guid, device.EarlierLights, lights);
                if (!MappingLayers.LacksNewLights(guid) || !BackUp()) return false;
                return MappingLayers.AddNewLights(guid);
            }

            // Not marked as converted either, so RGB.NET's own provider can still
            // take the device over and convert it then. A Dynamic Lighting keyboard
            // is marked even if no key moved, because that changes when the user
            // picks another keyboard layout in Windows.
            if (device.IsOurs && !device.IsDynamicLightingKeyboard) return false;

            if (OldLights.Describe(device, lights) is not { } change)
            {
                Logger.WriteConsole(LoggerTypes.Error,
                    $"{device.Name} reported {device.Panels.Count} panels but {lights.Count} lights. Its layers were left as they are.");
                return false;
            }
            MappingLayers.RegisterChange(guid, change);

            if (MappingLayers.IsConverted(guid))
            {
                if (change.PanelOrder == null) return false;
                // Panels can be added or taken off the wall at any time. An
                // older build drops the order, and then today's order is it.
                var known = device with { SavedPanels = MappingLayers.GetPanelOrder(guid) ?? device.Panels };
                return MappingLayers.MoveLights(guid, OldLights.Describe(known, lights)!);
            }

            // A device without saved layers only gets new ids from here on.
            var hasLights = MappingLayers.HasLights(guid);
            if (hasLights && !BackUp()) return false;
            MappingLayers.ConvertDevice(guid, change);
            return hasLights;
        }

        private bool BackUp() => _backedUp ??= FileOperationsHelper.BackUpUserFiles() != null;
    }
}
