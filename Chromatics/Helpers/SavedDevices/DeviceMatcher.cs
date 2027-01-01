#nullable enable
using Chromatics.Layers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>A device that has saved layers. The name is unknown if it is not in the log.</summary>
    public sealed record SavedDevice(Guid Guid, string DeviceType, int LayerCount, string? Name = null, string? Manufacturer = null);

    /// <summary>Saved layers without a device, and the connected devices they could belong to.</summary>
    public sealed record DeviceQuestion(SavedDevice Saved, IReadOnlyList<SeenDevice> Options, SeenDevice? Suggested);

    /// <summary>A connected device whose temporary id was replaced by a saved one.</summary>
    public sealed record DeviceMove(SeenDevice Device, Guid From, Guid To);

    /// <summary>
    /// Ties each physical device to the id its layers are saved under. Only an
    /// exact name match is automatic. Anything less is a question for the user.
    /// </summary>
    public sealed class DeviceMatcher
    {
        internal const int MaxSameName = 32;

        private readonly DeviceRecords _records;
        private readonly IReadOnlyList<SavedDevice> _saved;
        private readonly HashSet<Guid> _savedGuids;
        private readonly Dictionary<string, (SeenDevice Device, Guid Guid)> _waiting = [];

        public DeviceMatcher(DeviceRecords records, IEnumerable<SavedDevice> saved)
        {
            _records = records;
            _saved = [.. saved];
            _savedGuids = [.. _saved.Select(device => device.Guid)];
        }

        public static IReadOnlyList<SavedDevice> SavedIn(IEnumerable<Layer> layers, IReadOnlyDictionary<Guid, LoggedDevice> names) =>
        [
            .. layers.Where(layer => layer.deviceGuid != Guid.Empty)
                .GroupBy(layer => layer.deviceGuid)
                .Select(group => new SavedDevice(group.Key, group.First().deviceType.ToString(), group.Count(),
                    names.GetValueOrDefault(group.Key)?.Name, names.GetValueOrDefault(group.Key)?.Manufacturer))
        ];

        /// <summary>The id 4.4 gave the device with this name, or the nth extra one sharing it.</summary>
        public static Guid NameGuid(string name, int extra = 0) =>
            DeviceHelper.GenerateDeviceGuid(extra == 0 ? name : name + extra);

        /// <summary>Gets a device's layer id. Call again after <see cref="Answer"/>, which can change it.</summary>
        public Guid Find(SeenDevice device)
        {
            if (_records.devices.FirstOrDefault(record => record.hardwareId == device.Id) is { } known)
                return known.guid;
            if (_waiting.TryGetValue(device.Id, out var waiting))
                return waiting.Guid;

            if (FindByName(device) is { } saved)
            {
                Remember(device, saved);
                return saved;
            }

            var fresh = FreshGuid(device);
            _waiting[device.Id] = (device, fresh);
            return fresh;
        }

        /// <summary>Whether a device still has a temporary id. Its layers must not be saved yet.</summary>
        public bool IsTemporary(Guid guid) => _waiting.Values.Any(waiting => waiting.Guid == guid);

        /// <summary>
        /// Accepts new devices that no saved layers could belong to. Call this
        /// once every provider has loaded, or a slow device looks like a missing one.
        /// </summary>
        public void Settle()
        {
            var undecided = Questions().SelectMany(question => question.Options).Select(option => option.Id).ToHashSet();
            Accept(_waiting.Keys.Where(id => !undecided.Contains(id)));
        }

        public bool ShouldAsk => !_records.asked && Questions().Count > 0;

        public IReadOnlyList<DeviceQuestion> Questions()
        {
            var claimed = Claimed();
            var orphans = _saved.Where(saved => !claimed.Contains(saved.Guid)).ToList();
            List<DeviceQuestion> questions = [];
            foreach (var orphan in orphans)
            {
                SeenDevice[] options = [.. _waiting.Values.Select(waiting => waiting.Device).Where(device => device.DeviceType == orphan.DeviceType)];
                if (options.Length == 0) continue;
                var onlyPair = options.Length == 1 && orphans.Count(other => other.DeviceType == orphan.DeviceType) == 1;
                var sameMaker = orphan.Manufacturer == null || orphan.Manufacturer == options[0].Manufacturer;
                questions.Add(new DeviceQuestion(orphan, options, onlyPair && sameMaker ? options[0] : null));
            }
            return questions;
        }

        /// <param name="answers">Saved id to hardware id. Leave out saved layers whose device is not connected.</param>
        public IReadOnlyList<DeviceMove> Answer(IReadOnlyDictionary<Guid, string> answers)
        {
            var claimed = Claimed();
            if (answers.Values.Distinct().Count() != answers.Count
                || answers.Any(answer => claimed.Contains(answer.Key) || !_savedGuids.Contains(answer.Key) || !_waiting.ContainsKey(answer.Value)))
                throw new ArgumentException("Each saved device needs its own connected device.", nameof(answers));

            var asked = Questions().SelectMany(question => question.Options).Select(option => option.Id).ToHashSet();
            List<DeviceMove> moves = [];
            foreach (var (guid, id) in answers)
            {
                _waiting.Remove(id, out var waiting);
                Remember(waiting.Device, guid);
                moves.Add(new DeviceMove(waiting.Device, waiting.Guid, guid));
            }
            Accept(asked);
            _records.asked = true;
            return moves;
        }

        public void AskLater() => _records.asked = true;

        private void Accept(IEnumerable<string> ids)
        {
            foreach (var id in ids.ToList())
                if (_waiting.Remove(id, out var waiting))
                    Remember(waiting.Device, waiting.Guid);
        }

        private void Remember(SeenDevice device, Guid guid) => _records.devices.Add(new DeviceRecord
        {
            hardwareId = device.Id,
            guid = guid,
            name = device.Name,
            manufacturer = device.Manufacturer,
            deviceType = device.DeviceType
        });

        private HashSet<Guid> Claimed() => [.. _records.devices.Select(record => record.guid)];

        private Guid? FindByName(SeenDevice device)
        {
            var claimed = Claimed();
            foreach (var name in device.OldNames)
            {
                // 4.4 numbered the second device with a name, so only look for
                // a number once another device has the plain name.
                for (var i = 0; i <= MaxSameName; i++)
                {
                    var guid = NameGuid(name, i);
                    if (claimed.Contains(guid)) continue;
                    if (_savedGuids.Contains(guid)) return guid;
                    if (i == 0) break;
                }
            }
            return null;
        }

        private Guid FreshGuid(SeenDevice device)
        {
            var taken = Claimed();
            taken.UnionWith(_savedGuids);
            taken.UnionWith(_waiting.Values.Select(waiting => waiting.Guid));
            var extra = 0;
            while (taken.Contains(NameGuid(device.OldNames[0], extra))) extra++;
            return NameGuid(device.OldNames[0], extra);
        }
    }
}
