#nullable enable
using Avalonia.Controls;
using Avalonia.Interactivity;
using Chromatics.Helpers.SavedDevices;
using Chromatics.ViewModels;
using System;
using System.Collections.Generic;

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
