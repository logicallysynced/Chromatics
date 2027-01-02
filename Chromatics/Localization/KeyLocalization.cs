using Chromatics.Enums;
using Chromatics.Models;
using RGB.NET.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Localization
{
    public static class KeyLocalization
    {
        // A LedId names a place on a US keyboard and not the printed letter.
        // Vendors address lights that way. Keyboard_Q is the key right of Tab,
        // which says A on AZERTY.
        private static readonly Dictionary<LedId, string> _printedOnQwertz = new()
        {
            [LedId.Keyboard_Y] = "Z",
            [LedId.Keyboard_Z] = "Y",
            [LedId.Keyboard_GraveAccentAndTilde] = "^",
            [LedId.Keyboard_MinusAndUnderscore] = "ß",
            [LedId.Keyboard_EqualsAndPlus] = "´",
            [LedId.Keyboard_BracketLeft] = "Ü",
            [LedId.Keyboard_BracketRight] = "+",
            [LedId.Keyboard_Backslash] = "#",
            [LedId.Keyboard_NonUsTilde] = "#",
            [LedId.Keyboard_SemicolonAndColon] = "Ö",
            [LedId.Keyboard_ApostropheAndDoubleQuote] = "Ä",
            [LedId.Keyboard_NonUsBackslash] = "<",
            [LedId.Keyboard_SlashAndQuestionMark] = "-",
        };

        private static readonly Dictionary<LedId, string> _printedOnAzerty = new()
        {
            [LedId.Keyboard_Q] = "A",
            [LedId.Keyboard_W] = "Z",
            [LedId.Keyboard_A] = "Q",
            [LedId.Keyboard_Z] = "W",
            [LedId.Keyboard_SemicolonAndColon] = "M",
            [LedId.Keyboard_M] = ",",
            [LedId.Keyboard_CommaAndLessThan] = ";",
            [LedId.Keyboard_PeriodAndBiggerThan] = ":",
            [LedId.Keyboard_SlashAndQuestionMark] = "!",
            [LedId.Keyboard_GraveAccentAndTilde] = "²",
            [LedId.Keyboard_MinusAndUnderscore] = ")",
            [LedId.Keyboard_BracketLeft] = "^",
            [LedId.Keyboard_BracketRight] = "$",
            [LedId.Keyboard_Backslash] = "*",
            [LedId.Keyboard_NonUsTilde] = "*",
            [LedId.Keyboard_ApostropheAndDoubleQuote] = "ù",
            [LedId.Keyboard_NonUsBackslash] = "<",
        };

        private static readonly Dictionary<LedId, string> _numberKeysOnAzerty = new()
        {
            [LedId.Keyboard_1] = "&",
            [LedId.Keyboard_2] = "é",
            [LedId.Keyboard_3] = "\"",
            [LedId.Keyboard_4] = "'",
            [LedId.Keyboard_5] = "(",
            [LedId.Keyboard_6] = "-",
            [LedId.Keyboard_7] = "è",
            [LedId.Keyboard_8] = "_",
            [LedId.Keyboard_9] = "ç",
            [LedId.Keyboard_0] = "à",
        };

        // AZERTY types a symbol on the number row without Shift, and the game may
        // name the key by that instead of the digit.
        public static string NumberKeySymbol(LedId led, KeyboardLocalization locale) =>
            locale == KeyboardLocalization.azerty ? _numberKeysOnAzerty.GetValueOrDefault(led) : null;

        // What the key says if the layout moved it, or null if it matches a US keyboard.
        public static string MovedKeyName(LedId led, KeyboardLocalization locale) => locale switch
        {
            KeyboardLocalization.qwertz => _printedOnQwertz.GetValueOrDefault(led),
            KeyboardLocalization.azerty => _printedOnAzerty.GetValueOrDefault(led),
            _ => null
        };

        public static List<KeyboardKey> GetLocalizedKeys(KeyboardLocalization locale)
        {
            switch (locale)
            {
                case KeyboardLocalization.qwerty:
                    return QWERTY;
                case KeyboardLocalization.qwertz:
                    return QWERTZ;
                case KeyboardLocalization.azerty:
                    return AZERTY;
                default:
                    return QWERTY;
            }
        }

        // Only some brands report the shape of a keyboard. For the others the
        // layout is the best hint: QWERTZ and AZERTY keyboards are ISO.
        public static bool IsIso(KeyboardShape setting, KeyboardLayoutType reported, KeyboardLocalization locale) => setting switch
        {
            KeyboardShape.US => false,
            KeyboardShape.ISO => true,
            _ => reported switch
            {
                KeyboardLayoutType.ANSI or KeyboardLayoutType.KS => false,
                KeyboardLayoutType.ISO or KeyboardLayoutType.ABNT or KeyboardLayoutType.JIS => true,
                _ => locale is KeyboardLocalization.qwertz or KeyboardLocalization.azerty
            }
        };

        // The ISO shape: a tall Enter, one key left of it on the home row, and
        // one right of a shorter left Shift. Some keyboards light the key next
        // to Enter as Backslash, so the caller says which light it has.
        public static List<KeyboardKey> GetIsoKeys(KeyboardLocalization locale, LedId nextToEnter = LedId.Keyboard_NonUsTilde)
        {
            var keys = new List<KeyboardKey>();
            foreach (var key in GetLocalizedKeys(locale))
            {
                switch (key.LedType)
                {
                    case LedId.Keyboard_Backslash:
                        keys.Add(new KeyboardKey("ENTER", LedId.Keyboard_Enter, true, false, 12, 8.75, 0, 38.75, 65));
                        break;
                    case LedId.Keyboard_Enter:
                        keys.Add(new KeyboardKey(locale == KeyboardLocalization.azerty ? "*" : "#", nextToEnter));
                        break;
                    case LedId.Keyboard_Num4:
                        // The home row now ends 1.25 units earlier, under the tall Enter.
                        keys.Add(new KeyboardKey(key.visualName, key.LedType, true, false, 12, key.margin_left + 43.75));
                        break;
                    case LedId.Keyboard_LeftShift:
                        keys.Add(new KeyboardKey(key.visualName, key.LedType, true, false, 12, 7, 0, 38.75));
                        keys.Add(new KeyboardKey(locale == KeyboardLocalization.qwerty ? "\\" : "<", LedId.Keyboard_NonUsBackslash));
                        break;
                    default:
                        keys.Add(key);
                        break;
                }
            }
            return keys;
        }

        private static List<KeyboardKey> QWERTY = new List<KeyboardKey>()
        {
            new KeyboardKey("ESC", LedId.Keyboard_Escape),

            new KeyboardKey("F1", LedId.Keyboard_F1, true, false, 12, 35),
            new KeyboardKey("F2", LedId.Keyboard_F2),
            new KeyboardKey("F3", LedId.Keyboard_F3),
            new KeyboardKey("F4", LedId.Keyboard_F4),

            new KeyboardKey("F5", LedId.Keyboard_F5, true, false, 12, 17.5),
            new KeyboardKey("F6", LedId.Keyboard_F6),
            new KeyboardKey("F7", LedId.Keyboard_F7),
            new KeyboardKey("F8", LedId.Keyboard_F8),

            new KeyboardKey("F9", LedId.Keyboard_F9, true, false, 12, 17.5),
            new KeyboardKey("F10", LedId.Keyboard_F10),
            new KeyboardKey("F11", LedId.Keyboard_F11),
            new KeyboardKey("F12", LedId.Keyboard_F12),

            new KeyboardKey("PRINT", LedId.Keyboard_PrintScreen, true, false, 9, 8.75),
            new KeyboardKey("SCRL\r\nLOCK", LedId.Keyboard_ScrollLock, true, false, 9),
            new KeyboardKey("PAUSE", LedId.Keyboard_PauseBreak, true, true, 9),

            new KeyboardKey("~", LedId.Keyboard_GraveAccentAndTilde, true, false, 12, 7, 8.75),
            new KeyboardKey("1", LedId.Keyboard_1),
            new KeyboardKey("2", LedId.Keyboard_2),
            new KeyboardKey("3", LedId.Keyboard_3),
            new KeyboardKey("4", LedId.Keyboard_4),
            new KeyboardKey("5", LedId.Keyboard_5),
            new KeyboardKey("6", LedId.Keyboard_6),
            new KeyboardKey("7", LedId.Keyboard_7),
            new KeyboardKey("8", LedId.Keyboard_8),
            new KeyboardKey("9", LedId.Keyboard_9),
            new KeyboardKey("0", LedId.Keyboard_0),
            new KeyboardKey("-", LedId.Keyboard_MinusAndUnderscore),
            new KeyboardKey("=", LedId.Keyboard_EqualsAndPlus),
            new KeyboardKey("BACKSPACE", LedId.Keyboard_Backspace, true, false, 12, 7, 0, 65),

            new KeyboardKey("INS", LedId.Keyboard_Insert, true, false, 9, 8.75),
            new KeyboardKey("HOME", LedId.Keyboard_Home, true, false, 9),
            new KeyboardKey("PAGE\r\nUP", LedId.Keyboard_PageUp, true, false, 9),

            new KeyboardKey("NUM\r\nLOCK", LedId.Keyboard_NumLock, true, false, 9, 8.75),
            new KeyboardKey("/", LedId.Keyboard_NumSlash),
            new KeyboardKey("*", LedId.Keyboard_NumAsterisk),
            new KeyboardKey("-", LedId.Keyboard_NumMinus, true, true),

            new KeyboardKey("TAB", LedId.Keyboard_Tab, true, false, 12, 7, 0, 47.5),
            new KeyboardKey("Q", LedId.Keyboard_Q),
            new KeyboardKey("W", LedId.Keyboard_W),
            new KeyboardKey("E", LedId.Keyboard_E),
            new KeyboardKey("R", LedId.Keyboard_R),
            new KeyboardKey("T", LedId.Keyboard_T),
            new KeyboardKey("Y", LedId.Keyboard_Y),
            new KeyboardKey("U", LedId.Keyboard_U),
            new KeyboardKey("I", LedId.Keyboard_I),
            new KeyboardKey("O", LedId.Keyboard_O),
            new KeyboardKey("P", LedId.Keyboard_P),
            new KeyboardKey("{", LedId.Keyboard_BracketLeft),
            new KeyboardKey("}", LedId.Keyboard_BracketRight),
            new KeyboardKey("\\", LedId.Keyboard_Backslash, true, false, 12, 7, 0, 47.5),

            new KeyboardKey("DEL", LedId.Keyboard_Delete, true, false, 9, 8.75),
            new KeyboardKey("END", LedId.Keyboard_End, true, false, 9),
            new KeyboardKey("PAGE\r\nDOWN", LedId.Keyboard_PageDown, true, false, 9),

            new KeyboardKey("7", LedId.Keyboard_Num7, true, false, 12, 8.75),
            new KeyboardKey("8", LedId.Keyboard_Num8),
            new KeyboardKey("9", LedId.Keyboard_Num9),
            new KeyboardKey("+", LedId.Keyboard_NumPlus, true, true, 12, 7, 0, 30, 65),

            new KeyboardKey("CAPS\r\nLOCK", LedId.Keyboard_CapsLock, true, false, 9, 7, 0, 56.25),
            new KeyboardKey("A", LedId.Keyboard_A),
            new KeyboardKey("S", LedId.Keyboard_S),
            new KeyboardKey("D", LedId.Keyboard_D),
            new KeyboardKey("F", LedId.Keyboard_F),
            new KeyboardKey("G", LedId.Keyboard_G),
            new KeyboardKey("H", LedId.Keyboard_H),
            new KeyboardKey("J", LedId.Keyboard_J),
            new KeyboardKey("K", LedId.Keyboard_K),
            new KeyboardKey("L", LedId.Keyboard_L),
            new KeyboardKey(":", LedId.Keyboard_SemicolonAndColon),
            new KeyboardKey("\"", LedId.Keyboard_ApostropheAndDoubleQuote),
            new KeyboardKey("ENTER", LedId.Keyboard_Enter, true, false, 12, 7, 0, 73.75),

            new KeyboardKey("4", LedId.Keyboard_Num4, true, false, 12, 122.5),
            new KeyboardKey("5", LedId.Keyboard_Num5),
            new KeyboardKey("6", LedId.Keyboard_Num6, true, true),

            new KeyboardKey("SHIFT", LedId.Keyboard_LeftShift, true, false, 12, 7, 0, 73.75),
            new KeyboardKey("Z", LedId.Keyboard_Z),
            new KeyboardKey("X", LedId.Keyboard_X),
            new KeyboardKey("C", LedId.Keyboard_C),
            new KeyboardKey("V", LedId.Keyboard_V),
            new KeyboardKey("B", LedId.Keyboard_B),
            new KeyboardKey("N", LedId.Keyboard_N),
            new KeyboardKey("M", LedId.Keyboard_M),
            new KeyboardKey("<", LedId.Keyboard_CommaAndLessThan),
            new KeyboardKey(">", LedId.Keyboard_PeriodAndBiggerThan),
            new KeyboardKey("?", LedId.Keyboard_SlashAndQuestionMark),
            new KeyboardKey("SHIFT", LedId.Keyboard_RightShift, true, false, 12, 7, 0, 91.25),

            new KeyboardKey("UP", LedId.Keyboard_ArrowUp, true, false, 9, 43.75),

            new KeyboardKey("1", LedId.Keyboard_Num1, true, false, 12, 43.75),
            new KeyboardKey("2", LedId.Keyboard_Num2),
            new KeyboardKey("3", LedId.Keyboard_Num3),
            new KeyboardKey("ENT", LedId.Keyboard_NumEnter, true, true, 9, 7, 0, 30, 65),

            new KeyboardKey("CTRL", LedId.Keyboard_LeftCtrl, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("WIN", LedId.Keyboard_LeftGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("ALT", LedId.Keyboard_LeftAlt, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("SPACE", LedId.Keyboard_Space, true, false, 12, 7, 0, 213.75),
            new KeyboardKey("ALT", LedId.Keyboard_RightAlt, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("FN", LedId.Keyboard_RightGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("APP", LedId.Keyboard_Application, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("CTRL", LedId.Keyboard_RightCtrl, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("LEFT", LedId.Keyboard_ArrowLeft, true, false, 9, 8.75),
            new KeyboardKey("DOWN", LedId.Keyboard_ArrowDown, true, false, 9),
            new KeyboardKey("RIGHT", LedId.Keyboard_ArrowRight, true, false, 9),

            new KeyboardKey("0", LedId.Keyboard_Num0, true, false, 12, 8.75, 0, 65),
            new KeyboardKey(".", LedId.Keyboard_NumPeriodAndDelete, true, true),

            new KeyboardKey("M1", LedId.Keyboard_Programmable1, true, false, 12, 7, 8.75, 29.24),
            new KeyboardKey("M2", LedId.Keyboard_Programmable2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M3", LedId.Keyboard_Programmable3, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M4", LedId.Keyboard_Programmable4, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M5", LedId.Keyboard_Programmable5, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M6", LedId.Keyboard_Programmable6, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M7", LedId.Keyboard_Programmable7, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M8", LedId.Keyboard_Programmable8, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M9", LedId.Keyboard_Programmable9, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M10", LedId.Keyboard_Programmable10, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M11", LedId.Keyboard_Programmable11, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M12", LedId.Keyboard_Programmable12, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M13", LedId.Keyboard_Programmable13, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M14", LedId.Keyboard_Programmable14, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M15", LedId.Keyboard_Programmable15, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M16", LedId.Keyboard_Programmable16, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M17", LedId.Keyboard_Programmable17, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M18", LedId.Keyboard_Programmable18, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M19", LedId.Keyboard_Programmable19, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M20", LedId.Keyboard_Programmable20, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M21", LedId.Keyboard_Programmable21, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M22", LedId.Keyboard_Programmable22, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("Logo", LedId.Logo, true, true, 12, 7, 0, 29.24),
        };

        private static List<KeyboardKey> QWERTZ = new List<KeyboardKey>()
        {
            new KeyboardKey("ESC", LedId.Keyboard_Escape),

            new KeyboardKey("F1", LedId.Keyboard_F1, true, false, 12, 35),
            new KeyboardKey("F2", LedId.Keyboard_F2),
            new KeyboardKey("F3", LedId.Keyboard_F3),
            new KeyboardKey("F4", LedId.Keyboard_F4),

            new KeyboardKey("F5", LedId.Keyboard_F5, true, false, 12, 17.5),
            new KeyboardKey("F6", LedId.Keyboard_F6),
            new KeyboardKey("F7", LedId.Keyboard_F7),
            new KeyboardKey("F8", LedId.Keyboard_F8),

            new KeyboardKey("F9", LedId.Keyboard_F9, true, false, 12, 17.5),
            new KeyboardKey("F10", LedId.Keyboard_F10),
            new KeyboardKey("F11", LedId.Keyboard_F11),
            new KeyboardKey("F12", LedId.Keyboard_F12),

            new KeyboardKey("PRINT", LedId.Keyboard_PrintScreen, true, false, 9, 8.75),
            new KeyboardKey("SCRL\r\nLOCK", LedId.Keyboard_ScrollLock, true, false, 9),
            new KeyboardKey("PAUSE", LedId.Keyboard_PauseBreak, true, true, 9),

            new KeyboardKey("^", LedId.Keyboard_GraveAccentAndTilde, true, false, 12, 7, 8.75),
            new KeyboardKey("1", LedId.Keyboard_1),
            new KeyboardKey("2", LedId.Keyboard_2),
            new KeyboardKey("3", LedId.Keyboard_3),
            new KeyboardKey("4", LedId.Keyboard_4),
            new KeyboardKey("5", LedId.Keyboard_5),
            new KeyboardKey("6", LedId.Keyboard_6),
            new KeyboardKey("7", LedId.Keyboard_7),
            new KeyboardKey("8", LedId.Keyboard_8),
            new KeyboardKey("9", LedId.Keyboard_9),
            new KeyboardKey("0", LedId.Keyboard_0),
            new KeyboardKey("ß", LedId.Keyboard_MinusAndUnderscore),
            new KeyboardKey("´", LedId.Keyboard_EqualsAndPlus),
            new KeyboardKey("BACKSPACE", LedId.Keyboard_Backspace, true, false, 12, 7, 0, 65),

            new KeyboardKey("INS", LedId.Keyboard_Insert, true, false, 9, 8.75),
            new KeyboardKey("HOME", LedId.Keyboard_Home, true, false, 9),
            new KeyboardKey("PAGE\r\nUP", LedId.Keyboard_PageUp, true, false, 9),

            new KeyboardKey("NUM\r\nLOCK", LedId.Keyboard_NumLock, true, false, 9, 8.75),
            new KeyboardKey("/", LedId.Keyboard_NumSlash),
            new KeyboardKey("*", LedId.Keyboard_NumAsterisk),
            new KeyboardKey("-", LedId.Keyboard_NumMinus, true, true),

            new KeyboardKey("TAB", LedId.Keyboard_Tab, true, false, 12, 7, 0, 47.5),
            new KeyboardKey("Q", LedId.Keyboard_Q),
            new KeyboardKey("W", LedId.Keyboard_W),
            new KeyboardKey("E", LedId.Keyboard_E),
            new KeyboardKey("R", LedId.Keyboard_R),
            new KeyboardKey("T", LedId.Keyboard_T),
            new KeyboardKey("Z", LedId.Keyboard_Y),
            new KeyboardKey("U", LedId.Keyboard_U),
            new KeyboardKey("I", LedId.Keyboard_I),
            new KeyboardKey("O", LedId.Keyboard_O),
            new KeyboardKey("P", LedId.Keyboard_P),
            new KeyboardKey("Ü", LedId.Keyboard_BracketLeft),
            new KeyboardKey("+", LedId.Keyboard_BracketRight),
            new KeyboardKey("#", LedId.Keyboard_Backslash, true, false, 12, 7, 0, 47.5),

            new KeyboardKey("DEL", LedId.Keyboard_Delete, true, false, 9, 8.75),
            new KeyboardKey("END", LedId.Keyboard_End, true, false, 9),
            new KeyboardKey("PAGE\r\nDOWN", LedId.Keyboard_PageDown, true, false, 9),

            new KeyboardKey("7", LedId.Keyboard_Num7, true, false, 12, 8.75),
            new KeyboardKey("8", LedId.Keyboard_Num8),
            new KeyboardKey("9", LedId.Keyboard_Num9),
            new KeyboardKey("+", LedId.Keyboard_NumPlus, true, true, 12, 7, 0, 30, 65),

            new KeyboardKey("CAPS\r\nLOCK", LedId.Keyboard_CapsLock, true, false, 9, 7, 0, 56.25),
            new KeyboardKey("A", LedId.Keyboard_A),
            new KeyboardKey("S", LedId.Keyboard_S),
            new KeyboardKey("D", LedId.Keyboard_D),
            new KeyboardKey("F", LedId.Keyboard_F),
            new KeyboardKey("G", LedId.Keyboard_G),
            new KeyboardKey("H", LedId.Keyboard_H),
            new KeyboardKey("J", LedId.Keyboard_J),
            new KeyboardKey("K", LedId.Keyboard_K),
            new KeyboardKey("L", LedId.Keyboard_L),
            new KeyboardKey("Ö", LedId.Keyboard_SemicolonAndColon),
            new KeyboardKey("Ä", LedId.Keyboard_ApostropheAndDoubleQuote),
            new KeyboardKey("ENTER", LedId.Keyboard_Enter, true, false, 12, 7, 0, 73.75),

            new KeyboardKey("4", LedId.Keyboard_Num4, true, false, 12, 122.5),
            new KeyboardKey("5", LedId.Keyboard_Num5),
            new KeyboardKey("6", LedId.Keyboard_Num6, true, true),

            new KeyboardKey("SHIFT", LedId.Keyboard_LeftShift, true, false, 12, 7, 0, 73.75),
            new KeyboardKey("Y", LedId.Keyboard_Z),
            new KeyboardKey("X", LedId.Keyboard_X),
            new KeyboardKey("C", LedId.Keyboard_C),
            new KeyboardKey("V", LedId.Keyboard_V),
            new KeyboardKey("B", LedId.Keyboard_B),
            new KeyboardKey("N", LedId.Keyboard_N),
            new KeyboardKey("M", LedId.Keyboard_M),
            new KeyboardKey(",", LedId.Keyboard_CommaAndLessThan),
            new KeyboardKey(".", LedId.Keyboard_PeriodAndBiggerThan),
            new KeyboardKey("-", LedId.Keyboard_SlashAndQuestionMark),
            new KeyboardKey("SHIFT", LedId.Keyboard_RightShift, true, false, 12, 7, 0, 91.25),

            new KeyboardKey("UP", LedId.Keyboard_ArrowUp, true, false, 9, 43.75),

            new KeyboardKey("1", LedId.Keyboard_Num1, true, false, 12, 43.75),
            new KeyboardKey("2", LedId.Keyboard_Num2),
            new KeyboardKey("3", LedId.Keyboard_Num3),
            new KeyboardKey("ENT", LedId.Keyboard_NumEnter, true, true, 9, 7, 0, 30, 65),

            new KeyboardKey("CTRL", LedId.Keyboard_LeftCtrl, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("WIN", LedId.Keyboard_LeftGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("ALT", LedId.Keyboard_LeftAlt, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("SPACE", LedId.Keyboard_Space, true, false, 12, 7, 0, 213.75),
            new KeyboardKey("ALT", LedId.Keyboard_RightAlt, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("FN", LedId.Keyboard_RightGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("APP", LedId.Keyboard_Application, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("CTRL", LedId.Keyboard_RightCtrl, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("LEFT", LedId.Keyboard_ArrowLeft, true, false, 9, 8.75),
            new KeyboardKey("DOWN", LedId.Keyboard_ArrowDown, true, false, 9),
            new KeyboardKey("RIGHT", LedId.Keyboard_ArrowRight, true, false, 9),

            new KeyboardKey("0", LedId.Keyboard_Num0, true, false, 12, 8.75, 0, 65),
            new KeyboardKey(".", LedId.Keyboard_NumPeriodAndDelete, true, true),

            new KeyboardKey("M1", LedId.Keyboard_Programmable1, true, false, 12, 7, 8.75, 29.24),
            new KeyboardKey("M2", LedId.Keyboard_Programmable2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M3", LedId.Keyboard_Programmable3, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M4", LedId.Keyboard_Programmable4, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M5", LedId.Keyboard_Programmable5, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M6", LedId.Keyboard_Programmable6, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M7", LedId.Keyboard_Programmable7, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M8", LedId.Keyboard_Programmable8, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M9", LedId.Keyboard_Programmable9, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M10", LedId.Keyboard_Programmable10, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M11", LedId.Keyboard_Programmable11, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M12", LedId.Keyboard_Programmable12, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M13", LedId.Keyboard_Programmable13, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M14", LedId.Keyboard_Programmable14, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M15", LedId.Keyboard_Programmable15, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I1", LedId.Keyboard_International1, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I2", LedId.Keyboard_International2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I3", LedId.Keyboard_International3, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I4", LedId.Keyboard_International4, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I5", LedId.Keyboard_International5, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I6", LedId.Keyboard_Lang1, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I7", LedId.Keyboard_Lang2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("Logo", LedId.Logo, true, true, 12, 7, 0, 29.24)
        };

        private static List<KeyboardKey> AZERTY = new List<KeyboardKey>()
        {
            new KeyboardKey("ESC", LedId.Keyboard_Escape),

            new KeyboardKey("F1", LedId.Keyboard_F1, true, false, 12, 35),
            new KeyboardKey("F2", LedId.Keyboard_F2),
            new KeyboardKey("F3", LedId.Keyboard_F3),
            new KeyboardKey("F4", LedId.Keyboard_F4),

            new KeyboardKey("F5", LedId.Keyboard_F5, true, false, 12, 17.5),
            new KeyboardKey("F6", LedId.Keyboard_F6),
            new KeyboardKey("F7", LedId.Keyboard_F7),
            new KeyboardKey("F8", LedId.Keyboard_F8),

            new KeyboardKey("F9", LedId.Keyboard_F9, true, false, 12, 17.5),
            new KeyboardKey("F10", LedId.Keyboard_F10),
            new KeyboardKey("F11", LedId.Keyboard_F11),
            new KeyboardKey("F12", LedId.Keyboard_F12),

            new KeyboardKey("PRINT", LedId.Keyboard_PrintScreen, true, false, 9, 8.75),
            new KeyboardKey("SCRL\r\nLOCK", LedId.Keyboard_ScrollLock, true, false, 9),
            new KeyboardKey("PAUSE", LedId.Keyboard_PauseBreak, true, true, 9),

            new KeyboardKey("²", LedId.Keyboard_GraveAccentAndTilde, true, false, 12, 7, 8.75),
            new KeyboardKey("1", LedId.Keyboard_1),
            new KeyboardKey("2", LedId.Keyboard_2),
            new KeyboardKey("3", LedId.Keyboard_3),
            new KeyboardKey("4", LedId.Keyboard_4),
            new KeyboardKey("5", LedId.Keyboard_5),
            new KeyboardKey("6", LedId.Keyboard_6),
            new KeyboardKey("7", LedId.Keyboard_7),
            new KeyboardKey("8", LedId.Keyboard_8),
            new KeyboardKey("9", LedId.Keyboard_9),
            new KeyboardKey("0", LedId.Keyboard_0),
            new KeyboardKey(")", LedId.Keyboard_MinusAndUnderscore),
            new KeyboardKey("=", LedId.Keyboard_EqualsAndPlus),
            new KeyboardKey("BACKSPACE", LedId.Keyboard_Backspace, true, false, 12, 7, 0, 65),

            new KeyboardKey("INS", LedId.Keyboard_Insert, true, false, 9, 8.75),
            new KeyboardKey("HOME", LedId.Keyboard_Home, true, false, 9),
            new KeyboardKey("PAGE\r\nUP", LedId.Keyboard_PageUp, true, false, 9),

            new KeyboardKey("NUM\r\nLOCK", LedId.Keyboard_NumLock, true, false, 9, 8.75),
            new KeyboardKey("/", LedId.Keyboard_NumSlash),
            new KeyboardKey("*", LedId.Keyboard_NumAsterisk),
            new KeyboardKey("-", LedId.Keyboard_NumMinus, true, true),

            new KeyboardKey("TAB", LedId.Keyboard_Tab, true, false, 12, 7, 0, 47.5),
            new KeyboardKey("A", LedId.Keyboard_Q),
            new KeyboardKey("Z", LedId.Keyboard_W),
            new KeyboardKey("E", LedId.Keyboard_E),
            new KeyboardKey("R", LedId.Keyboard_R),
            new KeyboardKey("T", LedId.Keyboard_T),
            new KeyboardKey("Y", LedId.Keyboard_Y),
            new KeyboardKey("U", LedId.Keyboard_U),
            new KeyboardKey("I", LedId.Keyboard_I),
            new KeyboardKey("O", LedId.Keyboard_O),
            new KeyboardKey("P", LedId.Keyboard_P),
            new KeyboardKey("^", LedId.Keyboard_BracketLeft),
            new KeyboardKey("$", LedId.Keyboard_BracketRight),
            new KeyboardKey("*", LedId.Keyboard_Backslash, true, false, 12, 7, 0, 47.5),

            new KeyboardKey("DEL", LedId.Keyboard_Delete, true, false, 9, 8.75),
            new KeyboardKey("END", LedId.Keyboard_End, true, false, 9),
            new KeyboardKey("PAGE\r\nDOWN", LedId.Keyboard_PageDown, true, false, 9),

            new KeyboardKey("7", LedId.Keyboard_Num7, true, false, 12, 8.75),
            new KeyboardKey("8", LedId.Keyboard_Num8),
            new KeyboardKey("9", LedId.Keyboard_Num9),
            new KeyboardKey("+", LedId.Keyboard_NumPlus, true, true, 12, 7, 0, 30, 65),

            new KeyboardKey("CAPS\r\nLOCK", LedId.Keyboard_CapsLock, true, false, 9, 7, 0, 56.25),
            new KeyboardKey("Q", LedId.Keyboard_A),
            new KeyboardKey("S", LedId.Keyboard_S),
            new KeyboardKey("D", LedId.Keyboard_D),
            new KeyboardKey("F", LedId.Keyboard_F),
            new KeyboardKey("G", LedId.Keyboard_G),
            new KeyboardKey("H", LedId.Keyboard_H),
            new KeyboardKey("J", LedId.Keyboard_J),
            new KeyboardKey("K", LedId.Keyboard_K),
            new KeyboardKey("L", LedId.Keyboard_L),
            new KeyboardKey("M", LedId.Keyboard_SemicolonAndColon),
            new KeyboardKey("ù", LedId.Keyboard_ApostropheAndDoubleQuote),
            new KeyboardKey("ENTER", LedId.Keyboard_Enter, true, false, 12, 7, 0, 73.75),

            new KeyboardKey("4", LedId.Keyboard_Num4, true, false, 12, 122.5),
            new KeyboardKey("5", LedId.Keyboard_Num5),
            new KeyboardKey("6", LedId.Keyboard_Num6, true, true),

            new KeyboardKey("SHIFT", LedId.Keyboard_LeftShift, true, false, 12, 7, 0, 73.75),
            new KeyboardKey("W", LedId.Keyboard_Z),
            new KeyboardKey("X", LedId.Keyboard_X),
            new KeyboardKey("C", LedId.Keyboard_C),
            new KeyboardKey("V", LedId.Keyboard_V),
            new KeyboardKey("B", LedId.Keyboard_B),
            new KeyboardKey("N", LedId.Keyboard_N),
            new KeyboardKey(",", LedId.Keyboard_M),
            new KeyboardKey(";", LedId.Keyboard_CommaAndLessThan),
            new KeyboardKey(":", LedId.Keyboard_PeriodAndBiggerThan),
            new KeyboardKey("!", LedId.Keyboard_SlashAndQuestionMark),
            new KeyboardKey("SHIFT", LedId.Keyboard_RightShift, true, false, 12, 7, 0, 91.25),

            new KeyboardKey("UP", LedId.Keyboard_ArrowUp, true, false, 9, 43.75),

            new KeyboardKey("1", LedId.Keyboard_Num1, true, false, 12, 43.75),
            new KeyboardKey("2", LedId.Keyboard_Num2),
            new KeyboardKey("3", LedId.Keyboard_Num3),
            new KeyboardKey("ENT", LedId.Keyboard_NumEnter, true, true, 9, 7, 0, 30, 65),

            new KeyboardKey("CTRL", LedId.Keyboard_LeftCtrl, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("WIN", LedId.Keyboard_LeftGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("ALT", LedId.Keyboard_LeftAlt, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("SPACE", LedId.Keyboard_Space, true, false, 12, 7, 0, 213.75),
            new KeyboardKey("ALT", LedId.Keyboard_RightAlt, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("FN", LedId.Keyboard_RightGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("APP", LedId.Keyboard_Application, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("CTRL", LedId.Keyboard_RightCtrl, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("LEFT", LedId.Keyboard_ArrowLeft, true, false, 9, 8.75),
            new KeyboardKey("DOWN", LedId.Keyboard_ArrowDown, true, false, 9),
            new KeyboardKey("RIGHT", LedId.Keyboard_ArrowRight, true, false, 9),

            new KeyboardKey("0", LedId.Keyboard_Num0, true, false, 12, 8.75, 0, 65),
            new KeyboardKey(".", LedId.Keyboard_NumPeriodAndDelete, true, true),

            new KeyboardKey("M1", LedId.Keyboard_Programmable1, true, false, 12, 7, 8.75, 29.24),
            new KeyboardKey("M2", LedId.Keyboard_Programmable2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M3", LedId.Keyboard_Programmable3, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M4", LedId.Keyboard_Programmable4, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M5", LedId.Keyboard_Programmable5, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M6", LedId.Keyboard_Programmable6, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M7", LedId.Keyboard_Programmable7, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M8", LedId.Keyboard_Programmable8, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M9", LedId.Keyboard_Programmable9, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M10", LedId.Keyboard_Programmable10, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M11", LedId.Keyboard_Programmable11, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M12", LedId.Keyboard_Programmable12, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M13", LedId.Keyboard_Programmable13, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M14", LedId.Keyboard_Programmable14, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("M15", LedId.Keyboard_Programmable15, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I1", LedId.Keyboard_International1, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I2", LedId.Keyboard_International2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I3", LedId.Keyboard_International3, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I4", LedId.Keyboard_International4, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I5", LedId.Keyboard_International5, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I6", LedId.Keyboard_Lang1, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("I7", LedId.Keyboard_Lang2, true, false, 12, 7, 0, 29.24),
            new KeyboardKey("Logo", LedId.Logo, true, true, 12, 7, 0, 29.24)

            
        };

        private static List<KeyboardKey> Old = new List<KeyboardKey>()
        {
            new KeyboardKey("ESC", LedId.Keyboard_Escape),

            new KeyboardKey("F1", LedId.Keyboard_F1, true, false, 12, 35),
            new KeyboardKey("F2", LedId.Keyboard_F2),
            new KeyboardKey("F3", LedId.Keyboard_F3),
            new KeyboardKey("F4", LedId.Keyboard_F4),

            new KeyboardKey("F5", LedId.Keyboard_F5, true, false, 12, 17.5),
            new KeyboardKey("F6", LedId.Keyboard_F6),
            new KeyboardKey("F7", LedId.Keyboard_F7),
            new KeyboardKey("F8", LedId.Keyboard_F8),

            new KeyboardKey("F9", LedId.Keyboard_F9, true, false, 12, 17.5),
            new KeyboardKey("F10", LedId.Keyboard_F10),
            new KeyboardKey("F11", LedId.Keyboard_F11),
            new KeyboardKey("F12", LedId.Keyboard_F12),

            new KeyboardKey("PRINT", LedId.Keyboard_PrintScreen, true, false, 9, 8.75),
            new KeyboardKey("SCRL\r\nLOCK", LedId.Keyboard_ScrollLock, true, false, 9),
            new KeyboardKey("PAUSE", LedId.Keyboard_PauseBreak, true, true, 9),

            new KeyboardKey("~", LedId.Keyboard_GraveAccentAndTilde, true, false, 12, 7, 8.75),
            new KeyboardKey("1", LedId.Keyboard_1),
            new KeyboardKey("2", LedId.Keyboard_2),
            new KeyboardKey("3", LedId.Keyboard_3),
            new KeyboardKey("4", LedId.Keyboard_4),
            new KeyboardKey("5", LedId.Keyboard_5),
            new KeyboardKey("6", LedId.Keyboard_6),
            new KeyboardKey("7", LedId.Keyboard_7),
            new KeyboardKey("8", LedId.Keyboard_8),
            new KeyboardKey("9", LedId.Keyboard_9),
            new KeyboardKey("0", LedId.Keyboard_0),
            new KeyboardKey("-", LedId.Keyboard_MinusAndUnderscore),
            new KeyboardKey("=", LedId.Keyboard_EqualsAndPlus),
            new KeyboardKey("BACKSPACE", LedId.Keyboard_Backspace, true, false, 12, 7, 0, 65),

            new KeyboardKey("INSERT", LedId.Keyboard_Insert, true, false, 9, 8.75),
            new KeyboardKey("HOME", LedId.Keyboard_Home, true, false, 9),
            new KeyboardKey("PAGE\r\nUP", LedId.Keyboard_PageUp, true, false, 9),

            new KeyboardKey("NUM\r\nLOCK", LedId.Keyboard_NumLock, true, false, 9, 8.75),
            new KeyboardKey("/", LedId.Keyboard_NumSlash),
            new KeyboardKey("*", LedId.Keyboard_NumAsterisk),
            new KeyboardKey("-", LedId.Keyboard_NumMinus, true, true),

            new KeyboardKey("TAB", LedId.Keyboard_Tab, true, false, 12, 7, 0, 47.5),
            new KeyboardKey("Q", LedId.Keyboard_Q),
            new KeyboardKey("W", LedId.Keyboard_W),
            new KeyboardKey("E", LedId.Keyboard_E),
            new KeyboardKey("R", LedId.Keyboard_R),
            new KeyboardKey("T", LedId.Keyboard_T),
            new KeyboardKey("Y", LedId.Keyboard_Y),
            new KeyboardKey("U", LedId.Keyboard_U),
            new KeyboardKey("I", LedId.Keyboard_I),
            new KeyboardKey("O", LedId.Keyboard_O),
            new KeyboardKey("P", LedId.Keyboard_P),
            new KeyboardKey("{", LedId.Keyboard_BracketLeft),
            new KeyboardKey("}", LedId.Keyboard_BracketRight),
            new KeyboardKey("\\", LedId.Keyboard_Backslash, true, false, 12, 7, 0, 47.5),

            new KeyboardKey("DEL", LedId.Keyboard_Delete, true, false, 9, 8.75),
            new KeyboardKey("END", LedId.Keyboard_End, true, false, 9),
            new KeyboardKey("PAGE\r\nDOWN", LedId.Keyboard_PageDown, true, false, 9),

            new KeyboardKey("7", LedId.Keyboard_Num7, true, false, 12, 8.75),
            new KeyboardKey("8", LedId.Keyboard_Num8),
            new KeyboardKey("9", LedId.Keyboard_Num9),
            new KeyboardKey("+", LedId.Keyboard_NumPlus, true, true, 12, 7, 0, 30, 65),

            new KeyboardKey("CAPS\r\nLOCK", LedId.Keyboard_CapsLock, true, false, 9, 7, 0, 56.25),
            new KeyboardKey("A", LedId.Keyboard_A),
            new KeyboardKey("S", LedId.Keyboard_S),
            new KeyboardKey("D", LedId.Keyboard_D),
            new KeyboardKey("F", LedId.Keyboard_F),
            new KeyboardKey("G", LedId.Keyboard_G),
            new KeyboardKey("H", LedId.Keyboard_H),
            new KeyboardKey("J", LedId.Keyboard_J),
            new KeyboardKey("K", LedId.Keyboard_K),
            new KeyboardKey("L", LedId.Keyboard_L),
            new KeyboardKey(":", LedId.Keyboard_SemicolonAndColon),
            new KeyboardKey("\"", LedId.Keyboard_ApostropheAndDoubleQuote),
            new KeyboardKey("ENTER", LedId.Keyboard_Enter, true, false, 12, 7, 0, 73.75),

            new KeyboardKey("4", LedId.Keyboard_Num4, true, false, 12, 122.5),
            new KeyboardKey("5", LedId.Keyboard_Num5),
            new KeyboardKey("6", LedId.Keyboard_Num6, true, true),

            new KeyboardKey("SHIFT", LedId.Keyboard_LeftShift, true, false, 12, 7, 0, 73.75),
            new KeyboardKey("Z", LedId.Keyboard_Z),
            new KeyboardKey("X", LedId.Keyboard_X),
            new KeyboardKey("C", LedId.Keyboard_C),
            new KeyboardKey("V", LedId.Keyboard_V),
            new KeyboardKey("B", LedId.Keyboard_B),
            new KeyboardKey("N", LedId.Keyboard_N),
            new KeyboardKey("M", LedId.Keyboard_M),
            new KeyboardKey("<", LedId.Keyboard_CommaAndLessThan),
            new KeyboardKey(">", LedId.Keyboard_PeriodAndBiggerThan),
            new KeyboardKey("?", LedId.Keyboard_SlashAndQuestionMark),
            new KeyboardKey("SHIFT", LedId.Keyboard_RightShift, true, false, 12, 7, 0, 91.25),

            new KeyboardKey("UP", LedId.Keyboard_ArrowUp, true, false, 9, 43.75),

            new KeyboardKey("1", LedId.Keyboard_Num1, true, false, 12, 43.75),
            new KeyboardKey("2", LedId.Keyboard_Num2),
            new KeyboardKey("3", LedId.Keyboard_Num3),
            new KeyboardKey("ENT", LedId.Keyboard_NumEnter, true, true, 9, 7, 0, 30, 65),

            new KeyboardKey("CTRL", LedId.Keyboard_RightCtrl, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("WIN", LedId.Keyboard_RightGui, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("ALT", LedId.Keyboard_RightAlt, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("SPACE", LedId.Keyboard_Space, true, false, 12, 7, 0, 213.75),
            new KeyboardKey("ALT", LedId.Keyboard_LeftAlt, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("FN", LedId.Keyboard_Function),
            new KeyboardKey("APP", LedId.Keyboard_Application, true, false, 12, 7, 0, 38.75),
            new KeyboardKey("CTRL", LedId.Keyboard_RightCtrl, true, false, 12, 7, 0, 38.75),

            new KeyboardKey("LEFT", LedId.Keyboard_ArrowLeft, true, false, 9, 8.75),
            new KeyboardKey("DOWN", LedId.Keyboard_ArrowDown, true, false, 9),
            new KeyboardKey("RIGHT", LedId.Keyboard_ArrowRight, true, false, 9),

            new KeyboardKey("0", LedId.Keyboard_Num0, true, false, 12, 8.75, 0, 65),
            new KeyboardKey(".", LedId.Keyboard_NumPeriodAndDelete, true, true),
        };

        // Where each light sits, as row and column. A LedId names a place on a US
        // keyboard, so this holds for every layout.
        public static Dictionary<LedId, int[]> QWERTY_Grid = new Dictionary<LedId, int[]>() //row, column
        {
            { LedId.Keyboard_Escape, new int[] { 0, 0 } },
            { LedId.Keyboard_F1, new int[] { 0, 2 } },
            { LedId.Keyboard_F2, new int[] { 0, 3 } },
            { LedId.Keyboard_F3, new int[] { 0, 4 } },
            { LedId.Keyboard_F4, new int[] { 0, 5 } },
            { LedId.Keyboard_F5, new int[] { 0, 7 } },
            { LedId.Keyboard_F6, new int[] { 0, 8 } },
            { LedId.Keyboard_F7, new int[] { 0, 9 } },
            { LedId.Keyboard_F8, new int[] { 0, 10 } },
            { LedId.Keyboard_F9, new int[] { 0, 12 } },
            { LedId.Keyboard_F10, new int[] { 0, 13 } },
            { LedId.Keyboard_F11, new int[] { 0, 14 } },
            { LedId.Keyboard_F12, new int[] { 0, 15 } },
            { LedId.Keyboard_PrintScreen, new int[] { 0, 16 } },
            { LedId.Keyboard_ScrollLock, new int[] { 0, 17 } },
            { LedId.Keyboard_PauseBreak, new int[] { 0, 18 } },

            { LedId.Keyboard_GraveAccentAndTilde, new int[] { 1, 0 } },
            { LedId.Keyboard_1, new int[] { 1, 1 } },
            { LedId.Keyboard_2, new int[] { 1, 2 } },
            { LedId.Keyboard_3, new int[] { 1, 3 } },
            { LedId.Keyboard_4, new int[] { 1, 4 } },
            { LedId.Keyboard_5, new int[] { 1, 5 } },
            { LedId.Keyboard_6, new int[] { 1, 6 } },
            { LedId.Keyboard_7, new int[] { 1, 7 } },
            { LedId.Keyboard_8, new int[] { 1, 8 } },
            { LedId.Keyboard_9, new int[] { 1, 9 } },
            { LedId.Keyboard_0, new int[] { 1, 10 } },
            { LedId.Keyboard_MinusAndUnderscore, new int[] { 1, 11 } },
            { LedId.Keyboard_EqualsAndPlus, new int[] { 1, 12 } },
            { LedId.Keyboard_Backspace, new int[] { 1, 13 } },
            { LedId.Keyboard_Insert, new int[] { 1, 14 } },
            { LedId.Keyboard_Home, new int[] { 1, 15 } },
            { LedId.Keyboard_PageUp, new int[] { 1, 16 } },
            { LedId.Keyboard_NumLock, new int[] { 1, 17 } },
            { LedId.Keyboard_NumSlash, new int[] { 1, 18 } },
            { LedId.Keyboard_NumAsterisk, new int[] { 1, 19 } },
            { LedId.Keyboard_NumMinus, new int[] { 1, 20 } },

            { LedId.Keyboard_Tab, new int[] { 2, 0 } },
            { LedId.Keyboard_Q, new int[] { 2, 1 } },
            { LedId.Keyboard_W, new int[] { 2, 2 } },
            { LedId.Keyboard_E, new int[] { 2, 3 } },
            { LedId.Keyboard_R, new int[] { 2, 4 } },
            { LedId.Keyboard_T, new int[] { 2, 5 } },
            { LedId.Keyboard_Y, new int[] { 2, 6 } },
            { LedId.Keyboard_U, new int[] { 2, 7 } },
            { LedId.Keyboard_I, new int[] { 2, 8 } },
            { LedId.Keyboard_O, new int[] { 2, 9 } },
            { LedId.Keyboard_P, new int[] { 2, 10 } },
            { LedId.Keyboard_BracketLeft, new int[] { 2, 11 } },
            { LedId.Keyboard_BracketRight, new int[] { 2, 12 } },
            { LedId.Keyboard_Backslash, new int[] { 2, 13 } },
            { LedId.Keyboard_Delete, new int[] { 2, 14 } },
            { LedId.Keyboard_End, new int[] { 2, 15 } },
            { LedId.Keyboard_PageDown, new int[] { 2, 16 } },
            { LedId.Keyboard_Num7, new int[] { 2, 17 } },
            { LedId.Keyboard_Num8, new int[] { 2, 18 } },
            { LedId.Keyboard_Num9, new int[] { 2, 19 } },

            { LedId.Keyboard_CapsLock, new int[] { 3, 0 } },
            { LedId.Keyboard_A, new int[] { 3, 1 } },
            { LedId.Keyboard_S, new int[] { 3, 2 } },
            { LedId.Keyboard_D, new int[] { 3, 3 } },
            { LedId.Keyboard_F, new int[] { 3, 4 } },
            { LedId.Keyboard_G, new int[] { 3, 5 } },
            { LedId.Keyboard_H, new int[] { 3, 6 } },
            { LedId.Keyboard_J, new int[] { 3, 7 } },
            { LedId.Keyboard_K, new int[] { 3, 8 } },
            { LedId.Keyboard_L, new int[] { 3, 9 } },
            { LedId.Keyboard_SemicolonAndColon, new int[] { 3, 10 } },
            { LedId.Keyboard_ApostropheAndDoubleQuote, new int[] { 3, 11 } },
            { LedId.Keyboard_Enter, new int[] { 3, 13 } },
            { LedId.Keyboard_Num4, new int[] { 3, 17 } },
            { LedId.Keyboard_Num5, new int[] { 3, 18 } },
            { LedId.Keyboard_Num6, new int[] { 3, 19 } },
            { LedId.Keyboard_NumPlus, new int[] { 3, 20 } },

            { LedId.Keyboard_LeftShift, new int[] { 4, 0 } },
            { LedId.Keyboard_Z, new int[] { 4, 2 } },
            { LedId.Keyboard_X, new int[] { 4, 3 } },
            { LedId.Keyboard_C, new int[] { 4, 4 } },
            { LedId.Keyboard_V, new int[] { 4, 5 } },
            { LedId.Keyboard_B, new int[] { 4, 6 } },
            { LedId.Keyboard_N, new int[] { 4, 7 } },
            { LedId.Keyboard_M, new int[] { 4, 8 } },
            { LedId.Keyboard_CommaAndLessThan, new int[] { 4, 9 } },
            { LedId.Keyboard_PeriodAndBiggerThan, new int[] { 4, 10 } },
            { LedId.Keyboard_SlashAndQuestionMark, new int[] { 4, 11 } },
            { LedId.Keyboard_RightShift, new int[] { 4, 13 } },
            { LedId.Keyboard_ArrowUp, new int[] { 4, 15 } },
            { LedId.Keyboard_Num1, new int[] { 4, 17 } },
            { LedId.Keyboard_Num2, new int[] { 4, 18 } },
            { LedId.Keyboard_Num3, new int[] { 4, 19 } },

            { LedId.Keyboard_LeftCtrl, new int[] { 5, 0 } },
            { LedId.Keyboard_LeftGui, new int[] { 5, 1 } },
            { LedId.Keyboard_LeftAlt, new int[] { 5, 3 } },
            { LedId.Keyboard_Space, new int[] { 5, 6 } },
            { LedId.Keyboard_RightAlt, new int[] { 5, 10 } },
            { LedId.Keyboard_RightGui, new int[] { 5, 11 } },
            { LedId.Keyboard_Application, new int[] { 5, 12 } },
            { LedId.Keyboard_RightCtrl, new int[] { 5, 13 } },
            { LedId.Keyboard_ArrowLeft, new int[] { 5, 14 } },
            { LedId.Keyboard_ArrowDown, new int[] { 5, 15 } },
            { LedId.Keyboard_ArrowRight, new int[] { 5, 16 } },
            { LedId.Keyboard_Num0, new int[] { 5, 17 } },
            { LedId.Keyboard_NumPeriodAndDelete, new int[] { 5, 19 } },
            { LedId.Keyboard_NumEnter, new int[] { 5, 20 } }

        };
    }
}
