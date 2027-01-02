using Avalonia.Controls;
using Avalonia.Interactivity;
using Chromatics.Extensions.RGB.NET.Devices.Yeelight;
using Chromatics.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Chromatics.Views
{
    public partial class YeelightAdoptionDialog : Window
    {
        private readonly YeelightAdoptionDialogViewModel _vm;
        private readonly CancellationTokenSource _closed = new();

        public List<YeelightAdoptedDevice> SelectedDevices { get; private set; } = new();
        public bool Saved { get; private set; }

        public YeelightAdoptionDialog() : this(new Dictionary<string, YeelightAdoptedDevice>()) { }

        public YeelightAdoptionDialog(IReadOnlyDictionary<string, YeelightAdoptedDevice> alreadyAdopted)
        {
            InitializeComponent();
            _vm = new YeelightAdoptionDialogViewModel();
            DataContext = _vm;

            Opened += async (_, _) => await _vm.StartDiscoveryAsync(alreadyAdopted, _closed.Token);

            Closed += (_, _) =>
            {
                _closed.Cancel();
                _vm.Dispose();
            };
        }

        // Only the ticked ones, because every device passed in comes back ticked.
        private async void OnDiscoverAgain(object sender, RoutedEventArgs e) =>
            await _vm.StartDiscoveryAsync(_vm.Chosen().ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase), _closed.Token);

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            Saved = false;
            Close();
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            SelectedDevices = _vm.Chosen();
            Saved = true;
            Close();
        }
    }
}
