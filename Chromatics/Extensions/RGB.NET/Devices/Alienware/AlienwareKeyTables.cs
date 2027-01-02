using RGB.NET.Core;
using System.Collections.Generic;

namespace Chromatics.Extensions.RGB.NET.Devices.Alienware
{
    /// <summary>
    /// Which light sits under which key, for the keyboards where that is known.
    /// A light's number is its place in the key matrix: laptops count 20 a row
    /// from the top left, desktop keyboards 8 a column from the top right. The
    /// numbers come from the layouts of alienfx-tools (MIT), all for US keyboards.
    /// </summary>
    internal static class AlienwareKeyTables
    {
        // Wide keys have more than one light on some laptops. The firmware
        // ignores lights that a model does not have.
        private static readonly Dictionary<byte, byte[]> _sameKey = new()
        {
            [34] = [35],        // Backspace
            [60] = [61],        // Caps lock
            [79] = [59],        // Numpad plus
            [80] = [81],        // Left shift
            [99] = [119],       // Numpad enter
            [102] = [103],      // Left windows
            [105] = [106, 107], // Space
            [116] = [117],      // Numpad 0
        };

        // The two keys that only European laptops have. The layouts leave these
        // places in the key matrix empty.
        private static readonly (LedId, byte)[] _isoKeys = [(LedId.Keyboard_NonUsTilde, 73), (LedId.Keyboard_NonUsBackslash, 82)];

        /// <summary>Null for a keyboard whose lights nobody has written down.</summary>
        public static IReadOnlyList<(LedId Key, byte Light)> Find(int vendorId, int productId) => (vendorId, productId) switch
        {
            (0x0D62, 0x0A1C) => [.. NotebookWithPageKeys, .. _isoKeys],                     // m15 R3, R4
            (0x0D62, 0x1A1C or 0x2A1C) => [.. NotebookWithMacroKeys, .. _isoKeys],          // Area-51m, m17 R3, R4
            (0x0D62, 0xAAB0 or 0xAAB1 or 0xBAB0) => [.. NotebookWithNumpad, .. _isoKeys],   // m18
            (0x0D62, 0xCABC or 0xCCBC or 0xD2B0 or 0xD2B1 or 0xDABC) => [.. Notebook, .. _isoKeys], // x15, x17, G16, m16, m17 R5
            (0x04F2, 0x1830) => Aw510K,
            (0x04F2, 0x1968) => Aw410K,
            _ => null,
        };

        /// <summary>The other lights under the same laptop key.</summary>
        public static IReadOnlyList<byte> MoreUnder(byte light) => _sameKey.GetValueOrDefault(light, []);

        private static readonly (LedId, byte)[] Notebook =
        [
            (LedId.Keyboard_Escape, 0), (LedId.Keyboard_F1, 1), (LedId.Keyboard_F2, 2), (LedId.Keyboard_F3, 3), (LedId.Keyboard_F4, 4),
            (LedId.Keyboard_F5, 5), (LedId.Keyboard_F6, 6), (LedId.Keyboard_F7, 7), (LedId.Keyboard_F8, 8), (LedId.Keyboard_F9, 9),
            (LedId.Keyboard_F10, 10), (LedId.Keyboard_F11, 11), (LedId.Keyboard_F12, 12), (LedId.Keyboard_Home, 13), (LedId.Keyboard_End, 14),
            (LedId.Keyboard_Delete, 15), (LedId.Keyboard_MediaMute, 16), (LedId.Keyboard_MediaVolumeDown, 17), (LedId.Keyboard_MediaVolumeUp, 18),
            (LedId.Keyboard_Custom1, 19), (LedId.Keyboard_GraveAccentAndTilde, 20), (LedId.Keyboard_1, 21), (LedId.Keyboard_2, 22),
            (LedId.Keyboard_3, 23), (LedId.Keyboard_4, 24), (LedId.Keyboard_5, 25), (LedId.Keyboard_6, 26), (LedId.Keyboard_7, 27),
            (LedId.Keyboard_8, 28), (LedId.Keyboard_9, 29), (LedId.Keyboard_0, 30), (LedId.Keyboard_MinusAndUnderscore, 31),
            (LedId.Keyboard_EqualsAndPlus, 32), (LedId.Keyboard_Backspace, 34), (LedId.Keyboard_Tab, 40), (LedId.Keyboard_Q, 42),
            (LedId.Keyboard_W, 43), (LedId.Keyboard_E, 44), (LedId.Keyboard_R, 45), (LedId.Keyboard_T, 46), (LedId.Keyboard_Y, 47),
            (LedId.Keyboard_U, 48), (LedId.Keyboard_I, 49), (LedId.Keyboard_O, 50), (LedId.Keyboard_P, 51), (LedId.Keyboard_BracketLeft, 52),
            (LedId.Keyboard_BracketRight, 53), (LedId.Keyboard_Backslash, 55), (LedId.Keyboard_CapsLock, 60), (LedId.Keyboard_A, 62),
            (LedId.Keyboard_S, 63), (LedId.Keyboard_D, 64), (LedId.Keyboard_F, 65), (LedId.Keyboard_G, 66), (LedId.Keyboard_H, 67),
            (LedId.Keyboard_J, 68), (LedId.Keyboard_K, 69), (LedId.Keyboard_L, 70), (LedId.Keyboard_SemicolonAndColon, 71),
            (LedId.Keyboard_ApostropheAndDoubleQuote, 72), (LedId.Keyboard_Enter, 74), (LedId.Keyboard_LeftShift, 80), (LedId.Keyboard_Z, 83),
            (LedId.Keyboard_X, 84), (LedId.Keyboard_C, 85), (LedId.Keyboard_V, 86), (LedId.Keyboard_B, 87), (LedId.Keyboard_N, 88),
            (LedId.Keyboard_M, 89), (LedId.Keyboard_CommaAndLessThan, 90), (LedId.Keyboard_PeriodAndBiggerThan, 91),
            (LedId.Keyboard_SlashAndQuestionMark, 92), (LedId.Keyboard_RightShift, 94), (LedId.Keyboard_LeftCtrl, 100),
            (LedId.Keyboard_Function, 101), (LedId.Keyboard_LeftGui, 102), (LedId.Keyboard_LeftAlt, 104), (LedId.Keyboard_Space, 105),
            (LedId.Keyboard_WinLock, 109), (LedId.Keyboard_RightAlt, 111), (LedId.Keyboard_RightCtrl, 112), (LedId.Keyboard_ArrowUp, 114),
            (LedId.Keyboard_ArrowLeft, 133), (LedId.Keyboard_ArrowDown, 134), (LedId.Keyboard_ArrowRight, 135),
        ];

        private static readonly (LedId, byte)[] NotebookWithPageKeys =
        [
            (LedId.Keyboard_Escape, 0), (LedId.Keyboard_F1, 1), (LedId.Keyboard_F2, 2), (LedId.Keyboard_F3, 3), (LedId.Keyboard_F4, 4),
            (LedId.Keyboard_F5, 5), (LedId.Keyboard_F6, 6), (LedId.Keyboard_F7, 7), (LedId.Keyboard_F8, 8), (LedId.Keyboard_F9, 9),
            (LedId.Keyboard_F10, 10), (LedId.Keyboard_F11, 11), (LedId.Keyboard_F12, 12), (LedId.Keyboard_Home, 13), (LedId.Keyboard_End, 14),
            (LedId.Keyboard_Delete, 15), (LedId.Keyboard_GraveAccentAndTilde, 20), (LedId.Keyboard_1, 21), (LedId.Keyboard_2, 22),
            (LedId.Keyboard_3, 23), (LedId.Keyboard_4, 24), (LedId.Keyboard_5, 25), (LedId.Keyboard_6, 26), (LedId.Keyboard_7, 27),
            (LedId.Keyboard_8, 28), (LedId.Keyboard_9, 29), (LedId.Keyboard_0, 30), (LedId.Keyboard_MinusAndUnderscore, 31),
            (LedId.Keyboard_EqualsAndPlus, 32), (LedId.Keyboard_Backspace, 34), (LedId.Keyboard_Tab, 40), (LedId.Keyboard_Q, 42),
            (LedId.Keyboard_W, 43), (LedId.Keyboard_E, 44), (LedId.Keyboard_R, 45), (LedId.Keyboard_T, 46), (LedId.Keyboard_Y, 47),
            (LedId.Keyboard_U, 48), (LedId.Keyboard_I, 49), (LedId.Keyboard_O, 50), (LedId.Keyboard_P, 51), (LedId.Keyboard_BracketLeft, 52),
            (LedId.Keyboard_BracketRight, 53), (LedId.Keyboard_Backslash, 55), (LedId.Keyboard_CapsLock, 60), (LedId.Keyboard_A, 62),
            (LedId.Keyboard_S, 63), (LedId.Keyboard_D, 64), (LedId.Keyboard_F, 65), (LedId.Keyboard_G, 66), (LedId.Keyboard_H, 67),
            (LedId.Keyboard_J, 68), (LedId.Keyboard_K, 69), (LedId.Keyboard_L, 70), (LedId.Keyboard_SemicolonAndColon, 71),
            (LedId.Keyboard_ApostropheAndDoubleQuote, 72), (LedId.Keyboard_Enter, 74), (LedId.Keyboard_LeftShift, 80), (LedId.Keyboard_Z, 83),
            (LedId.Keyboard_X, 84), (LedId.Keyboard_C, 85), (LedId.Keyboard_V, 86), (LedId.Keyboard_B, 87), (LedId.Keyboard_N, 88),
            (LedId.Keyboard_M, 89), (LedId.Keyboard_CommaAndLessThan, 90), (LedId.Keyboard_PeriodAndBiggerThan, 91),
            (LedId.Keyboard_SlashAndQuestionMark, 92), (LedId.Keyboard_RightShift, 94), (LedId.Keyboard_LeftCtrl, 100),
            (LedId.Keyboard_Function, 101), (LedId.Keyboard_LeftGui, 102), (LedId.Keyboard_LeftAlt, 104), (LedId.Keyboard_Space, 105),
            (LedId.Keyboard_RightAlt, 111), (LedId.Keyboard_RightCtrl, 112), (LedId.Keyboard_PageUp, 113), (LedId.Keyboard_ArrowUp, 114),
            (LedId.Keyboard_PageDown, 115), (LedId.Keyboard_ArrowLeft, 133), (LedId.Keyboard_ArrowDown, 134), (LedId.Keyboard_ArrowRight, 135),
        ];

        private static readonly (LedId, byte)[] NotebookWithNumpad =
        [
            (LedId.Keyboard_Escape, 0), (LedId.Keyboard_F1, 1), (LedId.Keyboard_F2, 2), (LedId.Keyboard_F3, 3), (LedId.Keyboard_F4, 4),
            (LedId.Keyboard_F5, 5), (LedId.Keyboard_F6, 6), (LedId.Keyboard_F7, 7), (LedId.Keyboard_F8, 8), (LedId.Keyboard_F9, 9),
            (LedId.Keyboard_F10, 10), (LedId.Keyboard_F11, 11), (LedId.Keyboard_F12, 12), (LedId.Keyboard_Home, 13), (LedId.Keyboard_End, 14),
            (LedId.Keyboard_Delete, 15), (LedId.Keyboard_MediaMute, 16), (LedId.Keyboard_MediaVolumeDown, 17), (LedId.Keyboard_MediaVolumeUp, 18),
            (LedId.Keyboard_Custom1, 19), (LedId.Keyboard_GraveAccentAndTilde, 20), (LedId.Keyboard_1, 21), (LedId.Keyboard_2, 22),
            (LedId.Keyboard_3, 23), (LedId.Keyboard_4, 24), (LedId.Keyboard_5, 25), (LedId.Keyboard_6, 26), (LedId.Keyboard_7, 27),
            (LedId.Keyboard_8, 28), (LedId.Keyboard_9, 29), (LedId.Keyboard_0, 30), (LedId.Keyboard_MinusAndUnderscore, 31),
            (LedId.Keyboard_EqualsAndPlus, 32), (LedId.Keyboard_Backspace, 34), (LedId.Keyboard_NumLock, 36), (LedId.Keyboard_NumSlash, 37),
            (LedId.Keyboard_NumAsterisk, 38), (LedId.Keyboard_NumMinus, 39), (LedId.Keyboard_Tab, 40), (LedId.Keyboard_Q, 42), (LedId.Keyboard_W, 43),
            (LedId.Keyboard_E, 44), (LedId.Keyboard_R, 45), (LedId.Keyboard_T, 46), (LedId.Keyboard_Y, 47), (LedId.Keyboard_U, 48),
            (LedId.Keyboard_I, 49), (LedId.Keyboard_O, 50), (LedId.Keyboard_P, 51), (LedId.Keyboard_BracketLeft, 52),
            (LedId.Keyboard_BracketRight, 53), (LedId.Keyboard_Backslash, 55), (LedId.Keyboard_Num7, 56), (LedId.Keyboard_Num8, 57),
            (LedId.Keyboard_Num9, 58), (LedId.Keyboard_CapsLock, 60), (LedId.Keyboard_A, 62), (LedId.Keyboard_S, 63), (LedId.Keyboard_D, 64),
            (LedId.Keyboard_F, 65), (LedId.Keyboard_G, 66), (LedId.Keyboard_H, 67), (LedId.Keyboard_J, 68), (LedId.Keyboard_K, 69),
            (LedId.Keyboard_L, 70), (LedId.Keyboard_SemicolonAndColon, 71), (LedId.Keyboard_ApostropheAndDoubleQuote, 72), (LedId.Keyboard_Enter, 74),
            (LedId.Keyboard_Num4, 76), (LedId.Keyboard_Num5, 77), (LedId.Keyboard_Num6, 78), (LedId.Keyboard_NumPlus, 79),
            (LedId.Keyboard_LeftShift, 80), (LedId.Keyboard_Z, 83), (LedId.Keyboard_X, 84), (LedId.Keyboard_C, 85), (LedId.Keyboard_V, 86),
            (LedId.Keyboard_B, 87), (LedId.Keyboard_N, 88), (LedId.Keyboard_M, 89), (LedId.Keyboard_CommaAndLessThan, 90),
            (LedId.Keyboard_PeriodAndBiggerThan, 91), (LedId.Keyboard_SlashAndQuestionMark, 92), (LedId.Keyboard_RightShift, 94),
            (LedId.Keyboard_Num1, 96), (LedId.Keyboard_Num2, 97), (LedId.Keyboard_Num3, 98), (LedId.Keyboard_NumEnter, 99),
            (LedId.Keyboard_LeftCtrl, 100), (LedId.Keyboard_Function, 101), (LedId.Keyboard_LeftGui, 102), (LedId.Keyboard_LeftAlt, 104),
            (LedId.Keyboard_Space, 105), (LedId.Keyboard_WinLock, 109), (LedId.Keyboard_RightAlt, 111), (LedId.Keyboard_RightCtrl, 112),
            (LedId.Keyboard_ArrowUp, 114), (LedId.Keyboard_Num0, 116), (LedId.Keyboard_NumPeriodAndDelete, 118), (LedId.Keyboard_ArrowLeft, 133),
            (LedId.Keyboard_ArrowDown, 134), (LedId.Keyboard_ArrowRight, 135),
        ];

        private static readonly (LedId, byte)[] NotebookWithMacroKeys =
        [
            (LedId.Keyboard_Escape, 0), (LedId.Keyboard_F1, 1), (LedId.Keyboard_F2, 2), (LedId.Keyboard_F3, 3), (LedId.Keyboard_F4, 4),
            (LedId.Keyboard_F5, 5), (LedId.Keyboard_F6, 6), (LedId.Keyboard_F7, 7), (LedId.Keyboard_F8, 8), (LedId.Keyboard_F9, 9),
            (LedId.Keyboard_F10, 10), (LedId.Keyboard_F11, 11), (LedId.Keyboard_F12, 12), (LedId.Keyboard_Home, 13), (LedId.Keyboard_End, 14),
            (LedId.Keyboard_Delete, 15), (LedId.Keyboard_Macro1, 16), (LedId.Keyboard_Macro2, 17), (LedId.Keyboard_Macro3, 18),
            (LedId.Keyboard_Macro4, 19), (LedId.Keyboard_GraveAccentAndTilde, 20), (LedId.Keyboard_1, 21), (LedId.Keyboard_2, 22),
            (LedId.Keyboard_3, 23), (LedId.Keyboard_4, 24), (LedId.Keyboard_5, 25), (LedId.Keyboard_6, 26), (LedId.Keyboard_7, 27),
            (LedId.Keyboard_8, 28), (LedId.Keyboard_9, 29), (LedId.Keyboard_0, 30), (LedId.Keyboard_MinusAndUnderscore, 31),
            (LedId.Keyboard_EqualsAndPlus, 32), (LedId.Keyboard_Backspace, 34), (LedId.Keyboard_NumLock, 36), (LedId.Keyboard_NumSlash, 37),
            (LedId.Keyboard_NumAsterisk, 38), (LedId.Keyboard_NumMinus, 39), (LedId.Keyboard_Tab, 40), (LedId.Keyboard_Q, 42), (LedId.Keyboard_W, 43),
            (LedId.Keyboard_E, 44), (LedId.Keyboard_R, 45), (LedId.Keyboard_T, 46), (LedId.Keyboard_Y, 47), (LedId.Keyboard_U, 48),
            (LedId.Keyboard_I, 49), (LedId.Keyboard_O, 50), (LedId.Keyboard_P, 51), (LedId.Keyboard_BracketLeft, 52),
            (LedId.Keyboard_BracketRight, 53), (LedId.Keyboard_Backslash, 55), (LedId.Keyboard_Num7, 56), (LedId.Keyboard_Num8, 57),
            (LedId.Keyboard_Num9, 58), (LedId.Keyboard_CapsLock, 60), (LedId.Keyboard_A, 62), (LedId.Keyboard_S, 63), (LedId.Keyboard_D, 64),
            (LedId.Keyboard_F, 65), (LedId.Keyboard_G, 66), (LedId.Keyboard_H, 67), (LedId.Keyboard_J, 68), (LedId.Keyboard_K, 69),
            (LedId.Keyboard_L, 70), (LedId.Keyboard_SemicolonAndColon, 71), (LedId.Keyboard_ApostropheAndDoubleQuote, 72), (LedId.Keyboard_Enter, 74),
            (LedId.Keyboard_Num4, 76), (LedId.Keyboard_Num5, 77), (LedId.Keyboard_Num6, 78), (LedId.Keyboard_NumPlus, 79),
            (LedId.Keyboard_LeftShift, 80), (LedId.Keyboard_Z, 83), (LedId.Keyboard_X, 84), (LedId.Keyboard_C, 85), (LedId.Keyboard_V, 86),
            (LedId.Keyboard_B, 87), (LedId.Keyboard_N, 88), (LedId.Keyboard_M, 89), (LedId.Keyboard_CommaAndLessThan, 90),
            (LedId.Keyboard_PeriodAndBiggerThan, 91), (LedId.Keyboard_SlashAndQuestionMark, 92), (LedId.Keyboard_RightShift, 94),
            (LedId.Keyboard_Num1, 96), (LedId.Keyboard_Num2, 97), (LedId.Keyboard_Num3, 98), (LedId.Keyboard_NumEnter, 99),
            (LedId.Keyboard_LeftCtrl, 100), (LedId.Keyboard_Function, 101), (LedId.Keyboard_LeftGui, 102), (LedId.Keyboard_LeftAlt, 104),
            (LedId.Keyboard_Space, 105), (LedId.Keyboard_RightAlt, 111), (LedId.Keyboard_RightCtrl, 112), (LedId.Keyboard_PageUp, 113),
            (LedId.Keyboard_ArrowUp, 114), (LedId.Keyboard_PageDown, 115), (LedId.Keyboard_Num0, 116), (LedId.Keyboard_NumPeriodAndDelete, 118),
            (LedId.Keyboard_ArrowLeft, 133), (LedId.Keyboard_ArrowDown, 134), (LedId.Keyboard_ArrowRight, 135),
        ];

        private static readonly (LedId, byte)[] Aw410K =
        [
            (LedId.Keyboard_NumMinus, 1), (LedId.Keyboard_NumPlus, 3), (LedId.Keyboard_NumEnter, 5), (LedId.Keyboard_IndicatorNumLock, 6),
            (LedId.Keyboard_MediaVolumeUp, 8), (LedId.Keyboard_NumAsterisk, 9), (LedId.Keyboard_Num9, 10), (LedId.Keyboard_Num6, 11),
            (LedId.Keyboard_Num3, 12), (LedId.Keyboard_NumPeriodAndDelete, 13), (LedId.Keyboard_MediaVolumeDown, 16), (LedId.Keyboard_NumSlash, 17),
            (LedId.Keyboard_Num8, 18), (LedId.Keyboard_Num5, 19), (LedId.Keyboard_Num2, 20), (LedId.Keyboard_MediaMute, 24),
            (LedId.Keyboard_NumLock, 25), (LedId.Keyboard_Num7, 26), (LedId.Keyboard_Num4, 27), (LedId.Keyboard_Num1, 28), (LedId.Keyboard_Num0, 29),
            (LedId.Keyboard_PauseBreak, 32), (LedId.Keyboard_PageUp, 33), (LedId.Keyboard_PageDown, 34), (LedId.Keyboard_ArrowRight, 37),
            (LedId.Keyboard_ScrollLock, 40), (LedId.Keyboard_Home, 41), (LedId.Keyboard_End, 42), (LedId.Keyboard_ArrowUp, 44),
            (LedId.Keyboard_ArrowDown, 45), (LedId.Keyboard_PrintScreen, 48), (LedId.Keyboard_Insert, 49), (LedId.Keyboard_Delete, 50),
            (LedId.Keyboard_ArrowLeft, 53), (LedId.Keyboard_F12, 56), (LedId.Keyboard_Backspace, 57), (LedId.Keyboard_F11, 64),
            (LedId.Keyboard_Backslash, 66), (LedId.Keyboard_Enter, 67), (LedId.Keyboard_F10, 72), (LedId.Keyboard_EqualsAndPlus, 73),
            (LedId.Keyboard_BracketRight, 74), (LedId.Keyboard_RightShift, 76), (LedId.Keyboard_RightCtrl, 77), (LedId.Keyboard_F9, 80),
            (LedId.Keyboard_MinusAndUnderscore, 81), (LedId.Keyboard_BracketLeft, 82), (LedId.Keyboard_ApostropheAndDoubleQuote, 83),
            (LedId.Keyboard_Application, 85), (LedId.Keyboard_F8, 88), (LedId.Keyboard_0, 89), (LedId.Keyboard_P, 90),
            (LedId.Keyboard_SemicolonAndColon, 91), (LedId.Keyboard_SlashAndQuestionMark, 92), (LedId.Keyboard_Function, 93), (LedId.Keyboard_F7, 96),
            (LedId.Keyboard_9, 97), (LedId.Keyboard_O, 98), (LedId.Keyboard_L, 99), (LedId.Keyboard_PeriodAndBiggerThan, 100),
            (LedId.Keyboard_RightAlt, 101), (LedId.Keyboard_F6, 104), (LedId.Keyboard_8, 105), (LedId.Keyboard_I, 106), (LedId.Keyboard_K, 107),
            (LedId.Keyboard_CommaAndLessThan, 108), (LedId.Keyboard_F5, 112), (LedId.Keyboard_7, 113), (LedId.Keyboard_U, 114),
            (LedId.Keyboard_J, 115), (LedId.Keyboard_M, 116), (LedId.Keyboard_6, 121), (LedId.Keyboard_Y, 122), (LedId.Keyboard_H, 123),
            (LedId.Keyboard_N, 124), (LedId.Keyboard_F4, 128), (LedId.Keyboard_5, 129), (LedId.Keyboard_T, 130), (LedId.Keyboard_G, 131),
            (LedId.Keyboard_B, 132), (LedId.Keyboard_Space, 133), (LedId.Keyboard_F3, 136), (LedId.Keyboard_4, 137), (LedId.Keyboard_R, 138),
            (LedId.Keyboard_F, 139), (LedId.Keyboard_V, 140), (LedId.Keyboard_F2, 144), (LedId.Keyboard_3, 145), (LedId.Keyboard_E, 146),
            (LedId.Keyboard_D, 147), (LedId.Keyboard_C, 148), (LedId.Keyboard_F1, 152), (LedId.Keyboard_2, 153), (LedId.Keyboard_W, 154),
            (LedId.Keyboard_S, 155), (LedId.Keyboard_X, 156), (LedId.Keyboard_1, 161), (LedId.Keyboard_Q, 162), (LedId.Keyboard_A, 163),
            (LedId.Keyboard_Z, 164), (LedId.Keyboard_LeftAlt, 165), (LedId.Keyboard_LeftGui, 173), (LedId.Keyboard_Escape, 176),
            (LedId.Keyboard_GraveAccentAndTilde, 177), (LedId.Keyboard_Tab, 178), (LedId.Keyboard_CapsLock, 179), (LedId.Keyboard_LeftShift, 180),
            (LedId.Keyboard_LeftCtrl, 181),
        ];

        private static readonly (LedId, byte)[] Aw510K =
        [
            (LedId.Keyboard_NumMinus, 1), (LedId.Keyboard_NumPlus, 3), (LedId.Keyboard_NumEnter, 5), (LedId.Logo, 7), (LedId.Keyboard_NumAsterisk, 9),
            (LedId.Keyboard_Num9, 10), (LedId.Keyboard_Num6, 11), (LedId.Keyboard_Num3, 12), (LedId.Keyboard_NumPeriodAndDelete, 13),
            (LedId.Keyboard_NumSlash, 17), (LedId.Keyboard_Num8, 18), (LedId.Keyboard_Num5, 19), (LedId.Keyboard_Num2, 20),
            (LedId.Keyboard_MediaMute, 24), (LedId.Keyboard_NumLock, 25), (LedId.Keyboard_Num7, 26), (LedId.Keyboard_Num4, 27),
            (LedId.Keyboard_Num1, 28), (LedId.Keyboard_Num0, 29), (LedId.Keyboard_PauseBreak, 32), (LedId.Keyboard_PageUp, 33),
            (LedId.Keyboard_PageDown, 34), (LedId.Keyboard_ArrowRight, 37), (LedId.Keyboard_ScrollLock, 40), (LedId.Keyboard_Home, 41),
            (LedId.Keyboard_End, 42), (LedId.Keyboard_ArrowUp, 44), (LedId.Keyboard_ArrowDown, 45), (LedId.Keyboard_PrintScreen, 48),
            (LedId.Keyboard_Insert, 49), (LedId.Keyboard_Delete, 50), (LedId.Keyboard_ArrowLeft, 53), (LedId.Keyboard_F12, 56),
            (LedId.Keyboard_Backspace, 57), (LedId.Keyboard_F11, 64), (LedId.Keyboard_Backslash, 66), (LedId.Keyboard_Enter, 67),
            (LedId.Keyboard_F10, 72), (LedId.Keyboard_EqualsAndPlus, 73), (LedId.Keyboard_BracketRight, 74), (LedId.Keyboard_RightShift, 76),
            (LedId.Keyboard_RightCtrl, 77), (LedId.Keyboard_F9, 80), (LedId.Keyboard_MinusAndUnderscore, 81), (LedId.Keyboard_BracketLeft, 82),
            (LedId.Keyboard_ApostropheAndDoubleQuote, 83), (LedId.Keyboard_Application, 85), (LedId.Keyboard_F8, 88), (LedId.Keyboard_0, 89),
            (LedId.Keyboard_P, 90), (LedId.Keyboard_SemicolonAndColon, 91), (LedId.Keyboard_SlashAndQuestionMark, 92), (LedId.Keyboard_Function, 93),
            (LedId.Keyboard_F7, 96), (LedId.Keyboard_9, 97), (LedId.Keyboard_O, 98), (LedId.Keyboard_L, 99),
            (LedId.Keyboard_PeriodAndBiggerThan, 100), (LedId.Keyboard_RightAlt, 101), (LedId.Keyboard_F6, 104), (LedId.Keyboard_8, 105),
            (LedId.Keyboard_I, 106), (LedId.Keyboard_K, 107), (LedId.Keyboard_CommaAndLessThan, 108), (LedId.Keyboard_F5, 112),
            (LedId.Keyboard_7, 113), (LedId.Keyboard_U, 114), (LedId.Keyboard_J, 115), (LedId.Keyboard_M, 116), (LedId.Keyboard_6, 121),
            (LedId.Keyboard_Y, 122), (LedId.Keyboard_H, 123), (LedId.Keyboard_N, 124), (LedId.Keyboard_F4, 128), (LedId.Keyboard_5, 129),
            (LedId.Keyboard_T, 130), (LedId.Keyboard_G, 131), (LedId.Keyboard_B, 132), (LedId.Keyboard_Space, 133), (LedId.Keyboard_F3, 136),
            (LedId.Keyboard_4, 137), (LedId.Keyboard_R, 138), (LedId.Keyboard_F, 139), (LedId.Keyboard_V, 140), (LedId.Keyboard_F2, 144),
            (LedId.Keyboard_3, 145), (LedId.Keyboard_E, 146), (LedId.Keyboard_D, 147), (LedId.Keyboard_C, 148), (LedId.Keyboard_F1, 152),
            (LedId.Keyboard_2, 153), (LedId.Keyboard_W, 154), (LedId.Keyboard_S, 155), (LedId.Keyboard_X, 156), (LedId.Keyboard_1, 161),
            (LedId.Keyboard_Q, 162), (LedId.Keyboard_A, 163), (LedId.Keyboard_Z, 164), (LedId.Keyboard_LeftAlt, 165), (LedId.Keyboard_LeftGui, 173),
            (LedId.Keyboard_Escape, 176), (LedId.Keyboard_GraveAccentAndTilde, 177), (LedId.Keyboard_Tab, 178), (LedId.Keyboard_CapsLock, 179),
            (LedId.Keyboard_LeftShift, 180), (LedId.Keyboard_LeftCtrl, 181),
        ];
    }
}
