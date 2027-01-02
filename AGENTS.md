# Chromatics

Chromatics lights RGB devices from live Final Fantasy XIV game data. It is a Windows-only .NET 10 Avalonia app that reads the game through Sharlayan and drives hardware through RGB.NET.

Read this file first, then the `AGENTS.md` in the folder you are changing. Every code folder has one that says what belongs there and what each file is for. These are the main areas:

| Area | Guide |
|---|---|
| App core, game loop, device surface, logging | [Chromatics/Core](Chromatics/Core/AGENTS.md) |
| Layers and raid effects | [Chromatics/Layers](Chromatics/Layers/AGENTS.md) |
| Device providers | [Chromatics/Extensions/RGB.NET/Devices](Chromatics/Extensions/RGB.NET/Devices/AGENTS.md) |
| Lighting effects (decorators) | [Chromatics/Extensions/RGB.NET/Decorators](Chromatics/Extensions/RGB.NET/Decorators/AGENTS.md) |
| Saved files and shared helpers | [Chromatics/Helpers](Chromatics/Helpers/AGENTS.md) |
| Translations and keyboard layouts | [Chromatics/Localization](Chromatics/Localization/AGENTS.md) |
| Windows, dialogs and view models | [Chromatics/Views](Chromatics/Views/AGENTS.md) |
| Tests | [Chromatics.Tests](Chromatics.Tests/AGENTS.md) |
| Decorator test app | [Chromatics.DecoratorHarnessUI](Chromatics.DecoratorHarnessUI/AGENTS.md) |

## Build and test

```
./build.cmd     # whole solution, Release
./test.cmd      # xUnit v3
```

- Run the tests before you call a change done. A clean build does not catch a missing translation.
- Builds have no warnings today. Keep it that way.
- CI builds, tests and validates the Dynamic Lighting package manifest on Windows Server 2022 and 2025.
- Vendor SDK DLLs are not in the repo. A provider whose SDK is missing from the output folder loads no devices.

## Dependencies

Indented packages come with the one above them. The purpose of each is in `THIRD-PARTY-NOTICES.md`.

```
Chromatics.Tests -> Chromatics.DecoratorHarnessUI -> Chromatics
Chromatics
  Avalonia, Markdown.Avalonia.Tight, CommunityToolkit.Mvvm    windows
    SkiaSharp, HarfBuzzSharp, ANGLE, MicroCom
  RGB.NET.Core, Rendering, Layout, HID, Devices.*             devices
    HPPH, HidSharp (also direct), gRPC and Protobuf (Wooting)
  Sharlayan                                                   game data
    Lumina (BCnEncoder.NET), NLog, FFXIVClientStructs (merged in)
  HueApi, NAudio, Newtonsoft.Json, Sentry, Velopack
```

## Rules for every change

- **Version.** Bump the patch number in `Chromatics/Chromatics.csproj` once per commit that changes app behaviour or dependencies. Leave the fourth number at 0. Major and minor belong to the maintainer. Tests, CI and docs need no bump.
- **Changelog.** Every version bump updates `CHANGELOG.md` in the same commit. The app shows it to users, so write what changed for them, one sentence per bullet.
- **User-visible text** needs a key in `Chromatics/locale/en.json` and every other locale file. See the localization guide.
- **Saved files.** A change to what a `.chromatics4` file can hold needs a schema bump and a safe load path for older and newer files. See the helpers guide.
- **Guides.** When you add, rename or remove a code file, update the file list in that folder's `AGENTS.md` in the same commit. A test checks this, along with the 80-line limit.
- **Dependencies** must be free to ship in an open source app without a per-contributor licence key. Add the licence of a new package to `THIRD-PARTY-NOTICES.md`, which ships with the app. A test checks that every package is named there.
- **Git.** Work on a branch and target `master` with a pull request. Ask before you push, publish or open one.
- **Secrets and personal details** stay out of the repo, including signing certificate names.

## Style

- Write a comment only when the reason is not obvious from the code. Say why, never what.
- Use short, plain sentences in comments, UI text, changelog entries and commit messages. Avoid em dashes, hedging and marketing words.
- Use `System.Threading.Lock` for new locks.
- Use `Debug.WriteLine` for debug output. It compiles out of Release, so it needs no `#if DEBUG`.
- Text files are LF in the repo and CRLF in a checkout, apart from scripts. `.gitattributes` handles the conversion.

## Platform decisions to keep

- The app targets `net10.0-windows10.0.19041.0` and ships as x64 only. The oldest Windows it supports is 10 version 1809.
- `Chromatics.csproj` references the Windows Desktop framework explicitly because NAudio stopped bringing it in. `System.Drawing` comes from there. Do not add `UseWindowsForms` or the `System.Drawing.Common` package.
- `app.manifest` stays `asInvoker`. Reading the game needs administrator rights, and `AdminElevationHelper` asks for them at startup.
- RGB.NET packages are pinned to one exact version, because a prerelease can change anything. Update all of them together, here, in the tests and in the harness.
- RGB.NET 4 is LGPL. Use the packages and never copy its source into Chromatics.

## RGB.NET v4 migration

Chromatics 4.5 moved from RGB.NET 3.2 to 4.0. Until 4.5 is released, check every change against these:

- Users keep their devices, layers, palettes and settings without setting anything up again.
- Every decorator looks and behaves the same.
- Devices can be unplugged and plugged back in while the app runs.
