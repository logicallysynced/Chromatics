using Avalonia.Controls;
using Chromatics.Core;
using Chromatics.Enums;
using Chromatics.Localization;
using System;
using System.Threading.Tasks;

namespace Chromatics.Views.Dialogs
{
    /// <summary>
    /// Chinese and Korean are languages of Chromatics but also separate versions
    /// of FFXIV, so choosing one looks like a promise that the game works too.
    /// </summary>
    public static class GameVersionNotice
    {
        public static bool IsNeeded(Language language) => language is Language.Chinese or Language.Korean;

        /// <summary>Call after the language has changed, so the message is in the new one.</summary>
        /// <param name="owner">The main window if left out.</param>
        public static async Task ShowIfNeededAsync(Language language, Window owner = null)
        {
            if (!IsNeeded(language)) return;

            try
            {
                var loc = LocalizationService.Instance;
                var title = loc["Game version not supported"];
                var message = loc["Chromatics doesn't work with the Chinese or Korean version of FFXIV. You can use Chromatics in this language, but your lights only react to the international version of the game."];
                if (owner == null) await DialogService.ShowAsync(title, message);
                else await DialogService.ShowWithOptionalOwnerAsync(new InfoDialog(title, message), owner);
            }
            catch (Exception ex)
            {
                Logger.WriteVerbose($"[GameVersionNotice] Could not show the message: {ex.Message}");
            }
        }
    }
}
