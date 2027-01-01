using CommunityToolkit.Mvvm.ComponentModel;

namespace Chromatics.DecoratorHarnessUI;

public partial class ColorSlot : ObservableObject
{
    [ObservableProperty] private AvColor _color;
    [ObservableProperty] private int _index;

    public Avalonia.Media.SolidColorBrush Brush => new(Color);
    public string Label => $"Color {Index}";

    partial void OnColorChanged(AvColor value) => OnPropertyChanged(nameof(Brush));
    partial void OnIndexChanged(int value) => OnPropertyChanged(nameof(Label));
}

/// <summary>Between RGB.NET's colours and Avalonia's.</summary>
public static class ColorConversion
{
    public static AvColor ToAvalonia(this RGB.NET.Core.Color color) => AvColor.FromRgb(Channel(color.R), Channel(color.G), Channel(color.B));

    public static RGB.NET.Core.Color ToRgbNet(this AvColor color) => RGB.NET.Core.Color.FromRgb(color.R, color.G, color.B);

    private static byte Channel(float value) => (byte)Math.Clamp(Math.Round(value * 255), 0, 255);
}
