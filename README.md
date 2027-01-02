**LOOKING FOR C# DEVELOPERS TO HELP MAINTAIN THIS - Please contact me if you're keen to get involved!**

![Chromatics Logo](Chromatics/Resources/logo.png)

[![Github All Releases](https://img.shields.io/github/downloads/logicallysynced/Chromatics/total.svg?style=flat)](https://github.com/logicallysynced/Chromatics/releases)
[![Github Latest Releases](https://img.shields.io/github/downloads/logicallysynced/Chromatics/latest/total.svg?style=flat)](https://github.com/logicallysynced/Chromatics/releases/latest)
[![Latest Release](https://img.shields.io/github/release/logicallysynced/Chromatics.svg?style=flat)](https://github.com/logicallysynced/Chromatics/releases/latest)
[![Discord](https://img.shields.io/discord/334196655131721741.svg?style=flat)](https://discord.gg/sK47yFE)

[Join Support Discord](https://discord.gg/sK47yFE)
<br>
[Documentation](https://docs.chromaticsffxiv.com/chromatics-4)
<br>
<br>
***Important:** This is the Chromatics 4.x series - a complete rebuild of Chromatics from the ground up in .NET 10. It uses the new version of Sharlayan for async FFXIV memory reads and RGB.NET to standardise RGB device SDKs (instead of managing each one by hand the way Chromatics 2.x did).*

**Language Support:** Chromatics only supports the global version of FFXIV (all languages included). Korean & Chinese versions of the game are not supported.

### ⚠️ Upgrading from Chromatics 3?
Chromatics 4 stores your settings in a new location on your computer, and **your previous settings will not be carried across automatically**. You can bring your layers and colour palette across manually using the steps below.

**To bring your layer mappings across:**
1. Find your old `layers.chromatics3` file. It will be in the same folder you had Chromatics 3 installed in.
2. Open Chromatics 4 and go to the **Mapping** tab.
3. Click **Import** and select your `layers.chromatics3` file.

**To bring your colour palette across:**
1. Find your old `palette.chromatics3` file. It will be in the same folder you had Chromatics 3 installed in.
2. Open Chromatics 4 and go to the **Palette** tab.
3. Click **Import** and select your `palette.chromatics3` file.

You'll need to set up your effects from scratch. Sorry about that - the rebuild changed too much under the hood for everything to carry over automatically.
<br><br>

### What is Chromatics? ###

Chromatics is a third-party add-on for Final Fantasy XIV that turns your RGB devices into an extension of the game. Turn a row of your keyboard into a dynamic health bar. Make your smart light automatically change colors to match the in-game weather. Save different color profiles that swap out when you change jobs.

It ships with a range of scenes and effects, including:
* HP, MP, GP and CP stat bars - Show your health and magic as meters on your devices.
* Keybinds - Keys light up when an ability is ready, proc'd and while on cooldown.
* Castbar Animations - Animated castbars on your devices for your player or target enemy.
* Job Gauges - Show job's gauge on your devices.
* Enmity Tracker - See your current aggro so you know when a boss is about to turn on you.
* Raid Effects - Supported fights take over your devices with choreographed animations that follow phases and music.
* Reactive Weather - Your devices follow the weather in each zone, from light rain to thunderstorms and sandstorms. Includes animations for special weather effects.
* Duty Finder Bell - flash your device when your DF pops.
* Damage Flash - flash your device when you take damage.
* Target HP/Target Castbar animations.
* Battle Stance.
* Gold Saucer Vegas Mode.
* Title screen & cutscene animations.

<br>
<img src="https://chromaticsffxiv.com/img/Chromatics4_MappingScreen.png" alt="Chromatics Palettes">
<br>
<br>
Chromatics works with a wide range of RGB devices via the RGB.NET library. If RGB.NET supports your device, Chromatics does too.
<br>
<br>
Chromatics reads game memory to integrate with the game. It never writes to, changes or injects into FFXIV.
<br>

### Developers ### 
To build Chromatics yourself you need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Clone the active branch, then run `build.cmd` to build and `test.cmd` to run the tests. To work in Visual Studio, open `Chromatics.sln` in Visual Studio 2026.

The vendor SDK DLLs for Logitech, Corsair, Razer and others are not in this repo. Without them Chromatics still runs, but those providers find no devices. [AGENTS.md](AGENTS.md) explains how the code is laid out. Need a hand? Find us on Discord.
<br><br>

### Open Source Libraries ### 
* [RGB.NET](https://github.com/DarthAffe/RGB.NET) - used for RGB device integration (LGPL 2.1)
* [Sharlayan](https://github.com/FFXIVAPP/sharlayan) - used for FFXIV memory reading (MIT)
* [Sentry](https://sentry.io/) - error monitoring and performance data (MIT)

[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) lists every library and its licence.
<br><br>

### Privacy / Telemetry ###
Chromatics uses [Sentry](https://sentry.io/) for two independent reporting paths: **background telemetry** (performance metrics, non-fatal errors) and **crash reports** (unhandled exceptions that terminate the app). The two are controlled separately. Opting out of telemetry does **not** disable the crash dialog, but crash reports never leave your machine unless you click **Send** in that dialog.

**Background telemetry (toggleable):**
* Error messages, each with up to 100 earlier Console lines as context
* Startup time
* Anonymous session counts used to compute crash-free release-health statistics
* Process metrics: working-set / private memory, managed heap size, CPU percent, GC counts, thread count, sent every five minutes

**Crash reports (always opt-in per event):**
* When Chromatics crashes, a dialog appears showing the error type, a Sentry reference id, and an optional free-text comment box
* Nothing is sent until you click **Send**. Clicking **Don't Send** discards the report
* The crash report contains the exception stack trace and the ~100 preceding log lines as breadcrumbs, plus the version/OS/runtime fields described above
* Your Windows user folder, IP addresses and MAC addresses are removed before anything is sent
* Comments you type are sent too - do not include personal information

**What we do NOT collect:**
* Your name, email, or any other personally identifying information - the crash dialog asks only for free-text comments
* Your character name, server, free company, or any FFXIV account information
* Your IP address
* The contents of your screen, keystrokes, or any input
* File paths or settings outside of what is directly relevant to a crash
* Your bridge keys, light IDs, or any device credentials

**Opting out of background telemetry:** Toggle off at **Settings → Advanced → Send anonymous performance and error telemetry**. When disabled, Chromatics sends no performance data, session counts, or error messages. The Sentry SDK stays loaded so the post-crash dialog can still offer you the choice to send (or not send) a crash report on the rare occasion one happens. If you want to disable the crash dialog entirely, remove the `Sentry` package from a source build.

<br><br>

### AI Use ###

Chromatics was originally created in 2014, long before the emergence of modern generative AI. As FFXIV and its community have grown, maintaining the application, introducing new features and meeting the expectations of its users has become increasingly challenging as a solo developer.

The introduction of agentic AI has made these challenges considerably more manageable. As the original creator, these tools have allowed me to bring more of my original vision for Chromatics to life.

While Chromatics was not originally developed using AI, AI-assisted development has since been adopted to support its ongoing maintenance, improvement and feature development.

Every effort is made to ensure that AI-generated code is reviewed, tested and validated before release, with the project's direction and development remaining under human oversight.

<br><br>

### Disclaimer ###
Chromatics is not in any way affiliated with Square Enix or FINAL FANTASY. All rights to their respective owners.

© 2010-2027 SQUARE ENIX CO., LTD. All Rights Reserved. A REALM REBORN is a registered trademark or trademark of Square Enix Co., Ltd. FINAL FANTASY, SQUARE ENIX and the SQUARE ENIX logo are registered trademarks or trademarks of Square Enix Holdings Co., Ltd.
