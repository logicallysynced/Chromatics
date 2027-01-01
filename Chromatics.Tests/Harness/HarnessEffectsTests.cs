using System.Reflection;
using Chromatics.Core;
using Chromatics.DecoratorHarnessUI;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Effects;
using Chromatics.Tests.Layers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using RGB.NET.Core;

namespace Chromatics.Tests.Harness;

[Collection("Effects")]
public class HarnessEffectsTests
{
    private static readonly HarnessEffect[] _all = [.. EffectSamples.All()];

    public static TheoryData<string> Names() => [.. _all.Select(e => e.DisplayName)];

    private static HarnessEffect Get(string name) => _all.Single(e => e.DisplayName == name);

    private static RecipeEditor Edit(HarnessEffect effect) => new(effect.Recipe, effect.Colors.Highlights.Length);

    private static Type TypeOf(HarnessEffect effect)
    {
        var body = effect.Recipe.Build.Body;
        while (body is System.Linq.Expressions.UnaryExpression u) body = u.Operand;
        return body.Type;
    }

    [Fact]
    public void EveryDecoratorIsInTheList()
    {
        var inHarness = EffectSamples.Decorators.Select(TypeOf).ToHashSet();
        var inApp = typeof(EffectRandom).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsClass: true } && typeof(IDecorator).IsAssignableFrom(t));

        Assert.Empty(inApp.Where(t => !inHarness.Contains(t)).Select(t => t.Name));
        foreach (var mover in typeof(GradientMotion).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            Assert.Contains(EffectSamples.Decorators, e => e.Name == $"{nameof(GradientMotion)}.{mover.Name}");
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EverySettingHasALabelAndLimits_AndStartsInsideThem(string name)
    {
        foreach (var setting in Edit(Get(name)).Settings)
        {
            Assert.True(SettingViewModel.IsKnown(setting), $"{setting.Name} needs a line in SettingViewModel.");

            var view = new SettingViewModel(setting, () => { });
            if (view.Number is { } number) Assert.InRange(number, view.Minimum, view.Maximum);
            if (view.IsList && setting.Value is not null) Assert.Contains(setting.Value, view.Options);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void AnUnchangedEffectPlaysAsInTheApp(string name)
    {
        var effect = Get(name);
        // Listens to the sound card.
        if (TypeOf(effect) == typeof(AudioVisualizerEffect)) return;

        Assert.Equal(Play(effect.Recipe, effect.Colors), Play(Edit(effect).Build(effect.Colors.Highlights.Length), effect.Colors));
    }

    private static List<string> Play(EffectRecipe recipe, EffectColors colors)
    {
        var clock = new ManualClock();
        var variant = new EffectVariant("keyboard") { Keyboard = Chromatics.Enums.KeyboardLocalization.qwerty };
        var (surface, leds) = TestBoard.Create(variant.DeviceType, variant.Keys(), clock);
        EffectRandom.Seed = 1;
        try
        {
            var group = new EffectLedGroup(surface, leds);
            var running = recipe.Start(group, surface, colors);
            var frames = new List<string>();
            for (int i = 0; i < 40; i++)
            {
                clock.Advance(0.05);
                surface.Update();
                frames.Add(string.Join(" ", leds.Select(l => l.Output.ToString())));
            }
            running.Stop();
            return frames;
        }
        finally
        {
            EffectRandom.Seed = null;
            surface.Dispose();
        }
    }

    [Fact]
    public void EveryChangeReachesTheEffect()
    {
        var editor = Edit(Get("BPMStarfieldDecorator"));
        editor.Settings.Single(s => s.Name == "bpm").Value = 64;
        Assert.Contains("10, 64, 80,", editor.PrintRecipe(1));
        Assert.Contains("10, 64, 80,", new RecipeEditor(editor.Build(1), 1).PrintRecipe(1));
    }

    [Fact]
    public void ARuleCanBeReplacedAndRestored()
    {
        var editor = Edit(Get("[Raid]  Summit of Everkeep (Zoraal Ja)"));
        var leds = editor.Settings.Single(s => s.Name == "numberOfLeds");
        Assert.Equal("c.Leds / 6", leds.Rule);
        Assert.Contains("(c.Group, c.Leds / 6, 198,", editor.PrintRecipe(3));

        leds.Value = 12;
        Assert.Contains("(c.Group, 12, 198,", editor.PrintRecipe(3));

        leds.FollowRule();
        Assert.Contains("(c.Group, c.Leds / 6, 198,", editor.PrintRecipe(3));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(16)]
    public void AGradientTakesAnyNumberOfColours(int count)
    {
        var effect = Get("[Raid]  Interphos (Queen Eternal)");
        var shape = Edit(effect).Build(count).Gradient!;
        Assert.Equal(count, shape.Stops.Max(s => s.Color));
        shape.Create(new EffectColors(Color.Transparent, new Color[count]));
    }

    [Fact]
    public void TempoShortcutsMultiply_AndCycleShortcutsSetTheLength()
    {
        var editor = Edit(Get("BPMRippleDecorator"));
        var bpm = new SettingViewModel(editor.Settings.Single(s => s.Name == "bpm"), () => { });
        bpm.ApplyCommand.Execute("x2");
        Assert.Equal(256, bpm.Number);
        bpm.ApplyCommand.Execute("/4");
        Assert.Equal(64, bpm.Number);

        var cycle = new SettingViewModel(editor.Settings.Single(s => s.Name == "beatsPerCycle"), () => { });
        cycle.ApplyCommand.Execute("x4");
        Assert.Equal(0.25m, cycle.Number);
    }

    [Fact]
    public void TheCodeOfEveryEffectCompiles_AndBuildsTheSameEffect()
    {
        // None of the app's own recipes need brackets or casts yet.
        HarnessEffect sums = _all[0] with
        {
            Name = "Sums",
            Recipe = new(c => new BPMStarfieldDecorator(c.Group, 20 - (c.Leds - 3) / 2, (int)(c.Leds * 1.5), c.Leds / 2.0, c.Highlights, c.Surface, 1, false, c.Base)),
        };
        HarnessEffect[] all = [.. _all, sums];
        var entries = all.SelectMany(e => Enum.GetValues<CodeMode>().Select(mode => (Effect: e, Mode: mode))).ToList();
        string List(Func<CodeMode, bool> ofKind) => string.Join("\n", entries.Where(e => ofKind(e.Mode))
            .Select(e => CatalogCode.Write(e.Mode, e.Effect, Edit(e.Effect))));

        var source = $$"""
            using Chromatics.Extensions.RGB.NET;
            using Chromatics.Extensions.RGB.NET.Decorators;
            using Chromatics.Layers;
            using RGB.NET.Core;
            public static class Pasted
            {
                public static readonly RaidEffect[] Raid = [
            {{List(m => m != CodeMode.Weather)}}
                ];
                public static readonly WeatherEffect[] Weather = [
            {{List(m => m == CodeMode.Weather)}}
                ];
            }
            """;

        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("Pasted", [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var output = new MemoryStream();
        var result = compilation.Emit(output, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Empty(result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()));

        var pasted = Assembly.Load(output.ToArray()).GetType("Pasted")!;
        var raid = (RaidEffect[])pasted.GetField("Raid")!.GetValue(null)!;
        var weather = (WeatherEffect[])pasted.GetField("Weather")!.GetValue(null)!;
        Assert.Equal(all.Length * 2, raid.Length);
        Assert.Equal(all.Length, weather.Length);

        var palette = new PaletteColorModel();
        foreach (var (entry, copy) in entries.Where(e => e.Mode != CodeMode.Weather).Zip(raid))
        {
            AssertSame(entry.Effect, copy.Name, copy.Recipe, copy.Colors(palette));
            if (entry.Effect.Raid is not { } original) continue;
            Assert.Equal(original.Zones, copy.Zones);
            Assert.Same(original.KeyColor?.Invoke(palette), copy.KeyColor?.Invoke(palette));
            Assert.Equal(original.BgmId ?? (entry.Mode == CodeMode.RaidPhase ? 0u : null), copy.BgmId);
            Assert.Equal(original.FollowsMusic || entry.Mode == CodeMode.RaidPhase, copy.FollowsMusic);
        }
        foreach (var (entry, copy) in entries.Where(e => e.Mode == CodeMode.Weather).Zip(weather))
        {
            AssertSame(entry.Effect, copy.Name, copy.Recipe, copy.Colors(palette));
            if (entry.Effect.Weather is not { } original) continue;
            Assert.Equal(original.Weathers, copy.Weathers);
            Assert.Equal(original.Zone, copy.Zone);
            Assert.Equal(CatalogText.SettingOf(original), CatalogText.SettingOf(copy));
        }

        static void AssertSame(HarnessEffect effect, string name, EffectRecipe recipe, EffectColors colors)
        {
            Assert.Equal(effect.Name, name);
            Assert.Equal(CatalogText.Of(effect.Recipe), CatalogText.Of(recipe));
            Assert.Equal(effect.Colors.Highlights.Prepend(effect.Colors.Base).Select(CatalogText.Hex), colors.Highlights.Prepend(colors.Base).Select(CatalogText.Hex));
        }
    }

    // Providers save what they find, and that must never reach the user's own file.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheHarnessWorksOnACopyOfTheSettings(bool exists)
    {
        using var config = new TestConfigFolder();
        var before = AppSettings.GetSettings();
        var real = Path.Combine(config.Path, "real");
        var file = Path.Combine(real, "settings.chromatics4");
        try
        {
            if (exists)
            {
                FileOperationsHelper.SetConfigDirectoryOverride(real);
                AppSettings.SaveSettings(new SettingsModel { rgbRefreshRate = 0.123 });
            }
            var content = exists ? File.ReadAllText(file) : null;

            HarnessProviders.UseCopyOfSettings(real);

            Assert.NotEqual(real, FileOperationsHelper.GetConfigDirectory());
            Assert.NotEqual(FileOperationsHelper.UserConfigDirectory, FileOperationsHelper.GetConfigDirectory());
            Assert.Empty(Directory.GetFiles(FileOperationsHelper.GetConfigDirectory()));
            Assert.Equal(exists, Directory.Exists(real));
            if (!exists) return;
            Assert.Equal(0.123, AppSettings.GetSettings().rgbRefreshRate);

            AppSettings.SaveSettings(new SettingsModel());
            Assert.Equal(content, File.ReadAllText(file));
        }
        finally
        {
            FileOperationsHelper.SetConfigDirectoryOverride(config.Path);
            AppSettings.SaveSettings(before);
        }
    }
}
