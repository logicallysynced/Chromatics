using Chromatics.Localization;
using RGB.NET.Core;
using RGB.NET.Devices.Razer;
using System.Collections.Generic;
using System.Linq;

namespace Chromatics.ViewModels.Mapping
{
    // Razer paints every mouse through one grid of 63 places and never says which
    // of them have a light. Its SDK header names only 22 (RZLED2), which RGB.NET
    // numbers 1 to 22. The rest are gaps, so the Mappings tab leaves them out.
    public static class RazerMouseLights
    {
        private static readonly (LedId Light, string Text, int Number)[] _all =
        [
            (LedId.Mouse4, "Scroll wheel", 0), (LedId.Mouse9, "Backlight", 0), (LedId.Mouse16, "Logo", 0),
            .. Row("Left {0}", LedId.Mouse1, LedId.Mouse3, LedId.Mouse6, LedId.Mouse8, LedId.Mouse11, LedId.Mouse13, LedId.Mouse15),
            .. Row("Right {0}", LedId.Mouse2, LedId.Mouse5, LedId.Mouse7, LedId.Mouse10, LedId.Mouse12, LedId.Mouse14, LedId.Mouse17),
            .. Row("Bottom {0}", LedId.Mouse18, LedId.Mouse19, LedId.Mouse20, LedId.Mouse21, LedId.Mouse22),
        ];

        // Only mice somebody has checked. Any other mouse gets all 22.
        private static readonly Dictionary<string, (LedId Light, string Text, int Number)[]> _byModel = new()
        {
            ["Naga V2 Pro"] = [(LedId.Mouse16, "Logo", 0), (LedId.Mouse9, "Keypad", 0)],
        };

        public static bool IsRazerMouse(IRGBDevice device) => device.DeviceInfo is RazerRGBDeviceInfo { EndpointType: RazerEndpointType.Mouse };

        public static IReadOnlyDictionary<LedId, string> Names(string model) =>
            _byModel.GetValueOrDefault(model ?? "", _all).ToDictionary(l => l.Light, l => string.Format(LocalizationService.Instance[l.Text], l.Number));

        private static IEnumerable<(LedId, string, int)> Row(string text, params LedId[] lights) => lights.Select((light, i) => (light, text, i + 1));
    }
}
