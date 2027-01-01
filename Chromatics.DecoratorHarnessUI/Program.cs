using Avalonia;

namespace Chromatics.DecoratorHarnessUI;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        HarnessProviders.UseCopyOfSettings();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
