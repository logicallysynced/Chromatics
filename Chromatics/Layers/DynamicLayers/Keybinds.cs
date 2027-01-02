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
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using static Chromatics.Helpers.MathHelper;
using Color = RGB.NET.Core.Color;

namespace Chromatics.Layers
{
    public class KeybindsProcessor : LayerProcessor
    {
        private static KeybindsProcessor _instance;
        private readonly Dictionary<int, Dictionary<Led, EffectLedGroup>> _groups = new();
        private readonly HashSet<Sharlayan.Core.Enums.Action.Container> hotbarTypes = new HashSet<Sharlayan.Core.Enums.Action.Container>{
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_1,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_2,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_3,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_4,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_5,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_6,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_7,
            Sharlayan.Core.Enums.Action.Container.CROSS_HOTBAR_8,
            Sharlayan.Core.Enums.Action.Container.CROSS_PETBAR
        };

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

        public override void Process(IMappingLayer layer)
        {
            if (layer.deviceType != RGBDeviceType.Keyboard) return;

            var reader = layer.Enabled ? GameController.GetGameData()?.Reader : null;
            var containers = reader != null && reader.CanGetActions() ? reader.GetActions().ActionContainers : null;
            Show(layer, containers?.Where(c => !hotbarTypes.Contains(c.ContainerType)).SelectMany(c => c.ActionItems), GetPushedModifiers());
        }

        /// <summary>Shows the actions of the hotbars. Without any, what is on the keys stays.</summary>
        public void Show(IMappingLayer layer, IEnumerable<Sharlayan.Core.ActionItem> actions, Modifiers pushed)
        {
            if (layer.deviceType != RGBDeviceType.Keyboard) return;

            if (layer.requestUpdate || !layer.Enabled)
            {
                CleanupLayer(layer.layerID);
                if (!layer.Enabled) return;
            }

            if (actions != null)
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
                if (!action.IsKeyBindAssigned || string.IsNullOrEmpty(action.Name) || string.IsNullOrEmpty(action.ActionKey)) continue;
                if (GetModifiersFromAction(action) != pushed) continue;
                if (GetActionColor(action, palette, allowBleed) is { } color) colors[action.ActionKey] = color;
            }
            return colors;
        }

        private static Modifiers GetModifiersFromAction(Sharlayan.Core.ActionItem action)
        {
            if (action.Modifiers.Count == 0) return Modifiers.None;

            // The game writes these in its own language, so they go through the
            // parser rather than being compared against the English spellings.
            var (_ctrl, _alt, _shift) = Helpers.HotbarModifierParser.Parse(
                action.Modifiers, out var unrecognised);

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
            if (_hookWarningShown) return;
            if (!KeyController.IsHookBlind()) return;

            // Windows says a modifier is held right now and the hook never told
            // us, so the comparison below can only fail. Checked this way rather
            // than "has the hook ever fired", which is also true of anyone who
            // has not pressed a key yet and warned every healthy user.
            _hookWarningShown = true;
            Logger.WriteConsole(LoggerTypes.Devices,
                "Chromatics cannot see modifier keys being held, so hotbar keybinds that use Ctrl, Alt or Shift will not light up. This usually means the game is running with administrator rights and Chromatics is not.",
                forwardToSentry: false);
        }

        private static Modifiers GetPushedModifiers()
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
            if (action.Category is 49 or 51 or 56)
            {
                mapping = !action.IsAvailable || !action.InRange || !action.ChargeReady || action.CoolDownPercent > 0
                    ? palette.HotbarNotAvailable
                    : GetCommandColor(action.Name, palette);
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

        private static ColorMapping GetCommandColor(string name, PaletteColorModel palette) => name switch
        {
            "Map" => palette.KeybindMap,
            "Aether Currents" => palette.KeybindAetherCurrents,
            "Signs" => palette.KeybindSigns,
            "Waymarks" => palette.KeybindWaymarks,
            "Record Ready Check" => palette.KeybindRecordReadyCheck,
            "Ready Check" => palette.KeybindReadyCheck,
            "Countdown" => palette.KeybindCountdown,
            "Emotes" => palette.KeybindEmotes,
            "Linkshells" => palette.KeybindLinkshells,
            "Cross-world Linkshell" => palette.KeybindCrossWorldLS,
            "Contacts" => palette.KeybindContacts,
            "Sprint" => palette.KeybindSprint,
            "Teleport" => palette.KeybindTeleport,
            "Return" => palette.KeybindReturn,
            "Limit Break" => palette.KeybindLimitBreak,
            "Duty Action" => palette.KeybindDutyAction,
            "Repair" => palette.KeybindRepair,
            "Dig" => palette.KeybindDig,
            "Inventory" => palette.KeybindInventory,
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
            Null,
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
