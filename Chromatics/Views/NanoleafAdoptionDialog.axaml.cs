using Avalonia.Controls;
using Avalonia.Interactivity;
using Chromatics.Extensions.RGB.NET.Devices.Nanoleaf;
using Chromatics.ViewModels;
using System.Collections.Generic;

namespace Chromatics.Views
{
    public partial class NanoleafAdoptionDialog : Window
    {
        private readonly NanoleafAdoptionDialogViewModel _vm;

        public List<NanoleafAdoptedDevice> SelectedDevices { get; private set; } = new();
        public bool Saved { get; private set; }

        public NanoleafAdoptionDialog() : this(new List<NanoleafAdoptedDevice>()) { }

        public NanoleafAdoptionDialog(IEnumerable<NanoleafAdoptedDevice> alreadyPaired)
        {
            InitializeComponent();
            _vm = new NanoleafAdoptionDialogViewModel();
            DataContext = _vm;

            Opened += async (_, _) => await _vm.StartDiscoveryAsync(alreadyPaired);

            Closed += (_, _) => _vm.Dispose();
        }

        private async void OnDiscoverAgain(object sender, RoutedEventArgs e) => await _vm.StartDiscoveryAsync(_vm.GetAdopted());

        private void OnCancel(object sender, RoutedEventArgs e)
        {
            Saved = false;
            Close();
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            SelectedDevices = _vm.GetAdopted();
            Saved = true;
            Close();
        }
    }
}
