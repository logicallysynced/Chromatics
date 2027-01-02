using Chromatics.Enums;
using Chromatics.Layers;
using Chromatics.Localization;
using Chromatics.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Chromatics.ViewModels.Mapping
{
    // Holds precomputed canvas geometry for one device's keys. Keyboards are
    // placed row by row: margin_left and margin_top are extra space before a key
    // or above a row, and line_break ends a row. Position is absolute so views
    // just bind X/Y onto a Canvas.
    public sealed partial class VirtualDeviceViewModel : ObservableObject
    {
        // A letter key is 30 wide plus the padding, so 35 is one key unit.
        private const double RowHeightCap = 35;
        private const double CellPad = 5;
        private const double DefaultMarginLeft = 7;

        // Non-keyboard sizing. Wider keycaps so labels like "Mouse1" fit,
        // and we wrap rows at NonKbColumnCap to prevent tall strips (e.g.
        // strip devices with 60+ LEDs) running horizontally off-screen.
        private const double NonKbKeyWidth = 64;
        private const double NonKbKeyHeight = 38;
        private const double NonKbGap = 8;
        private const int NonKbColumnCap = 10;

        // Minimum canvas size for non-keyboard devices. The grid-computed
        // bounding box hugs the default key layout tightly, which gave users
        // almost no room to drag keys around. Pad the canvas to a generous
        // drawing area so arbitrary shapes (rings, crosses, L-shapes) are
        // possible without keys falling off the right edge.
        private const double NonKbMinCanvasWidth = 960;
        private const double NonKbMinCanvasHeight = 520;

        public Guid DeviceId { get; }
        public string DeviceName { get; }
        public RGBDeviceType DeviceType { get; }
        public ObservableCollection<KeycapViewModel> Keycaps { get; }

        [ObservableProperty] private double _width;
        [ObservableProperty] private double _height;

        // True only for non-keyboard devices whose keys can be dragged by the
        // user. Flipped by MappingViewModel when the lock toggle changes.
        [ObservableProperty] private bool _isDraggable;

        // Per-device brightness 0..100. Composes with the global brightness
        // slider; global remains the master cap. Persisted in layers.chromatics4.
        private int _brightness = 100;
        public int Brightness
        {
            get => _brightness;
            set
            {
                if (value < 0) value = 0;
                else if (value > 100) value = 100;
                if (SetProperty(ref _brightness, value))
                {
                    OnPropertyChanged(nameof(BrightnessLabel));
                    OnPropertyChanged(nameof(IsBrightnessReduced));
                    MappingLayers.SetDeviceBrightness(DeviceId, value);
                }
            }
        }

        public string BrightnessLabel => $"{_brightness}%";
        public bool IsBrightnessReduced => _brightness < 100;

        public void ResetBrightness() => Brightness = 100;

        public bool SupportsDragReposition => DeviceType != RGBDeviceType.Keyboard;

        // While this is on, a click blinks the real light instead of picking or
        // dragging the key.
        [ObservableProperty] private bool _isIdentifying;
        [ObservableProperty] private string _identifyMessage;

        // Off for a device that is unplugged or turned off in the Mappings tab.
        [ObservableProperty] private bool _canIdentify = true;

        private Func<LedId?, bool> _blinkCallback;
        private LedId? _identified;

        // Takes null to stop, and returns false when the device has no such light.
        public void SetBlinkCallback(Func<LedId?, bool> callback) => _blinkCallback = callback;

        partial void OnIsIdentifyingChanged(bool value)
        {
            Blink(null);
        }

        partial void OnCanIdentifyChanged(bool value)
        {
            if (!value) IsIdentifying = false;
        }

        private void Blink(LedId? led)
        {
            _identified = led;
            bool isBlinking = _blinkCallback?.Invoke(led) ?? false;
            foreach (var keycap in Keycaps) keycap.IsBlinking = isBlinking && keycap.LedType == led;
            if (led == null)
            {
                IdentifyMessage = LocalizationService.Instance["Identify is on. Click a key to blink its light on your device."];
                return;
            }

            var label = Keycaps.First(k => k.LedType == led).Label.Replace("\r\n", " ");
            IdentifyMessage = string.Format(LocalizationService.Instance[isBlinking
                ? "{0} is blinking on your device. Click it again to stop it, or click another key."
                : "Your device has no light for {0}. Click another key."], label);
        }

        private Action<LedId> _pickKeyCallback;

        public void SetPickKeyCallback(Action<LedId> callback) => _pickKeyCallback = callback;
        public void InvokePickKey(LedId ledId)
        {
            if (IsIdentifying) Blink(ledId == _identified ? null : ledId);
            else _pickKeyCallback?.Invoke(ledId);
        }

        // Restores every keycap to its grid-computed default position, clears
        // the persisted overrides for this device, and saves. Called from the
        // view after the user has confirmed via dialog.
        public void ResetOverrides()
        {
            foreach (var keycap in Keycaps)
            {
                keycap.X = keycap.DefaultX;
                keycap.Y = keycap.DefaultY;
            }
            MappingLayers.ClearDeviceLayoutOverrides(DeviceId);
            System.Threading.Tasks.Task.Run(() => MappingLayers.SaveMappings());
        }

        public VirtualDeviceViewModel(Guid deviceId, string deviceName, RGBDeviceType deviceType,
                                      ObservableCollection<KeycapViewModel> keycaps,
                                      double width, double height)
        {
            DeviceId = deviceId;
            DeviceName = deviceName;
            DeviceType = deviceType;
            Keycaps = keycaps;
            _width = width;
            _height = height;
            _brightness = MappingLayers.GetDeviceBrightness(deviceId);
        }

        // Keyboards: always render the full printed layout. The old Uc_VirtualKeyboard
        // had a broken Where(...) guard that never filtered, so the UI showed every
        // localized key regardless of which LEDs RGB.NET actually exposed. We match
        // that intentionally — "preserve keyboard shape" trumps LED-subset accuracy.
        public static VirtualDeviceViewModel BuildForKeyboard(Guid deviceId, string deviceName,
                                                              KeyboardLocalization layout,
                                                              ISet<LedId> availableLeds = null,
                                                              bool iso = false)
        {
            bool hashIsBackslash = availableLeds != null && !availableLeds.Contains(LedId.Keyboard_NonUsTilde)
                                                         && availableLeds.Contains(LedId.Keyboard_Backslash);
            var keys = iso
                ? KeyLocalization.GetIsoKeys(layout, hashIsBackslash ? LedId.Keyboard_Backslash : LedId.Keyboard_NonUsTilde)
                : KeyLocalization.GetLocalizedKeys(layout);
            return Build(deviceId, deviceName, RGBDeviceType.Keyboard, keys, availableLeds: null);
        }

        public static VirtualDeviceViewModel BuildFromKeys(Guid deviceId, string deviceName,
                                                           RGBDeviceType deviceType,
                                                           IEnumerable<KeyboardKey> keys,
                                                           ISet<LedId> availableLeds = null,
                                                           IReadOnlyDictionary<LedId, Point> lightCentres = null)
        {
            return Build(deviceId, deviceName, deviceType, keys, availableLeds, lightCentres);
        }

        private static VirtualDeviceViewModel Build(Guid deviceId, string deviceName,
                                                    RGBDeviceType deviceType,
                                                    IEnumerable<KeyboardKey> keys,
                                                    ISet<LedId> availableLeds,
                                                    IReadOnlyDictionary<LedId, Point> lightCentres = null)
        {
            var overrides = MappingLayers.GetDeviceLayoutOverrides(deviceId);

            if (deviceType == RGBDeviceType.Keyboard)
                return BuildKeyboardLayout(deviceId, deviceName, deviceType, keys, availableLeds, overrides);

            return BuildNonKeyboardLayout(deviceId, deviceName, deviceType, keys, availableLeds, overrides, lightCentres);
        }

        private static VirtualDeviceViewModel BuildKeyboardLayout(Guid deviceId, string deviceName,
                                                                  RGBDeviceType deviceType,
                                                                  IEnumerable<KeyboardKey> keys,
                                                                  ISet<LedId> availableLeds,
                                                                  IReadOnlyDictionary<LedId, DeviceKeyPosition> overrides)
        {
            var keycaps = new ObservableCollection<KeycapViewModel>();

            double cursorX = 0;
            double cursorY = 0;
            double rowHeight = 0;
            double maxX = 0;
            double maxY = 0;

            foreach (var key in keys)
            {
                if (availableLeds != null && !availableLeds.Contains(key.LedType))
                {
                    if (key.line_break == true)
                    {
                        cursorY += rowHeight;
                        cursorX = 0;
                        rowHeight = 0;
                    }
                    continue;
                }

                if (cursorX == 0)
                    cursorY += key.margin_top ?? 0;

                double marginLeft = key.margin_left ?? DefaultMarginLeft;
                if (marginLeft > DefaultMarginLeft)
                    cursorX += marginLeft;

                double width  = (key.width  ?? 30) + CellPad;
                double height = (key.height ?? 30) + CellPad;

                // Keyboard keys don't support user-drag yet — overrides are
                // honoured only on non-keyboard layouts where they make sense.
                keycaps.Add(new KeycapViewModel(
                    key.visualName ?? string.Empty,
                    key.LedType,
                    cursorX, cursorY,
                    width, height));

                cursorX += width;
                if (cursorX > maxX) maxX = cursorX;
                if (cursorY + height > maxY) maxY = cursorY + height;

                // A key that is two rows tall does not push the next row down.
                rowHeight = Math.Max(rowHeight, Math.Min(height, RowHeightCap));

                if (key.line_break == true)
                {
                    cursorY += rowHeight;
                    cursorX = 0;
                    rowHeight = 0;
                }
            }

            return new VirtualDeviceViewModel(deviceId, deviceName, deviceType, keycaps, maxX, maxY);
        }

        private static VirtualDeviceViewModel BuildNonKeyboardLayout(Guid deviceId, string deviceName,
                                                                     RGBDeviceType deviceType,
                                                                     IEnumerable<KeyboardKey> keys,
                                                                     ISet<LedId> availableLeds,
                                                                     IReadOnlyDictionary<LedId, DeviceKeyPosition> overrides,
                                                                     IReadOnlyDictionary<LedId, Point> lightCentres)
        {
            var keycaps = new ObservableCollection<KeycapViewModel>();
            var shown = keys.Where(k => availableLeds == null || availableLeds.Contains(k.LedType)).ToList();

            var defaults = LightPositions.Arrange(lightCentres, NonKbKeyWidth + NonKbGap, NonKbKeyHeight + NonKbGap, NonKbMinCanvasHeight);
            if (defaults == null || shown.Any(k => !defaults.ContainsKey(k.LedType))) defaults = Grid([.. shown.Select(k => k.LedType)]);

            foreach (var key in shown)
            {
                var (x, y) = defaults[key.LedType];
                keycaps.Add(new KeycapViewModel(key.visualName ?? key.LedType.ToString(), key.LedType, x, y, NonKbKeyWidth, NonKbKeyHeight));
            }

            var device = new VirtualDeviceViewModel(deviceId, deviceName, deviceType, keycaps, NonKbMinCanvasWidth, NonKbMinCanvasHeight);
            device.PlaceKeys(overrides);
            return device;
        }

        /// <summary>Puts every key where the user moved it, or back at its start. Keyboards have no moved keys.</summary>
        public void ApplySaved()
        {
            _brightness = MappingLayers.GetDeviceBrightness(DeviceId);
            OnPropertyChanged(nameof(Brightness));
            OnPropertyChanged(nameof(BrightnessLabel));
            OnPropertyChanged(nameof(IsBrightnessReduced));
            if (SupportsDragReposition) PlaceKeys(MappingLayers.GetDeviceLayoutOverrides(DeviceId));
        }

        private void PlaceKeys(IReadOnlyDictionary<LedId, DeviceKeyPosition> moved)
        {
            var defaults = new Dictionary<LedId, (double X, double Y)>();
            foreach (var key in Keycaps) defaults[key.LedType] = (key.DefaultX, key.DefaultY);
            var grid = Grid([.. Keycaps.Select(k => k.LedType)]);

            // Older versions put every key on the grid and saved only the ones
            // people moved. Leave the rest on the grid if the new places would
            // put them under a moved key.
            var start = CoversMovedKey(defaults, moved) && !CoversMovedKey(grid, moved) ? grid : defaults;

            foreach (var key in Keycaps)
                (key.X, key.Y) = moved != null && moved.TryGetValue(key.LedType, out var pos) ? (pos.X, pos.Y) : start[key.LedType];

            // Reset moves keys without calling this, so the canvas has to fit both.
            Width = Math.Max(NonKbMinCanvasWidth, Keycaps.Select(k => Math.Max(k.X, k.DefaultX) + NonKbKeyWidth).DefaultIfEmpty().Max());
            Height = Math.Max(NonKbMinCanvasHeight, Keycaps.Select(k => Math.Max(k.Y, k.DefaultY) + NonKbKeyHeight).DefaultIfEmpty().Max());
        }

        private static Dictionary<LedId, (double X, double Y)> Grid(IReadOnlyList<LedId> keys)
        {
            var grid = new Dictionary<LedId, (double X, double Y)>();
            for (int i = 0; i < keys.Count; i++)
                grid[keys[i]] = (i % NonKbColumnCap * (NonKbKeyWidth + NonKbGap), i / NonKbColumnCap * (NonKbKeyHeight + NonKbGap));
            return grid;
        }

        private static bool CoversMovedKey(Dictionary<LedId, (double X, double Y)> places,
                                           IReadOnlyDictionary<LedId, DeviceKeyPosition> moved)
            => moved != null && places.Any(p => !moved.ContainsKey(p.Key) && moved.Any(m => places.ContainsKey(m.Key)
                && Math.Abs(m.Value.X - p.Value.X) < NonKbKeyWidth && Math.Abs(m.Value.Y - p.Value.Y) < NonKbKeyHeight));
    }
}
