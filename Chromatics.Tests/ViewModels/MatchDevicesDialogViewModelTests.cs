using Chromatics.Helpers.SavedDevices;
using Chromatics.ViewModels;
using Newtonsoft.Json.Linq;
using RGB.NET.Core;
using System.Runtime.CompilerServices;

namespace Chromatics.Tests.ViewModels;

public class MatchDevicesDialogViewModelTests
{
    private static readonly SeenDevice _naga = new("a", "Naga", "Razer", "Mouse", ["Naga"]);
    private static readonly SeenDevice _viper = new("b", "Viper", "Razer", "Mouse", ["Viper"]);

    private static DeviceQuestion Question(string? name, SeenDevice? suggested = null) =>
        new(new SavedDevice(Guid.NewGuid(), "Mouse", 9, name), [_naga, _viper], suggested);

    private static MatchDevicesDialogViewModel Window(params DeviceQuestion[] questions) => new(questions, _ => { });

    [Fact]
    public void ALikelyMatchIsPreselected()
    {
        var question = Question("Old Naga", _naga);
        var window = Window(question);

        Assert.True(window.CanSave);
        Assert.Equal("a", window.Answers()[question.Saved.Guid]);
    }

    [Fact]
    public void AnUnclearRowMustBeAnsweredBeforeSaving()
    {
        var window = Window(Question(null));
        Assert.Equal("Mouse", window.Rows[0].Label);
        Assert.False(window.CanSave);

        window.Rows[0].Selected = window.Rows[0].Options[^1];

        Assert.True(window.CanSave);
        Assert.False(window.Rows[0].CanLightUp);
        Assert.Empty(window.Answers());
    }

    [Fact]
    public void TheSameDeviceCannotBePickedTwice()
    {
        var window = Window(Question("A", _naga), Question("B", _naga));
        Assert.True(window.HasRepeat);
        Assert.False(window.CanSave);

        window.Rows[1].Selected = window.Rows[1].Options[1];

        Assert.False(window.HasRepeat);
        Assert.True(window.CanSave);
    }

    [Fact]
    public void LightItUpFlashesTheChosenDevice()
    {
        List<string> flashed = [];
        var window = new MatchDevicesDialogViewModel([Question("A", _viper)], flashed.Add);

        window.LightUp(window.Rows[0]);

        Assert.Equal(["b"], flashed);
    }

    private static string LocaleFile([CallerFilePath] string here = "") =>
        Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Chromatics", "locale", "en.json");

    [Fact]
    public void EveryDeviceTypeHasATranslatedName()
    {
        var english = JObject.Parse(File.ReadAllText(LocaleFile()));
        var types = Enum.GetNames<RGBDeviceType>().Concat([OldNames.Art.ToString(), OldNames.Chassis.ToString()]);

        Assert.All(types, type => Assert.True(english.ContainsKey(MatchDevicesDialogViewModel.TypeName(type)), type));
        Assert.Equal("Light panels", MatchDevicesDialogViewModel.TypeName(OldNames.Art.ToString()));
        Assert.Equal("Other device", MatchDevicesDialogViewModel.TypeName("Unknown"));
    }
}
