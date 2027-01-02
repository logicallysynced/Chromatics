using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Helpers;
using Chromatics.Localization;
using Chromatics.ViewModels;
using Chromatics.Views.Dialogs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace Chromatics.Views
{
    public partial class PaletteView : UserControl
    {
        public PaletteView()
        {
            InitializeComponent();
        }

        private async void OnImportClick(object sender, RoutedEventArgs e)
        {
            try { await ImportAsync(); }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"Could not import the palette: {ex.Message}"); }
        }

        private async Task ImportAsync()
        {
            var loc = LocalizationService.Instance;
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;

            var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = loc["Import Chromatics Color Palette"],
                AllowMultiple = false,
                FileTypeFilter = new List<FilePickerFileType> { ImportablePaletteFileType, LegacyPaletteFileType },
            });

            if (files.Count == 0) return;
            var path = files[0].TryGetLocalPath();
            if (string.IsNullOrEmpty(path)) return;

            // Validate JSON-format palette files before handing off to the importer.
            // The legacy .chromatics XML format is self-describing and validated by
            // the XML deserialiser inside ImportColorMappingsFromPath, so skip it here.
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".chromatics")
            {
                var (valid, reason) = FileOperationsHelper.ValidatePaletteFile(path);
                if (!valid)
                {
                    await DialogService.ShowAsync(loc["Unable to Import Palette"], loc[reason]);
                    return;
                }
            }

            if (DataContext is PaletteViewModel vm)
                vm.ImportFromPath(path);
        }

        private async void OnExportClick(object sender, RoutedEventArgs e)
        {
            try { await ExportAsync(); }
            catch (Exception ex) { Logger.WriteConsole(LoggerTypes.Error, $"Could not export the palette: {ex.Message}"); }
        }

        private async Task ExportAsync()
        {
            var topLevel = TopLevel.GetTopLevel(this);
            if (topLevel == null) return;

            var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = LocalizationService.Instance["Export Chromatics Color Palette"],
                SuggestedFileName = "mypalette",
                DefaultExtension = "chromatics4",
                FileTypeChoices = new List<FilePickerFileType> { PaletteFileType },
            });

            if (file == null) return;
            var path = file.TryGetLocalPath();
            if (string.IsNullOrEmpty(path)) return;

            if (DataContext is PaletteViewModel vm)
                vm.ExportToPath(path);
        }

        // Export uses only the current Chromatics-4 extension.
        private static FilePickerFileType PaletteFileType => new(LocalizationService.Instance["Chromatics Palette Files"])
        {
            Patterns = new[] { "*.chromatics4" }
        };

        // Import accepts all known Chromatics JSON palette extensions.
        // ImportColorMappingsFromPath dispatches on extension internally.
        private static FilePickerFileType ImportablePaletteFileType => new(LocalizationService.Instance["Chromatics Palette Files"])
        {
            Patterns = new[] { "*.chromatics4", "*.chromatics3", "*.chromatics2" }
        };

        // Legacy XML-format palette files from the pre-3.x era.
        private static FilePickerFileType LegacyPaletteFileType => new(LocalizationService.Instance["Legacy Palette Files"])
        {
            Patterns = new[] { "*.chromatics" }
        };
    }
}
