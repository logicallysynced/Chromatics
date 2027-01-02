using Chromatics.Enums;
using Chromatics.Layers;
using Chromatics.Localization;
using Chromatics.ViewModels;
using Chromatics.ViewModels.Mapping;
using RGB.NET.Core;
using static Chromatics.Enums.Palette;

namespace Chromatics.Tests.ViewModels;

// The language is one setting for the whole process, so nothing else may run meanwhile.
[CollectionDefinition("Language", DisableParallelization = true)]
public class LanguageCollection { }

[Collection("Language")]
public sealed class TranslatedNamesTests : IDisposable
{
    private readonly TestConfigFolder _config = new();

    public void Dispose()
    {
        LocalizationService.Instance.SetLanguage(Language.English);
        _config.Dispose();
    }

    [Fact]
    public void ThePaletteFollowsTheLanguageAndFindsBothNames()
    {
        using var palette = new PaletteViewModel();
        palette.SelectedCategory = palette.Categories.Single(c => c.Value == PaletteTypes.PlayerStats);
        var category = palette.SelectedCategory;
        palette.SelectedItem = palette.Items.Single(i => i.EnglishName == "HP Empty");

        LocalizationService.Instance.SetLanguage(Language.German);

        Assert.Equal("Spielerwerte", category.DisplayName);
        Assert.Same(category, palette.SelectedCategory);
        Assert.Equal(LocalizationService.Instance["HP Empty"], palette.SelectedItemDisplayName);
        Assert.NotEqual("HP Empty", palette.SelectedItemDisplayName);

        foreach (var search in new[] { "HP Empty", palette.SelectedItemDisplayName })
        {
            palette.SearchText = search;
            Assert.Contains(palette.Items, i => i.EnglishName == "HP Empty");
        }
    }

    [Fact]
    public void ALayerCardFollowsTheLanguageAndKeepsItsChoices()
    {
        var layer = new Layer("1", 1, 0, LayerType.DynamicLayer, Guid.NewGuid(), RGBDeviceType.Keyboard, 1, 1, true, [], false, LayerModes.Fade);
        using var card = new LayerItemViewModel(layer, _ => { }, _ => { }, _ => { });
        Assert.Equal("Fade", card.SelectedMode.Name);

        LocalizationService.Instance.SetLanguage(Language.German);

        Assert.Equal((LayerModes.Fade, "Überblenden"), (card.SelectedMode.Value, card.SelectedMode.Name));
        Assert.Equal(1, card.LayerTypeIndex);
        Assert.Equal(card.TypeOptions[1].Name, LayerItemViewModel.TypeName(layer));
        Assert.NotEqual("Highlight", LayerItemViewModel.TypeName(layer));
    }
}
