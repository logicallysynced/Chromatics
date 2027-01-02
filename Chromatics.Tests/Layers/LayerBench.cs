using System.Reflection;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Layers;
using Chromatics.Models;
using Chromatics.Tests.Core;
using Chromatics.Tests.Effects;
using RGB.NET.Core;
using RGB.NET.Devices.Debug;
using Sharlayan.Core;
using Sharlayan.Core.Enums;
using Modifiers = Chromatics.Layers.KeybindsProcessor.Modifiers;

namespace Chromatics.Tests.Layers;

/// <summary>What the layers read from the game in one tick.</summary>
public sealed class FakeGame
{
    /// <summary>False while the game's memory cannot be read at all.</summary>
    public bool CanRead = true;

    /// <summary>Null while the game has no player, as during a zone change.</summary>
    public ActorItem? Player = new()
    {
        ID = 10, Job = Actor.Job.WAR, Level = 90, HPCurrent = 100, HPMax = 100, MPCurrent = 10000, MPMax = 10000,
    };

    public PlayerInfo Info = new();

    /// <summary>Null when the game hands out no target data.</summary>
    public TargetInfo? Targets = new();

    public JobResourcesContainer Gauges = new();
    public string? Zone = "Middle La Noscea";
    public string? Weather = "Fair Skies";
    public bool InInstance, InCutscene, BellPopped;

    /// <summary>The player is the one from before a loading screen.</summary>
    public bool IsLoading;
    public uint Bgm;
    public List<ActionItem>? Actions = [];
    public Modifiers Pushed = Modifiers.None;

    /// <summary>False when the game's files cannot be found.</summary>
    public bool HasExpTable = true;

    // The experience each level takes.
    private static readonly Dictionary<int, int> _expTable = Enumerable.Range(1, 100).ToDictionary(level => level, level => level * 1000);

    public ActorItem Me => Player!;

    /// <summary>The game as the layers get to see it.</summary>
    public GameFrame Frame => CanRead ? new Fake(this) : GameFrame.Unreadable;

    private sealed class Fake(FakeGame game) : GameFrame
    {
        public override ActorItem? Player => game.Player;
        public override bool IsPlayerStale => game.IsLoading;
        public override PlayerInfo? PlayerInfo => game.Player != null ? game.Info : null;
        public override TargetInfo? Targets => game.Targets;
        public override JobResourcesContainer? Gauges => game.Gauges;
        public override string? Zone => game.Zone;
        public override string? Weather => game.Weather;
        public override bool IsLoggedIn => true;
        public override bool InInstance => game.InInstance;
        public override bool WatchingCutscene => game.InCutscene;
        public override bool? BellPopped => game.BellPopped;
        public override uint CurrentBgmId => game.Bgm;
        public override uint FirstSceneBgmId => game.Bgm;
        public override IEnumerable<ActionItem>? Actions => game.Actions;
        public override IReadOnlyDictionary<int, int>? ExpTable => game.HasExpTable ? _expTable : null;
        public override Modifiers PushedModifiers => game.Pushed;
    }

    public static ActorItem Mob(uint id, int hp, int max, bool inCombat = true, bool hostile = true, double cast = 0) => new()
    {
        ID = id, Type = hostile ? Actor.Type.Monster : Actor.Type.PC, HPCurrent = hp, HPMax = max,
        CombatFlags = (byte)((inCombat ? 2 : 0) | (hostile ? 1 : 0)),
        IsCasting1 = cast > 0, CastingTime = 10, CastingProgress = (float)(cast * 10),
    };

    public void Cast(double progress)
    {
        Me.IsCasting1 = progress > 0;
        Me.CastingTime = 10;
        Me.CastingProgress = (float)(progress * 10);
    }
}

/// <summary>A fake device with a row of keys.</summary>
public sealed record Board(Guid Id, IRGBDevice Device, DeviceId Port, LedId[] Keys, string Name, RGBDeviceType Type);

/// <summary>Gives every palette entry its own colour, so a key tells which entry painted it.</summary>
internal sealed class TestPalette : IDisposable
{
    public const string Below = "below", Black = "black";

    private readonly Dictionary<ColorMapping, System.Drawing.Color> _before = [];
    private readonly Dictionary<string, string> _names = [];

    public TestPalette()
    {
        int i = 0;
        foreach (var field in typeof(PaletteColorModel).GetFields().Where(f => f.FieldType == typeof(ColorMapping)))
        {
            var mapping = (ColorMapping)field.GetValue(Colors)!;
            _before[mapping] = mapping.Color;
            mapping.Color = System.Drawing.Color.FromArgb(i * 53 % 256, i * 101 % 256, 40 + ((i >> 8) * 24));
            _names[Hex(mapping)] = field.Name;
            i++;
        }
    }

    public PaletteColorModel Colors { get; } = RGBController.GetActivePalette();

    public static Color Rgb(ColorMapping mapping) => ColorHelper.ColorToRGBColor(mapping.Color);

    public static string Hex(ColorMapping mapping) => CatalogText.Hex(Rgb(mapping));

    /// <summary>Gives an entry another colour, as the palette tab does.</summary>
    public void Recolor(string name, int r, int g, int b)
    {
        var mapping = Entry(name);
        _names.Remove(Hex(mapping));
        mapping.Color = System.Drawing.Color.FromArgb(r, g, b);
        _names[Hex(mapping)] = name;
    }

    public ColorMapping Entry(string name) => (ColorMapping)typeof(PaletteColorModel).GetField(name)!.GetValue(Colors)!;

    /// <summary>The palette entry with this colour, or what shows when no layer paints.</summary>
    public string NameOf(Color color)
    {
        var hex = CatalogText.Hex(color);
        return hex switch
        {
            LayerBench.NothingHex => Below,
            "#000000" => Black,
            _ => _names.GetValueOrDefault(hex, hex),
        };
    }

    public void Dispose()
    {
        foreach (var (mapping, color) in _before) mapping.Color = color;
    }
}

/// <summary>
/// Puts layers on fake devices in the app's own surface and takes them through
/// the game loop's own step, with a made-up game.
/// </summary>
public abstract class LayerBench : IAsyncLifetime
{
    public const string NothingHex = "#010203";

    private static readonly LedId[] _row =
    [
        LedId.Keyboard_Q, LedId.Keyboard_W, LedId.Keyboard_E, LedId.Keyboard_R, LedId.Keyboard_T, LedId.Keyboard_Y,
        LedId.Keyboard_U, LedId.Keyboard_I, LedId.Keyboard_O, LedId.Keyboard_P, LedId.Keyboard_A, LedId.Keyboard_S,
        LedId.Keyboard_D, LedId.Keyboard_F, LedId.Keyboard_G, LedId.Keyboard_H, LedId.Keyboard_J, LedId.Keyboard_K,
        LedId.Keyboard_L, LedId.Keyboard_Z, LedId.Keyboard_X, LedId.Keyboard_C,
    ];

    // Layer processors remember a layer by its id.
    private static int _lastId = 91000;

    private readonly DebugDeviceProvider _provider = new();
    private readonly DeviceProviderEntry _entry;
    private readonly TestConfigFolder _config = new();
    private readonly List<EffectLedGroup> _below = [];
    private readonly List<Layer> _layers = [];
    private readonly List<Board> _boards = [];
    private readonly EffectTypesModel _effects = RGBController.GetEffectsSettings();
    private readonly Dictionary<PropertyInfo, object?> _effectsBefore = [];
    private bool _loaded;

    private protected readonly TestPalette Palette = new();
    protected readonly RGBSurface Surface = RGBController.GetLiveSurfaces();
    protected readonly FakeGame Game = new();

    protected LayerBench()
    {
        _entry = new FakeEntry(() => _provider).Entry;
        foreach (var setting in typeof(EffectTypesModel).GetProperties().Where(p => p.CanWrite))
            _effectsBefore[setting] = setting.GetValue(_effects);
    }

    protected static LayerProcessorFactory Processors => LayerProcessorFactory.Instance;

    protected EffectTypesModel Effects => _effects;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        foreach (var layer in _layers) MappingLayers.RemoveLayer(layer.layerID);
        GameController.ProcessLayers([], GameFrame.Unreadable);
        foreach (var group in _below) group.Detach();
        RGBController.StopEffects();
        foreach (var board in _boards) RGBController.SetBaseLayerEffect(board.Id, false);
        if (_loaded) await DeviceProviders.Unload(_entry);
        RGBController.ForgetSavedDevices();
        foreach (var (setting, value) in _effectsBefore) setting.SetValue(_effects, value);
        RaidEffectState.raidEffectsRunning = false;
        RaidEffectState.delayedStartUntil = DateTime.MinValue;
        Palette.Dispose();
        _config.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Plugs in a device with a row of keys.</summary>
    protected async Task<Board> PlugAsync(int keys, string name = "board", RGBDeviceType type = RGBDeviceType.Keyboard)
    {
        var ids = _row.Take(keys).ToArray();
        var before = RGBController.GetLiveDevices();
        var port = _provider.SimulateArrive(TestBoard.Layout(type, [.. ids.Select((k, i) => (k, 0, i))]), name);
        // A device that is there when its provider loads does not wait for the provider to settle.
        if (!_loaded) await DeviceProviders.Load(_entry);
        _loaded = true;
        await Wait.UntilAsync(() => RGBController.GetLiveDevices().Count > before.Count);
        var (guid, device) = RGBController.GetLiveDevices().Single(d => !before.ContainsKey(d.Key));

        // What shows through where no layer paints.
        _below.Add(new EffectLedGroup(Surface, device.Leds) { ZIndex = -1, Brush = new SolidColorBrush(Rgb.Of(1, 2, 3)) });
        var board = new Board(guid, device, port, ids, name, type);
        _boards.Add(board);
        return board;
    }

    /// <summary>
    /// Plugs in several devices at once, which is quicker than one after another.
    /// Each needs its own number of keys, because that is how they are told apart.
    /// </summary>
    protected async Task<Board[]> PlugTogetherAsync(params int[] keyCounts)
    {
        Assert.False(_loaded, "Plug these in before any other device.");
        Assert.Equal(keyCounts.Length, keyCounts.Distinct().Count());
        var ports = keyCounts.ToDictionary(
            keys => keys,
            keys => _provider.SimulateArrive(TestBoard.Layout(RGBDeviceType.Keyboard, [.. _row.Take(keys).Select((k, i) => (k, 0, i))]), $"board of {keys}"));
        var before = RGBController.GetLiveDevices();
        await DeviceProviders.Load(_entry);
        _loaded = true;
        await Wait.UntilAsync(() => RGBController.GetLiveDevices().Count >= before.Count + keyCounts.Length);

        var arrived = RGBController.GetLiveDevices().Where(d => !before.ContainsKey(d.Key)).ToDictionary(d => d.Value.Leds.Count());
        return [.. keyCounts.Select(keys =>
        {
            var (guid, device) = arrived[keys];
            _below.Add(new EffectLedGroup(Surface, device.Leds) { ZIndex = -1, Brush = new SolidColorBrush(Rgb.Of(1, 2, 3)) });
            var board = new Board(guid, device, ports[keys], [.. _row.Take(keys)], $"board of {keys}", RGBDeviceType.Keyboard);
            _boards.Add(board);
            return board;
        })];
    }

    /// <summary>Unplugs a device, runs the game loop without it and plugs it back into the same port.</summary>
    protected async Task ReplugAsync(Board board, int ticksWithout = 3)
    {
        int changes = 0;
        void Count(object? sender, EventArgs e) => Interlocked.Increment(ref changes);
        RGBController.DeviceConnectionChanged += Count;
        try
        {
            _provider.SimulateDepart(board.Port);
            await Wait.UntilAsync(() => Volatile.Read(ref changes) >= 1);
            for (int i = 0; i < ticksWithout; i++)
            {
                Tick();
                Surface.Update();
            }
            _provider.SimulateArrive(TestBoard.Layout(board.Type, [.. board.Keys.Select((k, i) => (k, 0, i))]), board.Name);
            await Wait.UntilAsync(() => Volatile.Read(ref changes) >= 2);
        }
        finally
        {
            RGBController.DeviceConnectionChanged -= Count;
        }
    }

    private Layer Add(Board board, LayerType root, int type, int z, LayerModes mode, bool bleed, IEnumerable<LedId>? keys, bool request = true)
    {
        var leds = (keys ?? board.Keys).Select((k, i) => (k, i)).ToDictionary(k => k.i, k => k.k);
        var layer = new Layer("1", ++_lastId, _layers.Count, root, board.Id, board.Type, type, z, true, leds, bleed, mode);
        // Every layer gets a request when the game connects. One that is copied in later does not.
        if (request) layer.requestUpdate = true;
        MappingLayers.GetLayers()[layer.layerID] = layer;
        _layers.Add(layer);
        return layer;
    }

    protected Layer Dynamic(Board board, DynamicLayerType type, LayerModes mode = LayerModes.Interpolate, bool bleed = false, int z = 5, IEnumerable<LedId>? keys = null) =>
        Add(board, LayerType.DynamicLayer, (int)type, z, mode, bleed, keys);

    /// <summary>A layer that Copy Layers adds while the game runs. Nothing asks it for an update.</summary>
    protected Layer Copied(Board board, DynamicLayerType type, LayerModes mode = LayerModes.Interpolate) =>
        Add(board, LayerType.DynamicLayer, (int)type, 5, mode, false, null, request: false);

    protected Layer Background(Board board, BaseLayerType type) => Add(board, LayerType.BaseLayer, (int)type, 1, LayerModes.None, false, null);

    protected Layer EffectLayer(Board board) => Add(board, LayerType.EffectLayer, 0, 1000, LayerModes.None, false, null);

    /// <summary>Changes a layer the way the Mappings tab does, which always asks for an update.</summary>
    protected static void Edit(Layer layer, Action<Layer> change)
    {
        change(layer);
        layer.requestUpdate = true;
    }

    /// <summary>Saving the palette asks every layer for an update.</summary>
    protected void PaletteSaved()
    {
        foreach (var layer in _layers) layer.requestUpdate = true;
    }

    protected void Delete(Layer layer)
    {
        MappingLayers.RemoveLayer(layer.layerID);
        _layers.Remove(layer);
    }

    /// <summary>What the game loop does on the way to the title screen.</summary>
    protected static void LogOut()
    {
        RGBController.StopEffects();
        Processors.DisposeAll();
    }

    /// <summary>What the game loop does when a character logs in.</summary>
    protected static void LogIn()
    {
        RGBController.StopEffects();
        RGBController.ResetLayerGroups();
    }

    /// <summary>Runs the game loop over every layer, lowest first, with the game as it is now.</summary>
    protected void Tick(int times = 1)
    {
        for (int i = 0; i < times; i++) GameController.ProcessLayers(_layers, Game.Frame);
    }

    /// <summary>The colour of each key after a frame, in the order given.</summary>
    protected Color[] Colors(Board board, IEnumerable<LedId>? keys = null)
    {
        Surface.Update();
        return [.. (keys ?? board.Keys).Select(k => board.Device.Leds.First(l => l.Id == k).Output)];
    }

    /// <summary>The palette entry each key shows after a frame.</summary>
    protected string[] Shown(Board board, IEnumerable<LedId>? keys = null) => [.. Colors(board, keys).Select(Palette.NameOf)];

    /// <summary>True when two colours differ by no more than the rounding of a blend.</summary>
    protected static bool Near(Color a, Color b) =>
        Math.Abs(a.R - b.R) < 0.012 && Math.Abs(a.G - b.G) < 0.012 && Math.Abs(a.B - b.B) < 0.012 && Math.Abs(a.A - b.A) < 0.012;

    /// <summary>Every key shows this palette entry, give or take the rounding of a blend.</summary>
    protected void AssertAllNear(Board board, string entry, IEnumerable<LedId>? keys = null)
    {
        var expected = TestPalette.Rgb(Palette.Entry(entry));
        var colors = Colors(board, keys);
        Assert.True(colors.All(c => Near(c, expected)), $"Expected {entry} on every key, but the keys show {string.Join(" ", colors.Select(Palette.NameOf))}");
    }

    /// <summary>A bar with its first keys lit.</summary>
    protected static string[] Filled(int lit, int keys, string full, string empty) =>
        [.. Enumerable.Range(0, keys).Select(i => i < lit ? full : empty)];

    protected static string[] All(int keys, string name) => Filled(keys, keys, name, name);

    /// <summary>The group of an effect on a layer that sits at this place in the stack.</summary>
    protected static EffectLedGroup? GroupAt(Layer layer, int zIndex) =>
        RGBController.GetLiveLayerGroups().TryGetValue(layer.layerID, out var groups) ? groups.FirstOrDefault(g => g.ZIndex == zIndex) : null;
}
