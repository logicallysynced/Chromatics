using Chromatics.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using RGB.NET.Core;
using System;

namespace Chromatics.ViewModels.Mapping
{
    public sealed partial class DeviceOptionItem(Guid deviceId, string name, RGBDeviceType deviceType) : ObservableObject
    {
        public Guid DeviceId { get; } = deviceId;
        public string Name { get; } = name;
        public RGBDeviceType DeviceType { get; } = deviceType;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(Label))]
        private bool _isConnected = true;

        public string Label => IsConnected ? Name : string.Format(LocalizationService.Instance["{0} (not connected)"], Name);

        public override string ToString() => Label;
    }
}
