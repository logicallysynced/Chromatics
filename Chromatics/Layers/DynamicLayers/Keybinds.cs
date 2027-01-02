using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Extensions.RGB.NET;
using Chromatics.Helpers;
using Chromatics.Interfaces;
using Chromatics.Localization;
using Chromatics.Models;
using RGB.NET.Core;
using RGB.NET.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Layers
{
    public class KeybindsProcessor : LayerProcessor
    {
        private static KeybindsProcessor _instance;
        private readonly Dictionary<int, Dictionary<Led, EffectLedGroup>> _groups = new();

        // Private constructor to prevent direct instantiation
        private KeybindsProcessor() { }

        // Singleton instance access
        public static KeybindsProcessor Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new KeybindsProcessor();
                }
                return _instance;
            }
        }

        public override void Process(IMappingLayer layer, GameFrame game)
        {
            if (layer.deviceType != RGBDeviceType.Keyboard)
            {
                layer.requestUpdate = false;
                return;
            }

            if (layer.requestUpdate || !layer.Enabled)
            {
                CleanupLayer(layer.layerID);
                if (!layer.Enabled) return;
            }

            var pushed = game.PushedModifiers;
            if (game.Actions is { } actions)
            {
                if (!_groups.TryGetValue(layer.layerID, out var groups))
                    _groups[layer.layerID] = groups = new Dictionary<Led, EffectLedGroup>();

                var palette = RGBController.GetActivePalette();
                var colors = GetKeyColors(actions, pushed, palette, layer.allowBleed);
                var empty = layer.allowBleed ? Color.Transparent : ColorHelper.ColorToRGBColor(palette.KeybindDisabled.Color);

                foreach (var led in GetLedArray(layer))
                {
                    bool isNew = !groups.TryGetValue(led, out var group);
                    if (isNew)
                    {
                        group = new EffectLedGroup(surface, [led]) { ZIndex = layer.zindex };
                        group.Detach();
                        groups[led] = group;
                    }

                    if (GetKeyColor(colors, led.Id) is { } color)
                        Paint(group, color);
                    // While Ctrl, Alt or Shift is held, keys without a binding for it
                    // keep their colour.
                    else if (isNew || pushed == Modifiers.None)
                        Paint(group, empty);
                }

                RGBController.GetLiveLayerGroups()[layer.layerID] = groups.Values.ToArray();
            }

            if (_groups.TryGetValue(layer.layerID, out var painted))
            {
                foreach (var group in painted.Values) group.Attach(surface);
            }

            layer.requestUpdate = false;
        }

        public override void CleanupLayer(int layerID)
        {
            if (!_groups.Remove(layerID, out var groups)) return;
            foreach (var group in groups.Values) group.Detach();
        }

        // The game names a key by what is printed on it.
        private static Color? GetKeyColor(Dictionary<string, Color> colors, LedId led)
        {
            var layout = AppSettings.GetSettings().keyboardLayout;
            if (colors.TryGetValue(KeyLocalization.MovedKeyName(led, layout) ?? LedKeyHelper.LedIdToHotbarKeyConverter(led), out var color)) return color;
            return KeyLocalization.NumberKeySymbol(led, layout) is { } symbol && colors.TryGetValue(symbol, out color) ? color : null;
        }

        private static void Paint(EffectLedGroup group, Color color)
        {
            if (group.Brush is SolidColorBrush brush && brush.Color == color) return;
            group.Brush = new SolidColorBrush(color);
        }

        // By the name of the key on the hotbar. The last action on a key wins.
        private static Dictionary<string, Color> GetKeyColors(
            IEnumerable<Sharlayan.Core.ActionItem> actions, Modifiers pushed, PaletteColorModel palette, bool allowBleed)
        {
            var colors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in actions)
            {
                if (string.IsNullOrEmpty(action.Name) || SplitKeyBind(action.KeyBinds) is not var (modifiers, key)) continue;
                if (ModifiersFrom(modifiers) != pushed) continue;
                if (GetActionColor(action, palette, allowBleed) is { } color) colors[key] = color;
            }
            return colors;
        }

        /// <summary>
        /// Takes "Ctrl+Alt+0" apart. A plus at the end is the key itself, as in "Ctrl++"
        /// or "NUM+". Sharlayan's own split loses it.
        /// </summary>
        internal static (string[] Modifiers, string Key)? SplitKeyBind(string keyBind)
        {
            keyBind = keyBind?.Trim();
            if (string.IsNullOrEmpty(keyBind)) return null;

            int split = keyBind.Length < 2 ? -1 : keyBind.LastIndexOf('+', keyBind.Length - 2);
            return split < 0
                ? ([], keyBind)
                : (keyBind[..split].Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), keyBind[(split + 1)..].Trim());
        }

        private static Modifiers ModifiersFrom(string[] names)
        {
            if (names.Length == 0) return Modifiers.None;

            // The game writes these in its own language, so they go through the
            // parser rather than being compared against the English spellings.
            var (_ctrl, _alt, _shift) = Helpers.HotbarModifierParser.Parse(
                names, out var unrecognised);

            if (unrecognised.Count > 0) ReportUnrecognisedModifiers(unrecognised);
            WarnIfModifiersCannotBeRead();

            if (_ctrl && _alt && _shift) return Modifiers.CTRL_ALT_SHIFT;
            if (_alt && _shift) return Modifiers.ALT_SHIFT;
            if (_ctrl && _shift) return Modifiers.CTRL_SHIFT;
            if (_ctrl && _alt) return Modifiers.CTRL_ALT;
            if (_ctrl) return Modifiers.CTRL;
            if (_alt) return Modifiers.ALT;
            if (_shift) return Modifiers.SHIFT;

            return Modifiers.None;
        }

        // One line per distinct spelling, not per tick. A name we cannot place
        // is a one-entry fix in HotbarModifierParser, so the console needs to
        // name it rather than leave the keybind quietly dark.
        private static readonly HashSet<string> _reportedModifiers = new(StringComparer.OrdinalIgnoreCase);

        private static void ReportUnrecognisedModifiers(IReadOnlyList<string> names)
        {
            foreach (var name in names)
            {
                bool isNew;
                lock (_reportedModifiers)
                    isNew = _reportedModifiers.Add(name);

                if (isNew)
                    Logger.WriteConsole(LoggerTypes.Devices,
                        $"Hotbar keybind modifier '{name}' was not recognised, so keybinds using it will not light up. Please report this along with your game's language.",
                        forwardToSentry: false);
            }
        }

        private static bool _hookWarningShown;

        private static void WarnIfModifiersCannotBeRead()
        {
            // Asked every time, because this also clears modifiers that are no longer held.
            if (!KeyController.IsHookBlind() || _hookWarningShown) return;

            // Windows says a modifier is held right now and the hook never told
            // us, so the comparison below can only fail. Checked this way rather
            // than "has the hook ever fired", which is also true of anyone who
            // has not pressed a key yet and warned every healthy user.
            _hookWarningShown = true;
            Logger.WriteConsole(LoggerTypes.Devices,
                "Chromatics cannot see modifier keys being held, so hotbar keybinds that use Ctrl, Alt or Shift will not light up. This usually means the game is running with administrator rights and Chromatics is not.",
                forwardToSentry: false);
        }

        internal static Modifiers GetPushedModifiers()
        {
            if (KeyController.IsCtrlPressed() && KeyController.IsAltPressed() && KeyController.IsShiftPressed())
                return Modifiers.CTRL_ALT_SHIFT;
            if (!KeyController.IsCtrlPressed() && KeyController.IsAltPressed() && KeyController.IsShiftPressed())
                return Modifiers.ALT_SHIFT;
            if (KeyController.IsCtrlPressed() && !KeyController.IsAltPressed() && KeyController.IsShiftPressed())
                return Modifiers.CTRL_SHIFT;
            if (KeyController.IsCtrlPressed() && KeyController.IsAltPressed() && !KeyController.IsShiftPressed())
                return Modifiers.CTRL_ALT;
            if (KeyController.IsCtrlPressed() && !KeyController.IsAltPressed() && !KeyController.IsShiftPressed())
                return Modifiers.CTRL;
            if (!KeyController.IsCtrlPressed() && KeyController.IsAltPressed() && !KeyController.IsShiftPressed())
                return Modifiers.ALT;
            if (!KeyController.IsCtrlPressed() && !KeyController.IsAltPressed() && KeyController.IsShiftPressed())
                return Modifiers.SHIFT;

            return Modifiers.None;
        }

        /// <summary>The colour for an action, or null for a command that has none.</summary>
        public static Color? GetActionColor(Sharlayan.Core.ActionItem action, PaletteColorModel palette, bool allowBleed)
        {
            ColorMapping mapping;
            if (action.Category is GeneralAction or MainCommand or FieldMarker)
            {
                mapping = !action.IsAvailable || !action.InRange || !action.ChargeReady || action.CoolDownPercent > 0
                    ? palette.HotbarNotAvailable
                    : GetCommandColor(action.Category, action.ID, palette);
                if (mapping == null) return null;
            }
            else if (!action.IsAvailable || !action.ChargeReady) mapping = palette.HotbarNotAvailable;
            else if (!action.InRange) mapping = palette.HotbarOutRange;
            else if (action.IsProcOrCombo) mapping = palette.HotbarProc;
            else if (action.CoolDownPercent > 0) mapping = palette.HotbarCd;
            else if (allowBleed) return Color.Transparent;
            else mapping = palette.HotbarReady;

            return ColorHelper.ColorToRGBColor(mapping.Color);
        }

        // What a hotbar slot holds. The game moves these numbers when it adds a kind.
        private const int GeneralAction = 57, MainCommand = 59, FieldMarker = 64;

        // By the row of the command in the game's own table. Its name depends on the
        // language of the game.
        private static ColorMapping GetCommandColor(int kind, int id, PaletteColorModel palette) => (kind, id) switch
        {
            (GeneralAction, 3) => palette.KeybindLimitBreak,
            (GeneralAction, 4) => palette.KeybindSprint,
            (GeneralAction, 6) => palette.KeybindRepair,
            (GeneralAction, 7) or (MainCommand, 35) => palette.KeybindTeleport,
            (GeneralAction, 8) or (MainCommand, 36) => palette.KeybindReturn,
            (GeneralAction, 20) => palette.KeybindDig,
            (GeneralAction, 26 or 27) => palette.KeybindDutyAction,
            (MainCommand, 10) => palette.KeybindInventory,
            (MainCommand, 16) => palette.KeybindMap,
            (MainCommand, 17) => palette.KeybindEmotes,
            (MainCommand, 18) => palette.KeybindSigns,
            (MainCommand, 28) => palette.KeybindLinkshells,
            (MainCommand, 58) or (FieldMarker, _) => palette.KeybindWaymarks,
            (MainCommand, 59) => palette.KeybindReadyCheck,
            (MainCommand, 67) => palette.KeybindAetherCurrents,
            (MainCommand, 73) => palette.KeybindCountdown,
            (MainCommand, 74) => palette.KeybindContacts,
            (MainCommand, 79) => palette.KeybindRecordReadyCheck,
            (MainCommand, 80) => palette.KeybindCrossWorldLS,
            _ => null,
        };

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var id in _groups.Keys.ToList()) CleanupLayer(id);
            }

            base.Dispose(disposing);
            _instance = null;
        }

        public enum Modifiers
        {
            None,
            CTRL,
            ALT,
            SHIFT,
            CTRL_ALT,
            CTRL_SHIFT,
            ALT_SHIFT,
            CTRL_ALT_SHIFT
        }
    }
}
