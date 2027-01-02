using Chromatics.Extensions.RGB.NET.Devices.Yeelight.Protocol;
using RGB.NET.Core;
using System.Threading.Tasks;

namespace Chromatics.Extensions.RGB.NET.Devices.Yeelight
{
    public class YeelightDevice(DeviceId id, YeelightDeviceInfo info, YeelightUpdateQueue updateQueue, YeelightClientDefinition def, YeelightConnection connection)
        : OwnDevice<YeelightDeviceInfo>(id, info, updateQueue, connection)
    {
        /// <summary>The LED of the second light in a bulb that has two.</summary>
        public const LedId BackgroundLight = LedId.Custom2;

        /// <summary>How long this light waits between two frames. Null for as long as the others.</summary>
        public void SetPace(System.TimeSpan? interval) => MinUpdateInterval = interval;

        public override Task RestoreAsync() => updateQueue.RestoreAsync();

        public override Task WakeAsync() => updateQueue.SwitchOnAsync();

        // Strips get one LED as well. Yeelight cannot address their zones over
        // the LAN, and several LEDs would promise control nobody has.
        protected override void InitializeLeds(LedCollection.Builder leds)
        {
            leds.Add(LedId.Custom1, new Point(0, 0), new Size(80)).Shape = Shape.Circle;
            if (def.HasBackgroundLight) leds.Add(BackgroundLight, new Point(100, 0), new Size(80)).Shape = Shape.Circle;
        }
    }
}
