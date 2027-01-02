# Pop-up dialogs

Modal windows for questions, notices, one-time hints, updates, layer copying and first-run setup.

Parent: [views guide](../AGENTS.md).

**Belongs here:** windows that ask or tell the user something and then close, and the helper that shows them.
**Does not belong here:** device pairing and picking windows, which sit in [Views](../AGENTS.md); dialog state, which goes in [view models](../../ViewModels/AGENTS.md).

## Files

- `ConfirmDialog.axaml`: OK or cancel question. The answer is in `Result`.
- `CopyLayersDialog.axaml`: copies dynamic layers from one device to another.
- `DialogService.cs`: shows confirm and info dialogs from any thread, with or without a visible owner.
- `DynamicLightingHintDialog.axaml`: one-time steps for setting up Windows Dynamic Lighting, with a link to Windows Settings.
- `EVisionFlashHintDialog.axaml`: one-time warning that EVision keyboards write colours to their storage chip.
- `FirstRunDialog.axaml`: first-run provider picker. It saves settings on Continue. Closing it any other way quits Chromatics and leaves the wizard due again.
- `GameVersionNotice.cs`: tells users who pick Chinese or Korean that those versions of FFXIV are not supported.
- `InfoDialog.axaml`: title, message and an OK button.
- `MatchDevicesDialog.axaml`: asks which device some saved layers belong to. `Answers` is null for "Ask me later".
- `QmkOpenRgbHintDialog.axaml`: one-time note on which QMK firmware gives per-key colour.
- `UpdateDialog.axaml`: release notes for every version since the installed one, then download and restart.

## Rules

- `ShowDialog` throws when the owner is hidden in the tray. After any `await`, use `DialogService.ShowWithOptionalOwnerAsync`.
- Pass translated text to `DialogService`. Give the window that asks as `owner`, or the message can open behind it.
- A question that deletes or replaces something has no default button, so Enter cannot answer it.
- A hint dialog saves its "shown" flag in its button handler. Closing it from the title bar shows it again next time.
- In `FirstRunDialog`, unticking a tile from code raises its change event again. Guard it with a suppress flag, as the network tiles do.
- The wizard has its own provider tiles, separate from the Settings tab. It has none for Nanoleaf, Redragon or EVision.
- Keep vendor SDK types inside `AssemblyLoadGuard.TryRun` lambdas. See the [core guide](../../Core/AGENTS.md).
