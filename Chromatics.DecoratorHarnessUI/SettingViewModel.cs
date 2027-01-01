using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RGB.NET.Core;

namespace Chromatics.DecoratorHarnessUI;

/// <summary>The editor of one effect setting: a number, a switch or a list.</summary>
public sealed partial class SettingViewModel : ObservableObject
{
    private sealed record Range(string Label, double Min, double Max, double Step = 1);

    private sealed record Shortcut(string Text, double Factor);

    // By parameter name, which means the same in every decorator.
    private static readonly Dictionary<string, Range> _ranges = new()
    {
        ["bpm"] = new("BPM", 1, 999),
        ["beatsPerCycle"] = new("Beats per cycle", 0.05, 32, 0.25),
        ["degrees"] = new("Degrees per second", 1, 9999, 10),
        ["numberOfLeds"] = new("Number of LEDs", 1, 200),
        ["interval"] = new("Interval", 0.05, 60000),
        ["fadeSpeed"] = new("Fade speed (ms)", 0, 10000, 10),
        ["densityMultiplier"] = new("Density", 0.1, 10, 0.1),
        ["waveSpeed"] = new("Wave speed", 0.1, 20, 0.5),
        ["waveFrequency"] = new("Wave frequency", 0.1, 10, 0.1),
        ["fadeTime"] = new("Fade time (0-1)", 0, 1, 0.01),
        ["fadeBetween"] = new("Fade between (0-1)", 0, 1, 0.05),
        ["groupSize"] = new("Group size", 1, 20),
        ["numberOfBlocks"] = new("Blocks", 1, 50),
        ["blockSize"] = new("Block size", 1, 10),
        ["fallSpeed"] = new("Fall speed", 0.1, 50, 0.5),
        ["stepspeed"] = new("Step speed (ms)", 1, 100),
        ["intensity"] = new("Intensity", 0.1, 5, 0.1),
        ["flickerSpeed"] = new("Flicker speed", 0.1, 30, 0.5),
        ["flickerOpacity"] = new("Flicker opacity (0-1)", 0, 1, 0.05),
        ["width"] = new("Beam width", 0.3, 5, 0.1),
        ["beamWidth"] = new("Beam width", 0.3, 5, 0.1),
        ["simultaneousBeams"] = new("Simultaneous beams", 1, 20),
        ["pulseSpeed"] = new("Pulse speed", 0.5, 50, 0.5),
        ["pulseRadius"] = new("Pulse radius", 2, 30, 0.5),
        ["pulseInterval"] = new("Time between pulses (s)", 0.05, 10, 0.05),
        ["spawnInterval"] = new("Time between spawns (s)", 0.05, 10, 0.05),
        ["fadeWidth"] = new("Fade width", 0.3, 6, 0.1),
        ["ringWidth"] = new("Ring width", 0.3, 6, 0.1),
        ["tailLength"] = new("Tail length", 1, 20, 0.5),
        ["accentEvery"] = new("Accent every (beats)", 1, 16),
        ["decay"] = new("Decay (0-1)", 0, 1, 0.05),
        ["wedgeDegrees"] = new("Wedge (degrees)", 5, 180, 5),
        ["fanCount"] = new("Fans", 1, 12),
        ["twist"] = new("Twist", -2, 2, 0.1),
        ["opacity"] = new("Opacity (0-1)", 0, 1, 0.05),
        ["flakeCount"] = new("Flakes", 1, 200),
        ["particleCount"] = new("Particles", 1, 200),
        ["particlesPerBeat"] = new("Particles per beat", 1, 50),
        ["speed"] = new("Speed", 0.1, 999),
        ["Attack"] = new("Attack (s)", 0, 5, 0.05),
        ["Decay"] = new("Decay (s)", 0, 5, 0.05),
        ["Sustain"] = new("Sustain (s)", 0, 5, 0.05),
        ["Release"] = new("Release (s)", 0, 5, 0.05),
        ["Repetitions"] = new("Repetitions (0 is endless)", 0, 100),
    };

    private static readonly Dictionary<string, Shortcut[]> _shortcuts = new()
    {
        // Multiplies the tempo.
        ["bpm"] = [new("/8", 1 / 8.0), new("/4", 1 / 4.0), new("/2", 1 / 2.0), new("x2", 2), new("x4", 4), new("x8", 8)],
        // The length of a cycle. Twice as fast is half a beat.
        ["beatsPerCycle"] = [new("/8", 8), new("/4", 4), new("/2", 2), new("Sync", 1), new("x2", 0.5), new("x4", 0.25), new("x8", 0.125)],
    };

    private static readonly LedId[] _startKeys =
    [
        LedId.Keyboard_J, LedId.Keyboard_Enter, LedId.Keyboard_Space, LedId.Keyboard_Escape, LedId.Keyboard_W, LedId.Keyboard_A, LedId.Keyboard_S,
        LedId.Keyboard_D, LedId.Keyboard_G, LedId.Keyboard_H, LedId.Keyboard_NumLock, LedId.Keyboard_Backspace,
    ];

    private readonly RecipeSetting _setting;
    private readonly Action _changed;
    private readonly Range _range;

    public SettingViewModel(RecipeSetting setting, Action changed)
    {
        _setting = setting;
        _changed = changed;
        _range = _ranges.GetValueOrDefault(setting.Name) ?? new(setting.Name, 0, 100000);
        Options = !setting.Type.IsEnum ? [] : setting.Type == typeof(LedId) ? [.. _startKeys.Cast<object>()] : [.. Enum.GetValues(setting.Type).Cast<object>()];
        Shortcuts = [.. _shortcuts.GetValueOrDefault(setting.Name, []).Select(s => s.Text)];
    }

    /// <summary>Whether the setting has a label and limits of its own.</summary>
    public static bool IsKnown(RecipeSetting setting) => setting.Type.IsEnum || setting.Type == typeof(bool) || _ranges.ContainsKey(setting.Name);

    public string Label => _setting.Type == typeof(bool) || _setting.Type.IsEnum
        ? string.Concat(_setting.Name.Select((c, i) => i == 0 ? char.ToUpperInvariant(c).ToString() : char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : c.ToString()))
        : _range.Label;

    public bool HasRule => _setting.Rule is not null;
    public string RuleText => $"Use {_setting.Rule}";

    public bool IsNumber => !IsSwitch && !IsList;
    public bool IsSwitch => _setting.Type == typeof(bool);
    public bool IsList => _setting.Type.IsEnum;
    public bool IsEditable => !_setting.FollowsRule;

    public decimal Minimum => (decimal)_range.Min;
    public decimal Maximum => (decimal)_range.Max;
    public decimal Step => (decimal)_range.Step;
    public string Format => _setting.Type == typeof(int) ? "0" : "0.###";

    public object[] Options { get; }
    public string[] Shortcuts { get; }

    public bool FollowsRule
    {
        get => _setting.FollowsRule;
        set
        {
            if (value == FollowsRule) return;
            if (value) _setting.FollowRule();
            else _setting.Value = _setting.Type == typeof(bool) ? false : ToNumber(16);
            RaiseAll();
        }
    }

    public decimal? Number
    {
        get => IsNumber && _setting.Value is { } value ? Convert.ToDecimal(value) : null;
        // A cleared box gives null while the user types.
        set { if (value is { } number && number != Number) Set(ToNumber((double)number)); }
    }

    public bool Switch
    {
        get => _setting.Value is true;
        set { if (value != Switch) Set(value); }
    }

    public object? Option
    {
        get => IsList ? _setting.Value : null;
        set { if (value is not null && !value.Equals(Option)) Set(value); }
    }

    [RelayCommand]
    private void Apply(string shortcut)
    {
        var factor = _shortcuts[_setting.Name].Single(s => s.Text == shortcut).Factor;
        Set(ToNumber(_setting.Name == "bpm" ? factor * Convert.ToDouble(_setting.Value) : factor));
    }

    private object ToNumber(double value) =>
        Convert.ChangeType(_setting.Type == typeof(int) ? Math.Round(Math.Clamp(value, _range.Min, _range.Max)) : Math.Clamp(value, _range.Min, _range.Max), _setting.Type);

    private void Set(object value)
    {
        _setting.Value = value;
        RaiseAll();
    }

    private void RaiseAll()
    {
        OnPropertyChanged(string.Empty);
        _changed();
    }
}
