#nullable enable
using Chromatics.Layers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Chromatics.Helpers.SavedDevices
{
    /// <summary>A device with saved data. The name is unknown if it is not in the log.</summary>
    public sealed record SavedDevice(Guid Guid, string DeviceType, int LayerCount, string? Name = null, string? Manufacturer = null);

    /// <summary>Saved layers without a device, and the connected devices they could belong to.</summary>
    public sealed record DeviceQuestion(SavedDevice Saved, IReadOnlyList<SeenDevice> Options, SeenDevice? Suggested);

    /// <summary>A connected device that took over saved layers.</summary>
    public sealed record DeviceMove(SeenDevice Device, Guid From, Guid To);

    /// <summary>
    /// Ties each physical device to the id its layers are saved under. Only an
    /// exact name match is automatic. Anything less is a question for the user.
    /// Safe to call from several threads, because providers load at the same time.
    /// </summary>
    public sealed partial class DeviceMatcher
    {
        internal const int MaxSameName = 32;

        private readonly Lock _lock = new();
        private readonly DeviceRecords _records;
        private readonly Dictionary<Guid, SavedDevice> _saved;
        private readonly Dictionary<string, SeenDevice> _seen = [];

        public DeviceMatcher(DeviceRecords records, IEnumerable<SavedDevice> saved)
        {
            _records = records;
            // A damaged file can list one device twice.
            _records.devices = [.. records.devices.Where(record => record != null).DistinctBy(record => record.hardwareId).DistinctBy(record => record.guid)];
            _saved = saved.ToDictionary(device => device.Guid);
        }

        [GeneratedRegex(@"\s+")]
        private static partial Regex Spaces();

        [GeneratedRegex(@" \(\d+\)$")]
        private static partial Regex Number();

        /// <param name="others">Devices with settings but perhaps no layers.</param>
        public static IReadOnlyList<SavedDevice> SavedIn(IEnumerable<Layer> layers, IEnumerable<Guid> others, IReadOnlyDictionary<Guid, LoggedDevice> names)
        {
            var groups = layers.Where(layer => layer.deviceGuid != Guid.Empty).GroupBy(layer => layer.deviceGuid).ToList();
            return
            [
                .. groups.Select(group => new SavedDevice(group.Key, group.First().deviceType.ToString(), group.Count(),
                    names.GetValueOrDefault(group.Key)?.Name, names.GetValueOrDefault(group.Key)?.Manufacturer)),
                .. others.Distinct().Except(groups.Select(group => group.Key)).Select(guid => new SavedDevice(guid, "", 0,
                    names.GetValueOrDefault(guid)?.Name, names.GetValueOrDefault(guid)?.Manufacturer))
            ];
        }

        /// <summary>The id 4.4 gave the device with this name, or the nth extra one sharing it.</summary>
        public static Guid NameGuid(string name, int extra = 0) =>
            DeviceHelper.GenerateDeviceGuid(extra == 0 ? name : name + extra);

        /// <summary>A copy that is safe to save while devices are still arriving.</summary>
        public DeviceRecords Snapshot()
        {
            lock (_lock)
                return new DeviceRecords { asked = _records.asked, devices = [.. _records.devices.Select(record => record with { })] };
        }

        /// <summary>Gets a device's layer id. Only <see cref="Answer"/> changes it later.</summary>
        public Guid Find(SeenDevice device)
        {
            lock (_lock)
            {
                _seen[device.Id] = device;
                if (Record(device.Id) is { } known) return known.guid;

                var saved = FindByName(device);
                var guid = saved ?? FreshGuid(device);
                _records.devices.Add(new DeviceRecord
                {
                    hardwareId = device.Id,
                    guid = guid,
                    name = device.Name,
                    manufacturer = device.Manufacturer,
                    deviceType = device.DeviceType,
                    isNew = saved == null
                });
                return guid;
            }
        }

        public Guid? IdOf(string hardwareId)
        {
            lock (_lock) return Record(hardwareId)?.guid;
        }

        /// <summary>Whether the window should open by itself. Ask once every provider has loaded, or a slow device looks like a missing one.</summary>
        public bool ShouldAsk
        {
            get
            {
                lock (_lock) return !_records.asked && Questions().Count > 0;
            }
        }

        public bool WasAsked
        {
            get
            {
                lock (_lock) return _records.asked;
            }
        }

        public IReadOnlyList<DeviceQuestion> Questions()
        {
            lock (_lock)
            {
                var owners = _records.devices.ToDictionary(record => record.guid);
                var free = _records.devices.Where(record => record.isNew && _seen.ContainsKey(record.hardwareId)).Select(record => _seen[record.hardwareId]).ToList();
                var saved = _saved.Values.Where(device => device.LayerCount > 0).ToList();
                List<DeviceQuestion> questions = [];

                // The name matches exactly, but the layers went to a hardware id
                // that is not here. The id may have changed, for example with the
                // USB port, or this may be a second device of the same model.
                foreach (var device in saved.Where(device => owners.TryGetValue(device.Guid, out var owner) && !_seen.ContainsKey(owner.hardwareId)))
                {
                    SeenDevice[] options = [.. free.Where(option => option.OldNames.Any(name => NameGuid(name) == device.Guid))];
                    if (options.Length > 0) questions.Add(new DeviceQuestion(device, options, options.Length == 1 ? options[0] : null));
                }

                var orphans = saved.Where(device => !owners.ContainsKey(device.Guid)).ToList();
                foreach (var orphan in orphans)
                {
                    SeenDevice[] options = [.. free.Where(option => orphan.DeviceType == option.DeviceType || orphan.DeviceType == option.NewType)];
                    if (options.Length == 0) continue;
                    var onlyPair = options.Length == 1 && orphans.Count(other => other.DeviceType == orphan.DeviceType) == 1;
                    var sameMaker = orphan.Manufacturer == null || Tidy(orphan.Manufacturer) == Tidy(options[0].Manufacturer);
                    var taken = questions.Any(question => question.Suggested == options[0]);
                    questions.Add(new DeviceQuestion(orphan, options, onlyPair && sameMaker && !taken ? options[0] : null));
                }
                return questions;
            }
        }

        /// <summary>
        /// Gives saved layers to the chosen devices. An answer that no longer fits,
        /// because a device arrived while the window was open, is left out.
        /// </summary>
        /// <param name="answers">Saved id to hardware id. Leave out saved layers whose device is not connected.</param>
        public IReadOnlyList<DeviceMove> Answer(IReadOnlyDictionary<Guid, string> answers)
        {
            if (answers.Values.Distinct().Count() != answers.Count)
                throw new ArgumentException("Each saved device needs its own connected device.", nameof(answers));

            lock (_lock)
            {
                var questions = Questions();
                List<DeviceMove> moves = [];
                foreach (var (guid, id) in answers)
                {
                    if (!questions.Any(question => question.Saved.Guid == guid && question.Options.Any(option => option.Id == id))) continue;
                    _records.devices.RemoveAll(record => record.guid == guid);
                    var record = Record(id)!;
                    moves.Add(new DeviceMove(_seen[id], record.guid, guid));
                    _saved.Remove(record.guid);
                    record.guid = guid;
                    record.isNew = false;
                }
                _records.asked = true;
                return moves;
            }
        }

        public void AskLater()
        {
            lock (_lock) _records.asked = true;
        }

        private DeviceRecord? Record(string id) => _records.devices.Find(record => record.hardwareId == id);

        private Guid? FindByName(SeenDevice device)
        {
            HashSet<Guid> claimed = [.. _records.devices.Select(record => record.guid)];

            // 4.0 trims names that 3.2 left as they were. The log has the original.
            var logged = device.OldNames.SelectMany(name => _saved.Values.Where(saved => saved.Name != null && Tidy(saved.Name) == Tidy(name)).Select(saved => saved.Name!));
            foreach (var name in device.OldNames.Concat(logged))
            {
                if (IsFree(NameGuid(name))) return NameGuid(name);
                // Identical devices got a number, so only look for one once
                // another device has the plain name.
                foreach (var plain in new[] { name, Number().Replace(name, "") }.Distinct())
                    if (claimed.Contains(NameGuid(plain)) && Numbered(plain).Where(IsFree).Cast<Guid?>().FirstOrDefault() is { } guid)
                        return guid;
            }
            return null;

            bool IsFree(Guid guid) => _saved.ContainsKey(guid) && !claimed.Contains(guid);
        }

        // RGB.NET 3.2 numbered some names itself. 4.4 added a number of its
        // own to any that were still the same.
        private static IEnumerable<Guid> Numbered(string name) =>
            Enumerable.Range(2, MaxSameName).Select(i => NameGuid($"{name} ({i})"))
                .Concat(Enumerable.Range(1, MaxSameName).Select(i => NameGuid(name, i)));

        private Guid FreshGuid(SeenDevice device)
        {
            var taken = _records.devices.Select(record => record.guid).Concat(_saved.Keys).ToHashSet();
            var extra = 0;
            while (taken.Contains(NameGuid(device.OldNames[0], extra))) extra++;
            return NameGuid(device.OldNames[0], extra);
        }

        private static string Tidy(string name) => Spaces().Replace(name, " ").Trim();
    }
}
