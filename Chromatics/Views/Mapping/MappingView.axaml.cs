using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Chromatics.Core;
using Chromatics.Helpers;
using Chromatics.Localization;
using Chromatics.Layers;
using Chromatics.ViewModels.Mapping;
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

        public MappingView()
        {
            InitializeComponent();
            AttachedToVisualTree += OnAttached;
            DetachedFromVisualTree += OnDetached;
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

            if (DataContext is MappingViewModel vm)
                vm.RefreshRotatingTip();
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

            if (isOpen) _deviceHold ??= RGBController.Control.Hold();
            else
            {
                (DataContext as MappingViewModel)?.StopIdentifying();
                _deviceHold?.Dispose();
                _deviceHold = null;
            }
        }

        // Default Avalonia TabControl keeps every TabItem's content materialised
        // and just hides the inactive ones — so neither AttachedToVisualTree
        // nor IsVisibleProperty change on this UserControl fire when the user
        // switches tabs. Subscribing to the parent TabControl's
        // SelectionChanged is the reliable signal: when the new SelectedContent
        // is this view, the Mapping tab just became active.
        private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            HoldDevicesWhileOpen();
            if (sender is TabControl tc
                && ReferenceEquals(tc.SelectedContent, this)
                && DataContext is MappingViewModel vm)
            {
                vm.RefreshRotatingTip();
            }
        }

        private async void OnImportClick(object sender, RoutedEventArgs e)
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
                await ShowMessageDialog(owner,
                    loc["Invalid File"],
                    $"{loc["The selected file cannot be imported."]}\n\n{loc[reason]}",
                    isError: true);
                return;
            }

            bool confirmed = await ShowConfirmDialog(owner,
                loc["Import Layers"],
                loc["This replaces the layers of every device in the file. Other devices keep theirs, and your current layers are backed up first. Continue?"]);
            if (!confirmed) return;

            if (!await Task.Run(() => MappingLayers.ImportMappingsFromPath(path)))
            {
                await ShowMessageDialog(owner, loc["Nothing imported"],
                    loc["The file has no layers for the devices that are connected. Your layers have not changed. The Console tab has details."],
                    isError: true);
                return;
            }

            if (DataContext is MappingViewModel vm)
                vm.ReloadAfterImport();
        }

        private async void OnExportClick(object sender, RoutedEventArgs e)
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export Chromatics Layers",
                SuggestedFileName = "layers",
                DefaultExtension = "chromatics4",
                FileTypeChoices = new List<FilePickerFileType> { LayerFileType }
            });

            if (file == null) return;
            var path = file.TryGetLocalPath();
            if (string.IsNullOrEmpty(path)) return;

            await Task.Run(() => MappingLayers.ExportMappingsToPath(path));
        }

        private static async Task<bool> ShowConfirmDialog(Window owner, string title, string message)
        {
            var result = false;

            var dialog = new Window
            {
                Title = title,
                Width = 400,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                SizeToContent = SizeToContent.Height,
            };

            var yesBtn = new Button { Content = LocalizationService.Instance["Continue"], MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };
            var noBtn  = new Button { Content = LocalizationService.Instance["Cancel"], MinWidth = 90, HorizontalContentAlignment = HorizontalAlignment.Center };

            yesBtn.Click += (_, _) => { result = true;  dialog.Close(); };
            noBtn.Click  += (_, _) => { result = false; dialog.Close(); };

            dialog.Content = new StackPanel
            {
                Margin  = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation         = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing             = 8,
                        Children            = { noBtn, yesBtn },
                    }
                }
            };

            await dialog.ShowDialog(owner);
            return result;
        }

        private static async Task ShowMessageDialog(Window owner, string title, string message, bool isError = false)
        {
            var dialog = new Window
            {
                Title = title,
                Width = 400,
                CanResize = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                SizeToContent = SizeToContent.Height,
            };

            var okBtn = new Button { Content = LocalizationService.Instance["OK"], MinWidth = 80, HorizontalContentAlignment = HorizontalAlignment.Center };
            okBtn.Click += (_, _) => dialog.Close();

            dialog.Content = new StackPanel
            {
                Margin  = new Thickness(20),
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                    new StackPanel
                    {
                        Orientation         = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children            = { okBtn },
                    }
                }
            };

            await dialog.ShowDialog(owner);
        }

        // Export uses only the current Chromatics-4 extension.
        private static readonly FilePickerFileType LayerFileType = new("Chromatics Layer Files")
        {
            Patterns = new[] { "*.chromatics4" }
        };

        // Import accepts all known Chromatics layer extensions — the file content
        // is validated by ValidateLayerFile regardless of extension, so a valid
        // Chromatics-2 or -3 payload loads cleanly on a Chromatics-4 install.
        private static readonly FilePickerFileType ImportableLayerFileType = new("Chromatics Layer Files")
        {
            Patterns = new[] { "*.chromatics4", "*.chromatics3", "*.chromatics2" }
        };
    }
}
