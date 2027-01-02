using Chromatics.Models;
using Chromatics.ViewModels;
using static Chromatics.Enums.Palette;

namespace Chromatics.Tests.ViewModels;

[Collection("Effects")]
public sealed class PaletteViewModelTests : IDisposable
{
    private readonly TestConfigFolder _config = new();
    private readonly PaletteViewModel _palette = new();

    public void Dispose() => _config.Dispose();

    private void Pick(PaletteTypes category) => _palette.SelectedCategory = _palette.Categories.Single(c => c.Value == category);

    private string[] Names() => [.. _palette.Items.Select(i => i.DisplayName)];

    [Fact]
    public void SearchLooksInsideThePickedCategory()
    {
        _palette.SearchText = " hp  EMPTY ";
        Assert.Equal(["HP Empty", "Target HP (Empty)", "Focus Target HP (Empty)"], Names());

        Pick(PaletteTypes.PlayerStats);
        Assert.Equal(["HP Empty"], Names());

        Pick(PaletteTypes.JobClasses);
        Assert.Empty(Names());
        Assert.True(_palette.HasNoMatches);

        _palette.SearchText = null!;
        Assert.NotEmpty(Names());
        Assert.All(_palette.Items, i => Assert.Equal(PaletteTypes.JobClasses, i.Category));
        Assert.False(_palette.HasNoMatches);
    }

    [Fact]
    public void SearchFindsNamesWithLettersMissingFromKeyboards()
    {
        _palette.SearchText = "pandaemonium";
        Assert.Equal(["Pandæmonium (Base)", "Pandæmonium (Highlight)"], Names());
    }

    [Fact]
    public void TheSelectionStaysWhileItIsInTheList()
    {
        var item = _palette.SelectedItem = _palette.Items.Single(i => i.Id == nameof(PaletteColorModel.IdentifyFlash));
        Assert.Equal(PaletteTypes.Chromatics, item.Category);

        _palette.SearchText = "identify";
        Assert.Same(item, _palette.SelectedItem);

        _palette.SearchText = "weather";
        Assert.Null(_palette.SelectedItem);
    }

    // The game's status list has unfinished entries. One came in with a Japanese name.
    [Fact]
    public void NoNameIsInJapanese() =>
        Assert.DoesNotContain(_palette.Items, i => i.DisplayName.Any(c => c is '●' or (>= '\u3040' and <= '\u9fff')));
}
