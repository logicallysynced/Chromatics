using Chromatics.Helpers.SavedDevices;
using Chromatics.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.ViewModels
{
    /// <summary>One row per set of saved layers that has no device.</summary>
    public partial class MatchDevicesDialogViewModel : ViewModelBase
    {
        private readonly Action<string> _lightUp;

        /// <param name="lightUp">Flashes the connected device with this hardware id.</param>
        public MatchDevicesDialogViewModel(IEnumerable<DeviceQuestion> questions, Action<string> lightUp)
        {
            _lightUp = lightUp;
            Rows = questions.Select(question => new MatchRow(question, Validate)).ToList();
            Validate();
        }

        public IReadOnlyList<MatchRow> Rows { get; }

        [ObservableProperty] private bool _canSave;
        [ObservableProperty] private bool _hasRepeat;

        public void LightUp(MatchRow row)
        {
            if (row.Selected?.HardwareId is { } id) _lightUp(id);
        }

        /// <summary>The form <see cref="DeviceMatcher.Answer"/> takes.</summary>
        public IReadOnlyDictionary<Guid, string> Answers() => Rows
            .Where(row => row.Selected?.HardwareId != null)
            .ToDictionary(row => row.SavedGuid, row => row.Selected.HardwareId);

        private void Validate()
        {
            // The rows call this while the list is still being built.
            if (Rows == null) return;
            var picked = Rows.Select(row => row.Selected?.HardwareId).Where(id => id != null).ToList();
            HasRepeat = picked.Distinct().Count() != picked.Count;
            CanSave = !HasRepeat && Rows.All(row => row.Selected != null);
        }

        // Every name here is a key in the locale files.
        public static string TypeName(string deviceType) => deviceType switch
        {
            "Keyboard" => "Keyboard",
            "Mouse" => "Mouse",
            "Headset" => "Headset",
            "Mousepad" => "Mouse mat",
            "LedStripe" => "LED strip",
            "LedMatrix" or "Art" or "1048576" => "Light panels",
            "Mainboard" => "Motherboard",
            "GraphicsCard" => "Graphics card",
            "DRAM" => "Memory",
            "HeadsetStand" => "Headset stand",
            "Keypad" => "Keypad",
            "Fan" => "Fan",
            "Speaker" => "Speaker",
            "Cooler" => "Cooler",
            "Monitor" => "Monitor",
            "LedController" => "Light controller",
            "GameController" => "Game controller",
            "Chassis" or "131072" => "PC case",
            _ => "Other device"
        };

        /// <param name="HardwareId">Null for "Not connected now".</param>
        public sealed record MatchOption(string HardwareId, string Label);

        public partial class MatchRow : ObservableObject
        {
            private readonly Action _changed;

            public MatchRow(DeviceQuestion question, Action changed)
            {
                _changed = changed;
                var loc = LocalizationService.Instance;
                SavedGuid = question.Saved.Guid;
                Label = question.Saved.Name ?? loc[TypeName(question.Saved.DeviceType)];
                LayerCount = string.Format(loc["{0} layer(s)"], question.Saved.LayerCount);
                Options =
                [
                    .. question.Options.Select(option => new MatchOption(option.Id, option.Name)),
                    new MatchOption(null, loc["Not connected now"])
                ];
                Selected = Options.FirstOrDefault(option => option.HardwareId != null && option.HardwareId == question.Suggested?.Id);
            }

            public Guid SavedGuid { get; }
            public string Label { get; }
            public string LayerCount { get; }
            public IReadOnlyList<MatchOption> Options { get; }

            [ObservableProperty]
            [NotifyPropertyChangedFor(nameof(CanLightUp))]
            private MatchOption _selected;

            public bool CanLightUp => Selected?.HardwareId != null;

            partial void OnSelectedChanged(MatchOption value) => _changed();
        }
    }
}
