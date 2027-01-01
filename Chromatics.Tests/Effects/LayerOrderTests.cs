using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Localization;
using RGB.NET.Core;

namespace Chromatics.Tests.Effects;

/// <summary>
/// Which of several layers shows, built and refreshed the way the game loop
/// does it. RGB.NET 3.2 and 4.0 sort groups at different times.
/// </summary>
[Collection("Effects")]
public class LayerOrderTests
{
    private const int Base = 1, Gauge = 2, Castbar = 3, Raid = 500, RaidFlash = 700, Cutscene = 1300, DamageFlash = 1500;

    private readonly EffectStage _stage = new(new EffectVariant("order") { StripLights = 1 });
    private readonly Dictionary<int, EffectLedGroup> _groups = [];

    public LayerOrderTests() => _stage.Group.Detach();

    [Theory]
    [InlineData(Base, Gauge)]
    [InlineData(Base, Gauge, Castbar)]
    [InlineData(Castbar, Gauge, Base)]
    [InlineData(Base, Gauge, Raid)]
    [InlineData(Base, Gauge, Castbar, DamageFlash, Cutscene)]
    [InlineData(Base, Gauge, Castbar, Raid, Cutscene, DamageFlash)]
    public void TheHighestLayerShows(params int[] order)
    {
        foreach (var z in order) Add(z);
        Tick();
        Assert.Equal(order.Max(), Shown());

        // Taking layers away from the top shows each one below in turn.
        foreach (var z in order.OrderDescending().SkipLast(1))
        {
            _groups[z].Detach();
            _groups.Remove(z);
            Tick();
            Assert.Equal(_groups.Keys.Max(), Shown());
        }
    }

    [Fact]
    public void DraggingALayerAboveAnother_SwapsThem()
    {
        Add(Base);
        Add(Gauge);
        Add(Castbar);

        (_groups[Gauge].ZIndex, _groups[Castbar].ZIndex) = (Castbar, Gauge);
        Tick();

        Assert.Equal(Gauge, Shown());
    }

    // The Arcadia flash rises over the other layers and sinks again.
    [Fact]
    public void ARaidFlash_RisesAndSinksWhileItIsShowing()
    {
        Add(Base);
        Add(Gauge);
        Add(Raid);
        Add(600);

        _groups[Raid].ZIndex = RaidFlash;
        Tick();
        Assert.Equal(Raid, Shown());

        _groups[Raid].ZIndex = Base;
        Tick();
        Assert.Equal(600, Shown());
    }

    [Fact]
    public void OnOneLevel_TheLastToAttachShows()
    {
        Add(Gauge);
        Add(Castbar);
        _groups[Castbar].ZIndex = Gauge;

        Tick();
        Assert.Equal(Castbar, Shown());

        _groups[Gauge].Detach();
        _groups[Gauge].Attach(_stage.Surface);
        Assert.Equal(Gauge, Shown());
    }

    private void Add(int z) =>
        _groups[z] = new EffectLedGroup(_stage.Surface, _stage.Leds) { ZIndex = z, Brush = Colour(z) };

    // GameController attaches every dynamic layer again on each tick.
    private void Tick()
    {
        foreach (var z in new[] { Gauge, Castbar }.Where(_groups.ContainsKey))
        {
            _groups[z].Detach();
            _groups[z].Attach(_stage.Surface);
        }
    }

    private static SolidColorBrush Colour(int z) => new(Rgb.Of(z / 256, z % 256, 9));

    private int Shown()
    {
        _stage.Step(0.05);
        var colour = _stage.ColourOf(_stage.Leds[0]);
        return colour[0] * 256 + colour[1];
    }
}
