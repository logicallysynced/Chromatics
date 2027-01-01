using System.Collections.ObjectModel;
using Avalonia.Threading;
using Chromatics.Enums;
using Chromatics.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using RGB.NET.Core;
using MediaBrush = Avalonia.Media.SolidColorBrush;

namespace Chromatics.DecoratorHarnessUI;

public sealed record LightTile(Led Led, double X, double Y, double Width, double Height, string Label, MediaBrush Brush, MediaBrush LabelBrush)
{
    public double LabelSize => Label.Length > 1 ? 9 : 13;
    public string Name => Led.Id.ToString();
}

/// <summary>Draws the lights of one device with the colours it is showing.</summary>
public sealed partial class DevicePicture : ObservableObject, IDisposable
{
    private const double MaxWidth = 860, MaxHeight = 232;

    private static readonly Dictionary<LedId, string> _labels = KeyLocalization.GetLocalizedKeys(KeyboardLocalization.qwerty)
        .GroupBy(k => k.LedType).ToDictionary(k => k.Key, k => k.First().visualName ?? "");
    private static readonly AvColor _darkLabel = AvColor.FromRgb(20, 20, 20), _lightLabel = AvColor.FromRgb(170, 170, 175);

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };

    public DevicePicture()
    {
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    public ObservableCollection<LightTile> Tiles { get; } = [];

    [ObservableProperty] private double _width = MaxWidth;

    public void Show(IRGBDevice? device)
    {
        Tiles.Clear();
        if (device?.Leds is not { } leds || !leds.Any()) return;

        double left = leds.Min(l => l.Boundary.Location.X), top = leds.Min(l => l.Boundary.Location.Y);
        double width = leds.Max(l => l.Boundary.Location.X + l.Boundary.Size.Width) - left;
        double height = leds.Max(l => l.Boundary.Location.Y + l.Boundary.Size.Height) - top;
        double scale = Math.Min(MaxWidth / Math.Max(1, width), MaxHeight / Math.Max(1, height));
        Width = width * scale;

        foreach (var led in leds)
        {
            var area = led.Boundary;
            Tiles.Add(new LightTile(led, (area.Location.X - left) * scale, (area.Location.Y - top) * scale,
                Math.Max(2, area.Size.Width * scale - 3), Math.Max(2, area.Size.Height * scale - 3),
                _labels.GetValueOrDefault(led.Id, ""), new MediaBrush(), new MediaBrush()));
        }
    }

    private void Refresh()
    {
        foreach (var tile in Tiles)
        {
            var color = tile.Led.Output.ToAvalonia();
            tile.Brush.Color = color;
            tile.LabelBrush.Color = 0.3 * color.R + 0.59 * color.G + 0.11 * color.B > 110 ? _darkLabel : _lightLabel;
        }
    }

    public void Dispose() => _timer.Stop();
}
