using Avalonia.Controls;
using Avalonia.Interactivity;
using Chromatics.Core;
using Chromatics.Enums;
using System.Threading.Tasks;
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

            Opened += (_, _) => Search(() => _vm.StartDiscoveryAsync(alreadyAdopted, _closed.Token));

            Closed += (_, _) =>
            {
                _closed.Cancel();
                _vm.Dispose();
            };
        }

        // Only the ticked ones, because every device passed in comes back ticked.
        private void OnDiscoverAgain(object sender, RoutedEventArgs e) =>
            Search(() => _vm.StartDiscoveryAsync(_vm.Chosen().ToDictionary(d => d.Id, StringComparer.OrdinalIgnoreCase), _closed.Token));

        private static async void Search(Func<Task> start)
        {
            try { await start(); }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"The search for lights failed: {ex.Message}", forwardToSentry: false); }
        }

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
