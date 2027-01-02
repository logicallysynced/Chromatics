using RGB.NET.Core;
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Chromatics.Helpers
{
    public static class LedKeyHelper
    {
        // Single source-of-truth mapping from LedId to display name.
        // Entries that share a display name (NonUsTilde/GraveAccentAndTilde, etc.)
        // are ordered so the canonical LedId appears first - _keyToLedId picks the
        // first occurrence when building the reverse map, preserving the original
        // HotbarKeyToLedIdConverter behaviour.
        // Ordered source-of-truth. The reverse map's GroupBy relies on insertion-order
        // enumeration (so "M1" resolves to Macro1 rather than the aliased Programmable1),
        // which FrozenDictionary does not guarantee - so the raw Dictionary is retained.
        private static readonly Dictionary<LedId, string> _ledIdToKeyRaw = new Dictionary<LedId, string>
        {
            { LedId.Keyboard_Escape, "Escape" },
            { LedId.Keyboard_F1, "F1" },
            { LedId.Keyboard_F2, "F2" },
            { LedId.Keyboard_F3, "F3" },
            { LedId.Keyboard_F4, "F4" },
            { LedId.Keyboard_F5, "F5" },
            { LedId.Keyboard_F6, "F6" },
            { LedId.Keyboard_F7, "F7" },
            { LedId.Keyboard_F8, "F8" },
            { LedId.Keyboard_F9, "F9" },
            { LedId.Keyboard_F10, "F10" },
            { LedId.Keyboard_F11, "F11" },
            { LedId.Keyboard_F12, "F12" },
            { LedId.Keyboard_GraveAccentAndTilde, "`" },   // canonical for "`"
            { LedId.Keyboard_1, "1" },
            { LedId.Keyboard_2, "2" },
            { LedId.Keyboard_3, "3" },
            { LedId.Keyboard_4, "4" },
            { LedId.Keyboard_5, "5" },
            { LedId.Keyboard_6, "6" },
            { LedId.Keyboard_7, "7" },
            { LedId.Keyboard_8, "8" },
            { LedId.Keyboard_9, "9" },
            { LedId.Keyboard_0, "0" },
            { LedId.Keyboard_MinusAndUnderscore, "-" },
            { LedId.Keyboard_EqualsAndPlus, "=" },
            { LedId.Keyboard_Backspace, "Backspace" },
            { LedId.Keyboard_Tab, "Tab" },
            { LedId.Keyboard_Q, "Q" },
            { LedId.Keyboard_W, "W" },
            { LedId.Keyboard_E, "E" },
            { LedId.Keyboard_R, "R" },
            { LedId.Keyboard_T, "T" },
            { LedId.Keyboard_Y, "Y" },
            { LedId.Keyboard_U, "U" },
            { LedId.Keyboard_I, "I" },
            { LedId.Keyboard_O, "O" },
            { LedId.Keyboard_P, "P" },
            { LedId.Keyboard_BracketLeft, "[" },
            { LedId.Keyboard_BracketRight, "]" },
            { LedId.Keyboard_Backslash, @"\" },             // canonical for "\"
            { LedId.Keyboard_Enter, "Enter" },              // canonical for "Enter"
            { LedId.Keyboard_CapsLock, "Caps Lock" },
            { LedId.Keyboard_A, "A" },
            { LedId.Keyboard_S, "S" },
            { LedId.Keyboard_D, "D" },
            { LedId.Keyboard_F, "F" },
            { LedId.Keyboard_G, "G" },
            { LedId.Keyboard_H, "H" },
            { LedId.Keyboard_J, "J" },
            { LedId.Keyboard_K, "K" },
            { LedId.Keyboard_L, "L" },
            { LedId.Keyboard_SemicolonAndColon, ";" },
            { LedId.Keyboard_ApostropheAndDoubleQuote, "'" },
            { LedId.Keyboard_NonUsTilde, "`" },             // alias; reverse map uses GraveAccentAndTilde
            { LedId.Keyboard_LeftShift, "Left Shift" },
            { LedId.Keyboard_NonUsBackslash, @"\" },        // alias; reverse map uses Backslash
            { LedId.Keyboard_Z, "Z" },
            { LedId.Keyboard_X, "X" },
            { LedId.Keyboard_C, "C" },
            { LedId.Keyboard_V, "V" },
            { LedId.Keyboard_B, "B" },
            { LedId.Keyboard_N, "N" },
            { LedId.Keyboard_M, "M" },
            { LedId.Keyboard_CommaAndLessThan, "," },
            { LedId.Keyboard_PeriodAndBiggerThan, "." },
            { LedId.Keyboard_SlashAndQuestionMark, "/" },
            { LedId.Keyboard_RightShift, "Right Shift" },
            { LedId.Keyboard_LeftCtrl, "Left Ctrl" },
            { LedId.Keyboard_LeftGui, "Left Gui" },
            { LedId.Keyboard_LeftAlt, "Left Alt" },
            { LedId.Keyboard_Lang2, "Lang2" },
            { LedId.Keyboard_Space, "Space" },
            { LedId.Keyboard_Lang1, "Lang1" },
            { LedId.Keyboard_RightAlt, "Right Alt" },
            { LedId.Keyboard_RightGui, "Right Gui" },
            { LedId.Keyboard_Application, "Application" },
            { LedId.Keyboard_RightCtrl, "Right Ctrl" },
            { LedId.Keyboard_International1, "International1" },
            { LedId.Keyboard_International2, "International2" },
            { LedId.Keyboard_International3, "International3" },
            { LedId.Keyboard_International5, "International5" },
            { LedId.Keyboard_International4, "International4" },
            { LedId.Keyboard_PrintScreen, "Print Screen" },
            { LedId.Keyboard_ScrollLock, "Scroll Lock" },
            { LedId.Keyboard_PauseBreak, "Pause" },
            { LedId.Keyboard_Insert, "Insert" },
            { LedId.Keyboard_Home, "Home" },
            { LedId.Keyboard_PageUp, "Page Up" },
            { LedId.Keyboard_Delete, "Delete" },
            { LedId.Keyboard_End, "End" },
            { LedId.Keyboard_PageDown, "Page Down" },
            { LedId.Keyboard_ArrowUp, "↑" },
            { LedId.Keyboard_ArrowLeft, "←" },
            { LedId.Keyboard_ArrowDown, "↓" },
            { LedId.Keyboard_ArrowRight, "→" },
            { LedId.Keyboard_NumLock, "Num Lock" },
            { LedId.Keyboard_NumSlash, "NUM/" },
            { LedId.Keyboard_NumAsterisk, "NUM*" },
            { LedId.Keyboard_NumMinus, "NUM-" },
            { LedId.Keyboard_Num7, "NUM7" },
            { LedId.Keyboard_Num8, "NUM8" },
            { LedId.Keyboard_Num9, "NUM9" },
            { LedId.Keyboard_NumComma, "NUM," },
            { LedId.Keyboard_NumPlus, "NUM+" },
            { LedId.Keyboard_Num4, "NUM4" },
            { LedId.Keyboard_Num5, "NUM5" },
            { LedId.Keyboard_Num6, "NUM6" },
            { LedId.Keyboard_Num1, "NUM1" },
            { LedId.Keyboard_Num2, "NUM2" },
            { LedId.Keyboard_Num3, "NUM3" },
            { LedId.Keyboard_NumEnter, "Enter" },           // alias; reverse map uses Keyboard_Enter
            { LedId.Keyboard_Num0, "NUM0" },
            { LedId.Keyboard_Num00, "NUM00" },
            { LedId.Keyboard_Function, "Function" },
            { LedId.Keyboard_NumPeriodAndDelete, "Num." },
            { LedId.Keyboard_MediaMute, "Media Mute" },
            { LedId.Keyboard_MediaVolumeDown, "Media VolumeDown" },
            { LedId.Keyboard_MediaVolumeUp, "Media VolumeUp" },
            { LedId.Keyboard_MediaStop, "Media Stop" },
            { LedId.Keyboard_MediaPreviousTrack, "Media Previous Track" },
            { LedId.Keyboard_MediaPlay, "Media Play" },
            { LedId.Keyboard_MediaNextTrack, "Media Next Track" },
            { LedId.Keyboard_WinLock, "Win Lock" },
            { LedId.Keyboard_Macro1, "M1" },               // canonical for "M1"
            { LedId.Keyboard_Macro2, "M2" },
            { LedId.Keyboard_Macro3, "M3" },
            { LedId.Keyboard_Macro4, "M4" },
            { LedId.Keyboard_Macro5, "M5" },
            { LedId.Keyboard_Programmable1, "M1" },        // aliases; reverse map uses Macro1-5
            { LedId.Keyboard_Programmable2, "M2" },
            { LedId.Keyboard_Programmable3, "M3" },
            { LedId.Keyboard_Programmable4, "M4" },
            { LedId.Keyboard_Programmable5, "M5" },
        };

        // Frozen for faster TryGetValue on the hot path (preview ticks).
        private static readonly FrozenDictionary<LedId, string> _ledIdToKey = _ledIdToKeyRaw.ToFrozenDictionary();

        // Reverse map derived from the ordered raw source. For keys that share a display name
        // (e.g. GraveAccentAndTilde and NonUsTilde both show "`") the first entry
        // in _ledIdToKeyRaw wins, preserving the original HotbarKeyToLedIdConverter behaviour.
        private static readonly FrozenDictionary<string, LedId> _keyToLedId =
            _ledIdToKeyRaw
                .GroupBy(kv => kv.Value)
                .ToDictionary(g => g.Key, g => g.First().Key)
                .ToFrozenDictionary();

        public static string LedIdToHotbarKeyConverter(LedId led) =>
            _ledIdToKey.TryGetValue(led, out var key) ? key : "Unknown";

        public static LedId HotbarKeyToLedIdConverter(string key) =>
            _keyToLedId.TryGetValue(key, out var led) ? led : LedId.Unknown1;

        // By place, so these are the movement keys on every layout (ZQSD on AZERTY).
        public static Dictionary<int, LedId> DefaultKeys_ReactiveWeather = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_W },
            { 2, LedId.Keyboard_A },
            { 3, LedId.Keyboard_S },
            { 4, LedId.Keyboard_D },
            { 5, LedId.Keyboard_LeftShift },
            { 6, LedId.Keyboard_LeftCtrl },
            { 7, LedId.Keyboard_LeftAlt }
        };

        // What versions before 4.5.43 gave AZERTY. It lit W, A, S and D, not the movement keys.
        public static Dictionary<int, LedId> OldDefaultKeys_ReactiveWeather_AZERTY = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_Z },
            { 2, LedId.Keyboard_Q },
            { 3, LedId.Keyboard_S },
            { 4, LedId.Keyboard_D },
            { 5, LedId.Keyboard_LeftShift },
            { 6, LedId.Keyboard_LeftCtrl },
            { 7, LedId.Keyboard_LeftAlt }
        };

        public static Dictionary<int, LedId> DefaultKeys_Keybinds = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_GraveAccentAndTilde },
            { 2, LedId.Keyboard_1 },
            { 3, LedId.Keyboard_2 },
            { 4, LedId.Keyboard_3 },
            { 5, LedId.Keyboard_4 },
            { 6, LedId.Keyboard_5 },
            { 7, LedId.Keyboard_6 },
            { 8, LedId.Keyboard_7 },
            { 9, LedId.Keyboard_8 },
            { 10, LedId.Keyboard_9 },
            { 11, LedId.Keyboard_0 },
            { 12, LedId.Keyboard_MinusAndUnderscore },
            { 13, LedId.Keyboard_EqualsAndPlus },
            { 14, LedId.Keyboard_Num0 },
            { 15, LedId.Keyboard_Num1 },
            { 16, LedId.Keyboard_Num2 },
            { 17, LedId.Keyboard_Num3 },
            { 18, LedId.Keyboard_Num4 },
            { 19, LedId.Keyboard_Num5 },
            { 20, LedId.Keyboard_Num6 },
            { 21, LedId.Keyboard_Num7 },
            { 22, LedId.Keyboard_Num8 },
            { 23, LedId.Keyboard_Num9 }
        };

        public static Dictionary<int, LedId> DefaultKeys_HP = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_F1 },
            { 2, LedId.Keyboard_F2 },
            { 3, LedId.Keyboard_F3 },
            { 4, LedId.Keyboard_F4 }
        };

        public static Dictionary<int, LedId> DefaultKeys_MP = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_F9 },
            { 2, LedId.Keyboard_F10 },
            { 3, LedId.Keyboard_F11 },
            { 4, LedId.Keyboard_F12 }
        };

        public static Dictionary<int, LedId> DefaultKeys_TargetHP = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_F5 },
            { 2, LedId.Keyboard_F6 },
            { 3, LedId.Keyboard_F7 },
            { 4, LedId.Keyboard_F8 }
        };

        public static Dictionary<int, LedId> DefaultKeys_Castbar = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_F1 },
            { 2, LedId.Keyboard_F2 },
            { 3, LedId.Keyboard_F3 },
            { 4, LedId.Keyboard_F4 },
            { 5, LedId.Keyboard_F5 },
            { 6, LedId.Keyboard_F6 },
            { 7, LedId.Keyboard_F7 },
            { 8, LedId.Keyboard_F8 },
            { 9, LedId.Keyboard_F9 },
            { 10, LedId.Keyboard_F10 },
            { 11, LedId.Keyboard_F11 },
            { 12, LedId.Keyboard_F12 }
        };

        public static Dictionary<int, LedId> DefaultKeys_Enmity = new Dictionary<int, LedId>()
        {
            { 1, LedId.Keyboard_NumLock },
            { 2, LedId.Keyboard_NumSlash },
            { 3, LedId.Keyboard_NumAsterisk },
            { 4, LedId.Keyboard_NumMinus }
        };
    }
}
