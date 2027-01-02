using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Localization;
using Chromatics.Layers;
using Chromatics.ViewModels.Mapping;
using Chromatics.Views.Dialogs;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Chromatics.Views.Mapping
{
    public partial class MappingView : UserControl
    {
        private TabControl _hostTab;
        private Window _hostWindow;
        private IDisposable _deviceHold;
        private MappingViewModel _vm;

        public MappingView()
        {
            InitializeComponent();
            AttachedToVisualTree += OnAttached;
            DetachedFromVisualTree += OnDetached;
            // Another tab being selected takes the DataContext away.
            DataContextChanged += (_, _) => _vm = DataContext as MappingViewModel ?? _vm;
        }

        private void OnAttached(object sender, VisualTreeAttachmentEventArgs e)
        {
            _hostTab = this.FindAncestorOfType<TabControl>();
            if (_hostTab != null)
                _hostTab.SelectionChanged += OnTabSelectionChanged;
            _hostWindow = this.FindAncestorOfType<Window>();
            if (_hostWindow != null)
                _hostWindow.PropertyChanged += OnWindowPropertyChanged;
            HoldDevicesWhileOpen();
        }

        private void OnDetached(object sender, VisualTreeAttachmentEventArgs e)
        {
            if (_hostTab != null)
            {
                _hostTab.SelectionChanged -= OnTabSelectionChanged;
                _hostTab = null;
            }
            if (_hostWindow != null)
            {
                _hostWindow.PropertyChanged -= OnWindowPropertyChanged;
                _hostWindow = null;
            }
            HoldDevicesWhileOpen();
        }

        private void OnWindowPropertyChanged(object sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == IsVisibleProperty || e.Property == Window.WindowStateProperty) HoldDevicesWhileOpen();
        }

        // The tab lists, previews and edits connected devices, so it needs them
        // even when they are released because the game is not running.
        private void HoldDevicesWhileOpen()
        {
            var isOpen = _hostWindow is { IsVisible: true } window && window.WindowState != WindowState.Minimized
                && _hostTab?.SelectedItem is TabItem tab && ReferenceEquals(tab.Content, this);

            if (_vm != null) _vm.IsOnScreen = isOpen;
            if (isOpen) _deviceHold ??= RGBController.Control.Hold();
            else
            {
                _vm?.StopIdentifying();
                _deviceHold?.Dispose();
                _deviceHold = null;
            }
        }

        // A ComboBox inside a tab raises this event too.
        private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!ReferenceEquals(e.Source, sender)) return;
            HoldDevicesWhileOpen();
            if (_vm is { IsOnScreen: true }) _vm.RefreshRotatingTip();
        }

        private async void OnImportClick(object sender, RoutedEventArgs e)
        {
            try { await ImportAsync(); }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"Could not import layers: {ex.Message}"); }
        }

        private async Task ImportAsync()
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;
            var loc = LocalizationService.Instance;

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = loc["Import Chromatics Layers"],
                AllowMultiple = false,
                FileTypeFilter = new List<FilePickerFileType> { ImportableLayerFileType }
            });

            if (files.Count == 0) return;
            var path = files[0].TryGetLocalPath();
            if (string.IsNullOrEmpty(path)) return;

            var owner = this.FindAncestorOfType<Window>() ?? topLevel as Window;
            if (owner == null) return;

            // Validate the file before showing the confirmation dialog so the
            // user doesn't have to dismiss two dialogs for a bad file.
            var (valid, reason) = await Task.Run(() => FileOperationsHelper.ValidateLayerFile(path));
            if (!valid)
            {
                await DialogService.ShowAsync(loc["Invalid File"],
                    $"{loc["The selected file cannot be imported."]}\n\n{loc[reason]}", owner);
                return;
            }

            bool confirmed = await DialogService.ConfirmAsync(loc["Import Layers"],
                loc["This replaces the layers of every device in the file. Other devices keep theirs, and your current layers are backed up first. Continue?"],
                loc["Continue"], loc["Cancel"], owner);
            if (!confirmed) return;

            if (!await Task.Run(() => MappingLayers.ImportMappingsFromPath(path)))
            {
                await DialogService.ShowAsync(loc["Nothing imported"],
                    loc["The file has no layers for the devices that are connected. Your layers have not changed. The Console tab has details."], owner);
                return;
            }

            _vm?.ReloadAfterImport();
        }

        private async void OnExportClick(object sender, RoutedEventArgs e)
        {
            try { await ExportAsync(); }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"Could not export layers: {ex.Message}"); }
        }

        private async Task ExportAsync()
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = LocalizationService.Instance["Export Chromatics Layers"],
                SuggestedFileName = "layers",
                DefaultExtension = "chromatics4",
                FileTypeChoices = new List<FilePickerFileType> { LayerFileType }
            });

            if (file == null) return;
            var path = file.TryGetLocalPath();
            if (string.IsNullOrEmpty(path)) return;

            await Task.Run(() => MappingLayers.ExportMappingsToPath(path));
        }

        // Export uses only the current Chromatics-4 extension.
        private static FilePickerFileType LayerFileType => new(LocalizationService.Instance["Chromatics Layer Files"])
        {
            Patterns = new[] { "*.chromatics4" }
        };

        // Import accepts all known Chromatics layer extensions - the file content
        // is validated by ValidateLayerFile regardless of extension, so a valid
        // Chromatics-2 or -3 payload loads cleanly on a Chromatics-4 install.
        private static FilePickerFileType ImportableLayerFileType => new(LocalizationService.Instance["Chromatics Layer Files"])
        {
            Patterns = new[] { "*.chromatics4", "*.chromatics3", "*.chromatics2" }
        };
    }
}
