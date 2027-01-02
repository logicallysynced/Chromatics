#nullable enable
using Avalonia.Controls;
using Avalonia.Interactivity;
using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Helpers.SavedDevices;
using Chromatics.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Chromatics.Views.Dialogs
{
    public partial class MatchDevicesDialog : Window
    {
        private readonly MatchDevicesDialogViewModel _vm;

        /// <summary>The user's choices, or null if they want to be asked later.</summary>
        public IReadOnlyDictionary<Guid, string>? Answers { get; private set; }

        public MatchDevicesDialog() : this([], _ => { }) { }

        public MatchDevicesDialog(IEnumerable<DeviceQuestion> questions, Action<string> lightUp)
        {
            InitializeComponent();
            _vm = new MatchDevicesDialogViewModel(questions, lightUp);
            DataContext = _vm;
        }

        /// <summary>Asks about saved layers without a device, and moves them to the ones the user picks.</summary>
        /// <returns>False if there is nothing to ask.</returns>
        public static async Task<bool> AskAsync(Window owner)
        {
            var questions = RGBController.GetDeviceQuestions();
            if (questions.Count == 0) return false;

            // Lighting one up needs it connected.
            using var hold = RGBController.Control.Hold();
            var dialog = new MatchDevicesDialog(questions, id => RGBController.FlashAsync(id).OnLateFailure(ex => Logger.WriteVerbose($"Could not light up a device: {ex.Message}")));
            await dialog.ShowDialog(owner);

            // This saves files, and can talk to lights over the network.
            await Task.Run(() =>
            {
                if (dialog.Answers is { } answers) RGBController.MatchDevices(answers);
                else RGBController.MatchDevicesLater();
            });
            return true;
        }

        private void OnLightUp(object? sender, RoutedEventArgs e)
        {
            if (sender is Control { DataContext: MatchDevicesDialogViewModel.MatchRow row }) _vm.LightUp(row);
        }

        private void OnAskLater(object? sender, RoutedEventArgs e) => Close();

        private void OnSave(object? sender, RoutedEventArgs e)
        {
            Answers = _vm.Answers();
            Close();
        }
    }
}
