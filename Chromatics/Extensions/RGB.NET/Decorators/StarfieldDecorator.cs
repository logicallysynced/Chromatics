using RGB.NET.Core;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Extensions.RGB.NET.Decorators
{
    public class StarfieldDecorator : AbstractUpdateAwareDecorator, ILedGroupDecorator
    {
        private readonly ListLedGroup ledGroup;
        private readonly Random random = EffectRandom.Create();
        private readonly int numberOfLeds;
        private readonly double interval;
        private readonly double fadeSpeed;
        private readonly Color[] colors;
        private readonly Color baseColor;
        private ConcurrentDictionary<Led, Color> fadingInLeds;
        private ConcurrentDictionary<Led, Color> fadingOutLeds;
        private Dictionary<Led, float> currentBrightness;
        private Dictionary<Led, Color> currentColors;
        private Dictionary<Led, double> startTimes;
        private double Timing;
        private double startDelay;
        private double updateCounter = 0;
        // Serialises Update across concurrent surface.Updating ticks. Each
        // RGB.NET provider runs its own update trigger on its own thread and
        // all of them invoke RGBSurface.OnUpdating, which fires this
        // decorator's Update on whichever thread raised the event. The
        // currentBrightness/currentColors/startTimes dictionaries are regular
        // Dictionary<,> (not concurrent), so two threads racing a rehash
        // throws KeyNotFoundException on the indexer mid-Update even though
        // the key was just added. A lock-based serialiser is cheaper than
        // swapping every dict to ConcurrentDictionary and covers the whole
        // critical section in one place.
        private readonly Lock _updateLock = new();

        public StarfieldDecorator(ListLedGroup _ledGroup, int numberOfLeds, double interval, double fadeSpeed, Color[] colors, RGBSurface surface, bool updateIfDisabled = false, Color baseColor = default(Color)) : base(surface, updateIfDisabled)
        {
            this.ledGroup = _ledGroup;
            // Floor numberOfLeds to 1 when the ledgroup has any LEDs at all.
            // Most callers compute `count / 4`, which rounds down to 0 on
            // 1–3 LED devices (Hue bulbs, DualShock 4 lightbar, single-LED
            // accessories). With 0 stars, no LED ever enters fadingInLeds /
            // fadingOutLeds, so the device shows nothing — the animation
            // appears completely missing on small devices. Clamping to 1
            // ensures the single LED becomes the "star" and cycles through
            // highlight colours, which is the correct visual analogue.
            int requestedLeds = numberOfLeds;
            if (requestedLeds < 1 && _ledGroup != null && _ledGroup.Count() > 0)
                requestedLeds = 1;
            this.numberOfLeds = requestedLeds;
            this.interval = interval;
            this.fadeSpeed = fadeSpeed;
            this.colors = colors;
            this.baseColor = baseColor == default(Color) ? Color.Transparent : baseColor;

            startTimes = new Dictionary<Led, double>();
            fadingInLeds = new ConcurrentDictionary<Led, Color>();
            fadingOutLeds = new ConcurrentDictionary<Led, Color>();
            currentBrightness = new Dictionary<Led, float>();
            currentColors = new Dictionary<Led, Color>();
            Timing = 0;
            startDelay = 0;
        }

        public override void OnAttached(IDecoratable decoratable)
        {
            base.OnAttached(decoratable);

            ledGroup.Detach();
        }

        public override void OnDetached(IDecoratable decoratable)
        {
            base.OnDetached(decoratable);

            currentBrightness.Clear();
            fadingInLeds.Clear();
            fadingOutLeds.Clear();
            currentColors.Clear();
            startTimes.Clear();
            Timing = 0;
            startDelay = 0;

            currentBrightness = null;
            fadingInLeds = null;
            fadingOutLeds = null;
            currentColors = null;
            startTimes = null;
        }

        protected override void Update(double deltaTime)
        {
            // Skip rather than queue if another tick is already in flight.
            // Queueing would let provider trigger threads pile up behind a
            // slow tick; skipping is fine because animation state is purely
            // visual and the next tick catches up.
            if (!_updateLock.TryEnter()) return;
            try
            {
                if (ledGroup == null || fadingInLeds == null || fadingOutLeds == null) return;

                // increment the Timing variable
                Timing += deltaTime;

                var minBrightness = 0;
                var maxBrightness = 1;

                if (Timing >= startDelay)
                {

                    //var availableLeds = ledGroup.PublicGroupLeds.Except(fadingInLeds.Keys).Except(fadingOutLeds.Keys);
                    var availableLeds = ledGroup.Where(led => !fadingInLeds.ContainsKey(led) && !fadingOutLeds.ContainsKey(led));

                    var availableList = availableLeds.ToList();
                    ShuffleLeds(availableList);
                    var selectedLeds = availableList.Take(numberOfLeds);

                    foreach (var led in selectedLeds)
                    {
                    
                        fadingInLeds.TryAdd(led, baseColor);
                        
                        var colorIndex = random.Next(colors.Length);

                        if (!currentColors.ContainsKey(led))
                            currentColors.Add(led, colors[colorIndex]);

                        // Add the start time for the LED to the dictionary
                        if (!startTimes.ContainsKey(led))
                        {
                            var rng = Timing + GetRandomStartTime();
                            startTimes.Add(led, rng);
                        }
                        
                    }

                    // Update startDelay to be a few milliseconds earlier than the current interval
                    startDelay = Timing + (((fadeSpeed * 2) - 150) / 1000);
                }

                foreach (var led in fadingInLeds)
                {
                    // check if the current Timing has surpassed the startTime for the LED
                    if (Timing >= startTimes[led.Key])
                    {
                        // check if the current brightness of the LED is already stored in the dictionary
                        if (!currentBrightness.ContainsKey(led.Key))
                        {
                            // if not, add the current brightness of the LED to the dictionary
                            currentBrightness.Add(led.Key, minBrightness);
                        }

                        // increment the current brightness of the LED
                        currentBrightness[led.Key] += (float)(deltaTime * (maxBrightness - minBrightness) / (fadeSpeed / 1000));

                        // check if the current brightness of the LED has reached the max brightness
                        if (currentBrightness[led.Key] >= maxBrightness)
                        {
                            // if it has, add the LED to the list of fading out LEDs
                            fadingOutLeds.TryAdd(led.Key, currentColors[led.Key]);

                            // remove the LED from the list of fading in LEDs
                            fadingInLeds.TryRemove(led);
                        }
                        else
                        {
                            // if not, choose a random color from the passed in color array
                                        
                            var lerpAmount = Map(currentBrightness[led.Key], minBrightness, maxBrightness, 0, 1);
                            var color = Lerp(baseColor, currentColors[led.Key], lerpAmount);
                            fadingInLeds[led.Key] = color;
                        }
                    }
                }

                // iterate through the list of fading out LEDs
                foreach (var led in fadingOutLeds)
                {
                    // check if the current brightness of the LED is already stored in the dictionary
                    if (!currentBrightness.ContainsKey(led.Key))
                    {
                        // if not, add the current brightness of the LED to the dictionary
                        currentBrightness.Add(led.Key, maxBrightness);
                    }

                    // decrement the current brightness of the LED
                    currentBrightness[led.Key] -= (float)(deltaTime * (maxBrightness - minBrightness) / (fadeSpeed / 1000));

                    // check if the current brightness of the LED has reached the min brightness
                    if (currentBrightness[led.Key] <= minBrightness)
                    {
                        // if it has, remove the LED from the list of fading out LEDs
                        fadingOutLeds.TryRemove(led);
                        currentBrightness.Remove(led.Key);
                        currentColors.Remove(led.Key);
                        startTimes.Remove(led.Key);

                        if (fadingInLeds.ContainsKey(led.Key))
                            fadingInLeds.TryRemove(led);
                    }
                    else
                    {
                        // if not, set the LED's color to the base color with the current brightness
                        var lerpAmount = Map(currentBrightness[led.Key], minBrightness, maxBrightness, 0, 1);
                        var color = Lerp(baseColor, currentColors[led.Key], lerpAmount);
                        fadingOutLeds[led.Key] = color;

                    }
                }


                foreach (var led in ledGroup)
                {
                    if (fadingInLeds != null && fadingInLeds.ContainsKey(led))
                    {
                        led.Color = fadingInLeds[led];
                    }
                    else if (fadingOutLeds != null && fadingOutLeds.ContainsKey(led))
                    {
                        led.Color = fadingOutLeds[led];
                    } 
                    else
                    {
                        led.Color = baseColor;
                    }

                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Exception: {ex.Message}");
            }
            finally
            {
                _updateLock.Exit();
            }
        }

        private void ShuffleLeds(List<Led> list)
        {
            for (var i = list.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        private double GetRandomStartTime()
        {
            return random.NextDouble() * (interval * 0.1);
        }

        private float Map(float value, float fromMin, float fromMax, float toMin, float toMax)
        {
            return (value - fromMin) * (toMax - toMin) / (fromMax - fromMin) + toMin;
        }

        private static Color Lerp(Color start, Color end, float amount)
        {
            float r = start.R + (end.R - start.R) * amount;
            float g = start.G + (end.G - start.G) * amount;
            float b = start.B + (end.B - start.B) * amount;

            return new Color((int)(r * 255), (int)(g * 255), (int)(b * 255));
        }

        private void WaitForInterval(double deltaTime)
        {
            updateCounter += deltaTime;

            if (updateCounter >= (interval / 1000))
            {
                updateCounter = 0;
                
                
            }
        }

        private bool ShouldUpdate(double deltaTime)
        {
            updateCounter += deltaTime;
            if (updateCounter >= interval / 1000)
            {
                return true;
            }
            return false;
        }

        private void ResetUpdateCounter()
        {
            updateCounter = 0;
        }
    }
}
