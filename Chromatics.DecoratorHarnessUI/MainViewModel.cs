using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Avalonia.Threading;
using Chromatics.Core;
using Chromatics.Core.Providers;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Extensions.RGB.NET.Decorators;
using Chromatics.Helpers;
using Chromatics.Layers;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RGB.NET.Core;
using MediaBrush = Avalonia.Media.SolidColorBrush;
using SolidColorBrush = RGB.NET.Rendering.SolidColorBrush;

namespace Chromatics.DecoratorHarnessUI;

public sealed partial class DeviceItem(IRGBDevice device, Action changed) : ObservableObject
{
    public IRGBDevice Device { get; } = device;
    public string Name { get; } = $"{device.DeviceInfo.DeviceName} ({device.DeviceInfo.DeviceType})";

    [ObservableProperty] private bool _isSelected = true;

    partial void OnIsSelectedChanged(bool value) => changed();
}

public sealed record CodeModeItem(string Name, CodeMode Mode);

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private const double UpdatesPerSecond = 20;
    private const int MaxColors = 16;
    private const int EffectLevel = 100, WasdLevel = 10000;

    private static readonly LedId[] _wasd = [LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S, LedId.Keyboard_D];

    // The same options as the app, or the effects look different here.
    private readonly RGBSurface _surface = new(
        new SurfaceOptions { ClearAfterCommit = false, CompositeOverBlack = false }, new ConsoleLoggerFactory());
    private readonly DeviceHost _host;
    private readonly VirtualKeyboard _keyboard = new();

    // One effect per device, like the app.
    private readonly Dictionary<IRGBDevice, (EffectLedGroup Group, RunningEffect Effect)> _running = [];
    private readonly Dictionary<IRGBDevice, EffectLedGroup> _wasdGroups = [];

    private RecipeEditor? _editor;
    private EffectRecipe? _recipe;
    private bool _isLoadingEffect;

    public MainViewModel()
    {
        Colors.CollectionChanged += OnColorsChanged;

        _host = new DeviceHost(_surface, LogitechLayoutFixup.Apply, _ => false);
        _host.Added += _ => Dispatcher.UIThread.Post(ListDevices);
        _host.Returned += _ => Dispatcher.UIThread.Post(ListDevices);
        _host.Lost += _ => Dispatcher.UIThread.Post(ListDevices);
        _host.Removed += _ => Dispatcher.UIThread.Post(ListDevices);

        SelectedEffect = Effects[0];
        _ = StartVirtualKeyboard();
    }

    private async Task StartVirtualKeyboard()
    {
        _keyboard.Plug();
        await _host.AddAsync("Virtual keyboard", () => _keyboard.Provider);
        _surface.StartUpdating(UpdatesPerSecond);
        ListDevices();
    }

    // ── Devices ──────────────────────────────────────────────────────────

    public static ProviderItem[] Providers => HarnessProviders.All;

    public ObservableCollection<DeviceItem> Devices { get; } = [];
    public DevicePicture Picture { get; } = new();

    [ObservableProperty] private ProviderItem? _selectedProvider;
    [ObservableProperty] private string _providerStatus = "";
    [ObservableProperty] private DeviceItem? _picturedDevice;

    public Avalonia.Controls.Window? Owner { get; set; }

    partial void OnPicturedDeviceChanged(DeviceItem? value) => Picture.Show(value?.Device);

    [RelayCommand]
    private async Task LoadProvider()
    {
        if (SelectedProvider is not { } provider) return;

        ProviderStatus = $"Loading {provider.Name}...";
        try
        {
            if (!await HarnessProviders.PrepareAsync(provider, Owner))
            {
                ProviderStatus = "Cancelled.";
                return;
            }

            var result = await _host.AddAsync(provider.Name, () => provider.Create(AppSettings.GetSettings()));
            if (result is null)
            {
                ProviderStatus = $"{provider.Name} did not start. It is not set up in Chromatics yet, or Windows blocked a library it needs.";
                return;
            }

            // The provider keeps searching, so a device can still appear after this.
            var problems = string.Join(" ", result.Problems.Select(p => p.Message).Distinct());
            ProviderStatus = problems.Length > 0 ? $"{provider.Name}: {problems}" : $"{provider.Name} is on.";
            ListDevices();
        }
        catch (Exception ex)
        {
            ProviderStatus = $"{provider.Name}: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task UnloadProvider()
    {
        if (SelectedProvider is not { } provider) return;
        await _host.RemoveAsync(provider.Name);
        ProviderStatus = $"{provider.Name} is off.";
        ListDevices();
    }

    public string PlugText => _keyboard.IsPluggedIn ? "Unplug the virtual keyboard" : "Plug in the virtual keyboard";

    [RelayCommand]
    private void TogglePlug()
    {
        if (_keyboard.IsPluggedIn) _keyboard.Unplug();
        else _keyboard.Plug();
        OnPropertyChanged(nameof(PlugText));
    }

    private void ListDevices()
    {
        var connected = _surface.Devices.Where(d => d.ConnectionState == DeviceConnectionState.Connected).ToList();
        foreach (var gone in Devices.Where(d => !connected.Contains(d.Device)).ToList()) Devices.Remove(gone);
        foreach (var device in connected.Where(d => Devices.All(i => i.Device != d))) Devices.Add(new DeviceItem(device, Sync));

        if (PicturedDevice is null || !Devices.Contains(PicturedDevice)) PicturedDevice = Devices.FirstOrDefault();
        Sync();
    }

    // ── Effect and its settings ──────────────────────────────────────────

    public ObservableCollection<HarnessEffect> Effects { get; } = new(EffectSamples.All());
    public ObservableCollection<SettingViewModel> Settings { get; } = [];

    [ObservableProperty] private HarnessEffect? _selectedEffect;
    [ObservableProperty] private bool _hasGradient;
    [ObservableProperty] private bool _isConical;

    partial void OnSelectedEffectChanged(HarnessEffect? value)
    {
        if (value is null) return;

        _isLoadingEffect = true;
        _editor = new RecipeEditor(value.Recipe, value.Colors.Highlights.Length);
        Settings.Clear();
        foreach (var setting in _editor.Settings) Settings.Add(new SettingViewModel(setting, Changed));
        HasGradient = _editor.HasGradient;
        IsConical = _editor.IsConical;

        BaseColor = value.Colors.Base.ToAvalonia();
        Colors.Clear();
        foreach (var color in value.Colors.Highlights) Colors.Add(new ColorSlot { Color = color.ToAvalonia() });
        _isLoadingEffect = false;

        Changed();
    }

    partial void OnIsConicalChanged(bool value)
    {
        if (_editor is not null) _editor.IsConical = value;
        Changed();
    }

    private void Changed()
    {
        if (_isLoadingEffect || _editor is null) return;

        _recipe = _editor.Build(Colors.Count);
        WriteCode();
        if (LiveUpdate && IsRunning) Restart();
    }

    [RelayCommand]
    private void SavePreset()
    {
        if (SelectedEffect is not { } effect || _recipe is null) return;

        var name = effect.Kind == EffectKind.Saved ? effect.Name[..effect.Name.LastIndexOf(" #", StringComparison.Ordinal)] : effect.Name;
        var number = Effects.Count(e => e.Kind == EffectKind.Saved) + 1;
        var saved = new HarnessEffect($"{name} #{number}", EffectKind.Saved, CurrentColors(), _recipe) { Places = effect.Places };
        Effects.Add(saved);
        SelectedEffect = saved;
    }

    // ── Colours ──────────────────────────────────────────────────────────

    public ObservableCollection<ColorSlot> Colors { get; } = [];

    [ObservableProperty] private AvColor _baseColor;

    public MediaBrush BaseColorBrush => new(BaseColor);
    public bool CanAddColor => Colors.Count < MaxColors;
    public bool CanRemoveColor => Colors.Count > 1;

    private EffectColors CurrentColors() => new(BaseColor.ToRgbNet(), [.. Colors.Select(c => c.Color.ToRgbNet())]);

    partial void OnBaseColorChanged(AvColor value)
    {
        OnPropertyChanged(nameof(BaseColorBrush));
        Changed();
    }

    [RelayCommand]
    private void AddColor()
    {
        if (CanAddColor) Colors.Add(new ColorSlot { Color = AvColors.White });
    }

    [RelayCommand]
    private void RemoveColor(ColorSlot? slot)
    {
        if (slot is not null && CanRemoveColor) Colors.Remove(slot);
    }

    private void OnColorsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (ColorSlot slot in e.NewItems ?? Array.Empty<ColorSlot>())
            slot.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(ColorSlot.Color)) Changed(); };
        for (var i = 0; i < Colors.Count; i++) Colors[i].Index = i + 1;

        OnPropertyChanged(nameof(CanAddColor));
        OnPropertyChanged(nameof(CanRemoveColor));
        Changed();
    }

    // ── Running ──────────────────────────────────────────────────────────

    [ObservableProperty] private bool _isRunning;
    [ObservableProperty] private string _runningStatus = "Stopped";
    [ObservableProperty] private bool _liveUpdate = true;
    [ObservableProperty] private bool _sameRandomness;

    partial void OnSameRandomnessChanged(bool value)
    {
        EffectRandom.Seed = value ? 1 : null;
        if (IsRunning) Restart();
    }

    [RelayCommand]
    private void Start()
    {
        IsRunning = true;
        Sync();
    }

    [RelayCommand]
    private void Stop()
    {
        IsRunning = false;
        Sync();
        RunningStatus = "Stopped";
    }

    [RelayCommand]
    private void Restart()
    {
        StopAll();
        Start();
    }

    // Makes what runs match the devices that are connected and ticked.
    private void Sync()
    {
        var wanted = IsRunning ? Devices.Where(d => d.IsSelected && d.Device.Leds.Any()).Select(d => d.Device).ToHashSet() : [];
        foreach (var device in _running.Keys.Except(wanted).ToList()) StopOn(device, paintBlack: true);

        foreach (var device in wanted.Except(_running.Keys).ToList())
        {
            var group = new EffectLedGroup(_surface, device.Leds) { ZIndex = EffectLevel };
            try
            {
                _running[device] = (group, _recipe!.Start(group, _surface, CurrentColors()));
            }
            catch (Exception ex)
            {
                group.Detach();
                IsRunning = false;
                StopAll();
                RunningStatus = $"Error: {ex.Message}";
                return;
            }
        }

        if (IsRunning) RunningStatus = $"Running {SelectedEffect?.Name} on {_running.Count} device(s)";
        SyncWasd();
    }

    private void StopAll()
    {
        foreach (var device in _running.Keys.ToList()) StopOn(device, paintBlack: false);
    }

    private void StopOn(IRGBDevice device, bool paintBlack)
    {
        if (!_running.Remove(device, out var running)) return;
        running.Effect.Stop();
        running.Group.Detach();
        if (paintBlack) PaintBlack(device.Leds);
    }

    // The surface keeps the last colour of a light that nothing paints any more.
    private void PaintBlack(IEnumerable<Led> leds)
    {
        var group = new EffectLedGroup(_surface, leds) { ZIndex = EffectLevel, Brush = new SolidColorBrush(Rgb.Of(0, 0, 0)) };
        _surface.Update();
        group.Detach();
    }

    // ── WASD highlight ───────────────────────────────────────────────────

    [ObservableProperty] private bool _showWasd;
    [ObservableProperty] private AvColor _wasdColor = AvColors.Yellow;

    public MediaBrush WasdColorBrush => new(WasdColor);

    partial void OnShowWasdChanged(bool value) => SyncWasd();

    partial void OnWasdColorChanged(AvColor value)
    {
        OnPropertyChanged(nameof(WasdColorBrush));
        SyncWasd();
    }

    private void SyncWasd()
    {
        foreach (var (device, group) in _wasdGroups)
        {
            group.Detach();
            if (!_running.ContainsKey(device)) PaintBlack(group.Leds);
        }
        _wasdGroups.Clear();
        if (!ShowWasd) return;

        foreach (var device in Devices.Select(d => d.Device).Where(d => d.DeviceInfo.DeviceType == RGBDeviceType.Keyboard))
            _wasdGroups[device] = new EffectLedGroup(_surface, device.Leds.Where(l => _wasd.Contains(l.Id)))
                { ZIndex = WasdLevel, Brush = new SolidColorBrush(WasdColor.ToRgbNet()) };
    }

    // ── Code ─────────────────────────────────────────────────────────────

    public static CodeModeItem[] CodeModes { get; } =
    [
        new("Raid effect", CodeMode.Raid),
        new("Raid effect, one phase", CodeMode.RaidPhase),
        new("Weather", CodeMode.Weather),
    ];

    [ObservableProperty] private CodeModeItem _selectedCodeMode = CodeModes[0];
    [ObservableProperty] private string _code = "";

    public Func<string, Task>? CopyToClipboard { get; set; }

    partial void OnSelectedCodeModeChanged(CodeModeItem value) => WriteCode();

    private void WriteCode()
    {
        if (SelectedEffect is not { } effect || _editor is null) return;

        // The zones of a fight are no weathers, and the other way round.
        var places = (SelectedCodeMode.Mode == CodeMode.Weather) == IsWeather(effect) ? effect.Places : [];
        Code = CatalogCode.Write(SelectedCodeMode.Mode, effect.Name, places, CurrentColors(), _editor);
    }

    private static bool IsWeather(HarnessEffect effect) => EffectCatalog.Weather.Any(w => w.Weathers == effect.Places);

    [RelayCommand]
    private async Task CopyCode()
    {
        if (CopyToClipboard is not null) await CopyToClipboard(Code);
    }

    public void Dispose()
    {
        Stop();
        Picture.Dispose();

        // Before the surface, so smart lights are put back and no thread of a
        // provider keeps the process alive.
        try { _host.CloseAsync(TimeSpan.FromSeconds(10)).Wait(); } catch (AggregateException) { }
        _surface.Dispose();
    }
}
