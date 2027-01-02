# Changelog

All notable changes to Chromatics are documented here.

## 4.5.58

- **New:** Chromatics can let other lighting apps control your devices while FFXIV isn't running, and take them back when the game starts. Turn it on under General in Settings.
- **New:** Implements RGB.NET v4 which is a major upgrade to the RGB.NET integration. Chromatics will migrate your saved devices and layers to the new version. Chromatics also saves a backup in its settings folder before it changes them.
- **New:** Added an "Identify" button to the Mappings tab. Turn it on and click a key to blink its light on your device. You can change the blink colour with "Identify Flash Color" in the Palette tab.
- **New:** Added a search box to the Palette tab. It searches the category you picked in the filter.
- If Chromatics can't detect which devices or layers to migrate, it prompts you to select. You can adjust these selections using the new "Match devices" option in the Settings tab.
- The Mappings tab now lists devices by name and shows which ones are not connected.
- The keyboard in the Mappings tab now has the proportions of a real keyboard, and European (ISO) keyboards show their tall Enter key and both extra keys.
- You can choose the keyboard's shape with the new "Keyboard Shape" option under Appearance & Language in Settings.
- Fixed the Mappings tab, "Keybinds" layers and some effects lighting the wrong keys on AZERTY and QWERTZ keyboards. If you use one of these, check the keys on your layers.
- The Mappings tab now shows the symbols printed on AZERTY and QWERTZ keyboards, such as "Ü" and "ù".
- Mice, headsets and other devices in the Mappings tab now start with their lights in the right places, if the device reports them. Keys you moved stay where you put them.
- Razer mice in the Mappings tab now show only the lights a Razer mouse can have, with names such as "Logo" and "Scroll wheel" instead of numbers.
- The Console tells you when Windows gives your Dynamic Lighting devices to another app, and how to get them back.
- Devices can now be unplugged and plugged back in while Chromatics is still running (hot plug support).
- Chromatics now connects by itself when you start GHub, iCUE, OpenRGB server or another vendor app after it.
- Logitech and OpenRGB devices now stay enabled when their app isn't running.
- Fixed an issue for smart lights, QMK, Alienware, Redragon, EVision and Dynamic Lighting devices which were too dim when the brightness slider was below 100%.
- Fixed Nanoleaf panels going dark when only some of them changed colour.
- Fixed a Yeelight background light showing the colour of the main light.
- Fixed Philips Hue lights keeping an old colour when the bridge couldn't pass on the new one.
- Fixed Yeelight lights not responding after many colour changes when they can't use Music Mode. Colours now change less often on these lights.
- Fixed Dynamic Lighting devices keeping another app's colours after Windows gave them back to Chromatics.
- Dynamic Lighting devices now go dark when you turn them off in Chromatics, instead of keeping their last colours.
- Dynamic Lighting now takes over or lets go of a device by itself when you turn a vendor provider such as Razer off or on.
- Fixed the window opening when Chromatics was set to start minimised to the tray.
- Fixed "Start Chromatics when Windows starts" doing nothing. If Chromatics already started with Windows, it still will.
- Fixed every device being set up again each time you opened Chromatics from the tray.
- Logs saved with "Collect Logs" no longer contain your Hue or Nanoleaf device information, your Windows user name or your PC name.
- Fixed a colour with a Japanese name showing in the Palette tab.
- Fixed Chromatics still sending an anonymous session count at launch with telemetry turned off.
- Fixed the Audio Visualizer layer staying dark.
- Fixed the Alienware provider controlling ordinary keyboards and mice from Darfon and Chicony unintentionally.
- Fixed Alienware keyboards lighting the wrong keys on most laptops and on the AW510K and AW410K. If you moved keys to make up for this, check them in the Mappings tab.
- Fixed Alienware devices missing some colour changes.
- Layers that cover a whole Alienware keyboard now include its Fn, media and macro keys too. Chromatics saves a backup before it changes them.
- Chromatics now shows a Windows notification when an update is available and you started it minimised to the tray.
- Checking for updates now tells you when the update server couldn't be reached, instead of saying Chromatics is up to date.
- Fixed iCUE painting over Chromatics after you turned Corsair on in Settings. It used to stop only after a restart.
- Fixed smart lights coming back on after you turned their provider off while it was still connecting.
- Fixed smart lights keeping their Chromatics colour if you closed the app while they were still connecting.
- Chromatics now reconnects to smart lights that were off or lost power, without you having to turn their provider off and on.
- Yeelight lights now go back to the colour they had before Chromatics when you close the app or turn them off in Chromatics.
- QMK keyboards now go back to the lighting they had before Chromatics when you close the app or turn them off in Chromatics.
- Fixed QMK keyboards glowing faintly instead of going dark.
- Fixed some QMK, Alienware and EVision lights showing colours from before Chromatics started.
- Fixed Chromatics only lighting one of two identical EVision keyboards or Redragon mice.
- Fixed a Yeelight light staying dark if it was off when Chromatics started.
- Fixed LIFX strips only lighting their first zone when they didn't report how many zones they have.
- Fixed LIFX lights sometimes turning on when you closed Chromatics, even though they were off before.
- Turning on Logitech now warns you when Windows Dynamic Lighting can control the same devices.
- Fixed "Background task ended early" messages in the Console after turning on LIFX.
- Fixed raid effects starting over when effects were turned off for one of your devices.
- Fixed raid effects changing with the music on only one device.
- Fixed the raid effect in Recollection never getting past its first moment.
- Fixed Keybinds layers on two keyboards turning each other off.
- Fixed Sprint, Teleport and other commands in the Keybinds layer all showing the same colour instead of their own from the Palette tab.
- Fixed keys staying lit in the Keybinds layer after you let go of Ctrl, Alt or Shift.
- Fixed the HP Tracker layer going dark at low HP instead of showing the critical colour.
- Fixed the Arcadion M11 colours in the Palette tab being labelled "Arcadion M10".
- Fixed the Target Castbar layer freezing when you no longer have a target.
- Fixed Job Gauge layers going dark after you changed them in Fade mode, and keeping the old gauge after you switched to a job without one.
- Fixed deleted layers staying lit on your devices.
- Fixed Screen Capture still running in the background after you chose another layer.
- Fixed the cutscene animation and the Duty Finder Bell stopping early when you changed a layer.
- Fixed Vegas Mode stopping the background of devices that have effects turned off.
- Fixed the startup and title screen animations freezing on your devices when you turned them off. The lights now go dark, or show the layers underneath.
- Crash reports are now only sent when you click "Send Report". Before, closing the crash window with "Don't Send" still sent the error.
- Chromatics now removes your Windows user name, IP addresses and device addresses from everything it sends, and no longer names your lights.
- Chromatics no longer sends performance profiles, which also lowers its CPU and memory use.
- Importing layers now only changes the devices in the file, and saves a backup of your current layers first. Chromatics tells you when a file has nothing to import.
- Fixed importing layers from two keyboards giving each keyboard the layers of both.
- Fixed Chromatics not starting, or going back to defaults, when one of its saved files was damaged. The damaged file is now kept in the settings folder under a new name.
- Fixed your color palette going back to default after an upgrade from an old version, or after the settings file was deleted.
- Fixed layers from old versions of Chromatics being replaced with defaults when a device was slow to connect.
- Fixed the sliders in the Mappings, Palette and Settings tabs stuttering while you drag them.
- Fixed "Reset Chromatics" leaving some saved device information behind.
- Fixed smart lights keeping their Chromatics colour after you installed an update.
- Fixed Chromatics closing without a message when another copy was running as administrator.
- Fixed key presses in the game being delayed while the Chromatics window was busy.
- Fixed Chromatics staying connected to a closed game when a second copy of FFXIV was open.
- Job Gauge layers now light as many keys as the gauge has filled, instead of one too many.
- Job Gauge layers now show the right gauge and length for Black Mage, Summoner, Dragoon, Monk, Pictomancer, Astrologian and Gunbreaker, and also work for Pugilist, Thaumaturge and Arcanist.
- The help text of the Job Gauge layers now describes what each job's gauge shows.
- HP, MP and target HP layers now keep one key lit until the value reaches zero.
- Bars now fill in the order of the numbers shown on the keys in the Mappings tab, even after you removed and added keys.
- Fixed the Target HP layers showing an empty bar for enemies with a lot of HP.
- Fixed the Target HP and Target Castbar layers showing random values for objects such as aetherytes.
- Fixed the Enmity Tracker showing the wrong colour in Fade mode.
- Fixed the Keybinds layer not showing the colours of Sprint, Map, items and other commands, or not in every language of the game.
- Fixed the Keybinds layer ignoring actions on the "+" key.
- Fixed the Experience Tracker showing a full bar in level-synced duties.
- Fixed the damage flash playing when your maximum HP changes.
- Fixed the background staying dark after a raid effect ended.
- Fixed highlight layers showing raid colours outside of raids.
- Fixed the title screen animation playing during long loading screens.
- Fixed layers keeping old lights after you imported or copied layers while logged in.
- Arcanist now uses the colours of Summoner.
- The Console now tells you when Chromatics can't read a part of the game, or when your game is newer than the version Chromatics was checked with.
- Hue lights now get darker with dark colours, and Chromatics shares the bridge's limit of 10 changes a second between all of your lights.
- Chromatics now finds Hue, LIFX and Nanoleaf devices again when your router gives them a new address.
- The Console now tells you when your Hue Bridge no longer accepts Chromatics, and how to pair it again.
- Nanoleaf panels now go back to a plain colour too when you close Chromatics, and come back after they lost their connection.
- The Audio Visualizer now follows when you switch to another sound output, and works on devices with one row of lights. The Console tells you if Chromatics can't hear your PC.
- Fixed effects only lighting the keys you moved on mice, light strips and other devices in the Mappings tab.
- Fixed the Alienware provider listing parts of a device that have no lights.
- Fixed some Redragon mice and Alienware keyboards not accepting colours, and Redragon, EVision and Alienware devices staying undetected when Windows was still setting them up.
- Dynamic Lighting now leaves Alienware devices alone while the Alienware provider is on.
- Fixed fading lights getting stuck at full brightness after your PC was busy or asleep.
- Lowered memory use of the Screen Capture layer.
- Turning Philips Hue off and on no longer asks you to pair again. To switch bridges, click "Use another bridge" when you choose your lights.
- Colour names, categories, layer modes, themes and the questions Chromatics asks are now translated. The search box in the Palette tab finds both the translated and the English names.
- You can now pick keys in the Mappings tab with Enter or Space, and screen readers read out every button.
- The keyboard in the Mappings tab now shows the same bottom row on every layout. The extra keys of Japanese and Korean keyboards appear if your keyboard lights them.
- When you copy layers, you can now pick a key for lights that have no match on the other device.
- Closing the welcome window without clicking "Continue" now closes Chromatics, and the window comes back next time.
- Fixed your key selection in the Mappings tab getting lost when you plugged in a device, chose another device or closed Chromatics while editing a layer.
- Fixed searching again for LIFX or Yeelight lights adding the same light twice.
- Fixed LIFX and Yeelight lights losing their saved address if they were off when you clicked "Save".
- Fixed Yeelight light strips, lamps and cubes turning into ordinary bulbs after you saved your lights again.
- Fixed two keys on European (ISO) keyboards staying dark in moving effects.
- Fixed some questions and messages opening behind another window.
- Chromatics now includes the licences of the libraries it uses, in "THIRD-PARTY-NOTICES.md" in its folder.
- Philips Hue lights now fade more smoothly when you have several of them.
- Fixed Philips Hue lights keeping their Chromatics colour if the bridge was slow to answer while you closed the app.
- Fixed Nanoleaf panels staying dark for 30 seconds when they didn't respond at first.
- Fixed Dynamic Lighting skipping some keyboards from other brands when Alienware was turned on.
- Fixed "Keybinds" layers acting as if Ctrl, Alt or Shift was still held after you used Ctrl+Alt+Del.
- Fixed raid effects changing too early during loading screens.
- The Console now tells you why Chromatics can't read the game, even when you start the game later.
- The console and saved logs give more detail when a device or its app fails.
- Choosing Chinese or Korean now tells you that Chromatics doesn't work with the Chinese and Korean versions of FFXIV.
- Added support for FFXIV patch 7.58.
- Updated backend dependencies.
- Minor interface layout changes.

## 4.4.5

- **New:** Beastmaster job gauge support, added to the game in patch 7.57. Job Gauge A shows your Tactical Points, Job Gauge B the active pet's, and Job Gauge C your Natural Instinct stacks. All four colours are editable in the Palette tab.
- Fixed hotbar keybinds that use Ctrl, Alt or Shift never lighting up outside an English game client. The modifier names are read in the client's language, so German and French clients now work.
- Added support for FFXIV patch 7.57.
- Updated backend dependencies.

## 4.4.1

- Fixed Chromatics closing with a crash dialog when a smart light dropped its connection while being written to. Yeelight bulbs on a busy network hit this repeatedly.
- Fixed the same crash when a SteelSeries device was written to during shutdown.
- A Hue bridge that stops answering during startup now reports to the console tab instead of as an application error.

## 4.4.0

- Added support for FFXIV patch 7.56.
- **New:** BST support.
- Minor bug fixes.
- Updated backend dependencies.

## 4.3.36

- Updated to Sharlayan 9.2.1.
- A device provider that loses one device during start-up no longer reports the whole provider as failed. The skipped device is named and the rest of that provider's devices load as normal.
- The first-run wizard no longer saves a provider as enabled when App Control blocked its library.

## 4.3.35

- Fixed a crash when turning a device provider on or off if Windows App Control had blocked that provider's library. The toggle now returns to its previous position and explains what happened.
- Fixed a crash on the Continue button of the first-run wizard for the same reason.
- Chromatics no longer reports App Control blocks and Hue bridge address problems as application errors, since both are settings on your machine or network rather than faults in Chromatics.

## 4.3.34

- The console tab now shows which version of Chromatics you are running at startup.
- A device provider that fails to start now says so in the console tab, naming the provider and the reason. Providers that fail no longer look like they loaded, and the rest of your devices carry on loading as normal.

## 4.3.33

- Fixed lighting stopping for the rest of the session when the Screen Capture base layer was in use and you returned to the title or character select screen.
- Yeelight, LIFX, Nanoleaf, and Alienware lights that are switched off or off the network at startup now log as device notices instead of errors.

## 4.3.32

- Improved the accuracy and speed of game-data reads on FFXIV patch 7.55, including inventory, chat log, job gauges, and player stats.

## 4.3.31

- Added support for FFXIV patch 7.55.
- Lighting no longer stops for the rest of the session when a single game-data read fails. Chromatics now retries, and reconnects to the game if the failures persist.

## 4.3.29

- Added a Black layer type, available as both a base layer and a dynamic layer.
- Layers saved for a disabled or disconnected device can now be copied to another device.
- New setting under Settings → General: lower the RGB refresh rate while FFXIV is not running. With the setting off, your configured refresh rate now applies in every state.
- Fixed the update prompt showing the newest version's heading twice in its changelog.

## 4.3.24

- **New:** Nanoleaf smart-light support (Beta). Covers the panel family (Shapes, Canvas, Elements, Lines, Aurora) and other controllers that speak the Nanoleaf OpenAPI. Enable it from Settings → Device Providers and pair each controller with a one-time button press; effects render across the panels at their real physical positions. Layer assignments stay with their panels if you add or remove panels from the wall later. Essentials bulbs and strips are not supported.
- Chromatics now closes faster when several smart-light brands are enabled: LIFX, Hue, and Nanoleaf devices restore their original state in parallel instead of one brand at a time.
- Fixed a startup crash on PCs where Windows App Control or Smart App Control blocks one of the bundled device libraries. Chromatics now starts with that provider disabled, logs which file was blocked, and explains how to allow it. This also covers the case where the core lighting library (RGB.NET) itself is blocked during settings load.
- Fixed a crash when opening the Hue, LIFX, or Yeelight device picker with the same bulb saved twice in settings.

## 4.3.14

- Added new dynamic layers for Focus Target HP and Focus Target Castbar.
- Added new effects for Status Inflicted and Casting Success.
- Added new status effects category and items to Palette tab.
- Fixed a bug which caused the Experience Tracker layer to not work with Reaper and Sage.
- Fixed the Keybinds layer misreading hotbar actions with high action ids.
- Updated Sharlayan to latest version
- Various performance improvements and bug fixes

## 4.2.73

- Added support for FFXIV 7.51
- Added an option to remap layers when keyboard type is changed.
- Fixed an issue where AZERTY keyboards weren't functioning properly.
- Fixed an issue which caused Chromatics to crash when changing layer modes.
- Fixed an issue which prevented non-bleed layers from re-applying if disabled and re-enabled, with the Enmity Tracker layer specifically going dark whenever the player wasn't on the target's hate table.
- Fixed an issue where the Enmity Tracker layer stayed dark while a target was engaged.

## 4.2.65

- **New:** EVision keyboard support (Beta). Covers 13 keyboards that share the Sonix VS11K28A firmware - Glorious GMMK TKL, Redragon K550 / K552 / K552-2 / K556, Tecware Phantom Elite, Womier K66 / K87, Mars Gaming MKMini, Skillkorp K5, DEXP Blaze, Warrior Kane TC235, and Gamepower Ogre RGB.
- **New:** Redragon mouse support (Beta). Covers 13 Redragon RGB mice that speak the OpenRGB HID protocol family - M711 Cobra, M715 Dagger, M716 Inquisitor, M602 Griffin, M801 Sniper, M808 Storm, M810 Taipan, M908 Impact, M987 Reaping, M719 Invader, M990 Legend, M709 Tiger, and M721-Pro Lonewolf 2.
- Updated internal Corsair, CoolerMaster, MSI & Wooting SDK libraries.
- Fixed an issue which prevented Corsair and OpenRGB RGB.NET device providers from starting.
- Fixed an error that could appear when Chromatics auto-checked for updates while minimized to the tray.
- Minor fixes and improvements.

## 4.2.50

- **New:** Windows Dynamic Lighting support. This is currently in beta.
- **New:** Yeelight device support. This is currently in beta.
- **New:** Alienware LightFX device support. This is currently in beta.
- **New:** Layers can now be copied between devices. A new copy icon next to the device brightness button on the **Mappings** tab opens a dialog that duplicates every layer from one device onto another.
- Hue, LIFX and Yeelight have been added to the first-run wizard, each with their own discovery flow.
- PlayStation, Hue and LIFX devices are no longer classed as beta.
- Multi-zone keyboards now show assignable keys for each zone instead of using the full keyboard grid intended for per-key LED layouts.
- Updated RGB.NET device providers for Razer, Logitech, SteelSeries, Corsair and OpenRGB.
- Chromatics is now officially code-signed for additional installer security.
- Increased the minimum Windows target to Windows 10 version 1809, build 17763.
- Fixed an issue that prevented Vegas Mode from starting in The Gold Saucer.
- Fixed an issue that could cause the title screen animation to play when loading between zones.
- Fixed an issue where console lines copied to the clipboard could be lost when Chromatics closed.
- Minor fixes and improvements.

## 4.1.44

- **New:** QMK Raw HID keyboard support (Beta). Covers custom keyboards from NovelKeys, KBDFans, Drop, GMMK, Glorious, and any other brand running QMK firmware with Raw HID enabled. Enable it from Settings → Device Providers or pick it on the first-run device selector. Chromatics auto-detects compatible boards over USB and adopts them with no firmware flashing or extra software required. The provider drives per-key lighting through the OpenRGB-QMK plugin when the firmware has it installed; otherwise it controls the firmware's built-in RGB matrix base colour and effect mode via VIA. A pre-built key layout database covering 2650 QMK boards ships with Chromatics, so the Highlight and Keybind layers map to the correct physical keys without manual setup.
- Updated dependency libraries to latest version

## 4.1.38

- Added Auto-discovery for Hue bridges.
- Updated Hue light adoption. After pairing, Chromatics shows a picker so you can choose exactly which Hue lights it should control. Existing setups upgraded from earlier builds keep all their bulbs (one-time auto-adopt of whatever the bridge currently exposes); from then on you can deselect bulbs you don't want from the same dialog.
- Hue bulbs now restore their original colour and on/off state when Chromatics releases control.
- Disabling a device on the Mappings tab now sticks across restarts.
- Fixed an error that could appear in the log when disabling Hue (or any device provider) - "The device 'X' is not attached to this surface."


## 4.1.26

- **New:** PlayStation DS4 and DS5 controller lighting support (Beta). The DualShock 4 lightbar, the DualSense lightbar and the five player-indicator LEDs can all be mapped from the Mappings tab. Both USB and Bluetooth controllers are supported, and your controller's input still works normally in games while Chromatics drives the lights.
Tip: if your controller is connected but Chromatics says it can't open it, another tool (like Steam Input, DS4Windows, or reWASD) is probably holding it in exclusive mode. Close it or disable its exclusive mode before launching Chromatics.
- **New:** LIFX light support (Beta). Discovers LIFX bulbs, strips and tiles on your local network (uses Local LAN protocol - no LIFX cloud account required). When you enable LIFX in Settings, Chromatics shows a picker so you can choose which devices it should control. If no LIFX devices are found on the network, or you don't pick any, the LIFX toggle automatically switches itself back off so you don't end up with an enabled-but-empty provider. Multi-zone strips (Z, Beam, String, Neon) light up per-zone, and matrix devices (Tile, Candle Color) are mapped as a grid. When Chromatics releases control (you disable LIFX in Settings, or close the app), each device is restored to the colour and on/off state it was in before Chromatics took over.
- The Effect Layer enable checkbox on the Mappings tab is now a per-device master toggle for everything on the Effects tab. Turning it off for a device silences raid effects, duty-finder bell, damage flash, cutscene animation, vegas mode, the startup and title-screen animations, and any reactive-weather animation overlays just for that device. Base layer painting (static, job-class colours, weather colour, screen capture) and dynamic layers (HP, target, key bindings) keep running normally.
- Smoother Hue colour transitions. Fast-changing effects (Vegas mode, cutscenes, certain weather animations) used to look strobe-like on Hue bulbs that lack the Hue Play's hardware fade - Chromatics now asks the bridge to interpolate between colour frames so every supported bulb gets smoother motion on effects.
- Updated underlying dependencies for stability and bug fixes.

## 4.0.157

- The first-run welcome screen now lets you pick your Chromatics language right away - and the screen re-translates itself instantly so you can see the change before continuing.
- Tank stance highlighting (Iron Will, Defiance, Royal Guard, Grit) and Summon Seraph now work correctly when the FFXIV client is set to Japanese, German or French.
- Updated the FFXIV memory reader (Sharlayan) with several stability and accuracy fixes - most notably, status effect slots no longer occasionally show the wrong status, and stack counts only display for statuses that actually stack.

## 4.0.156

- Fixed an issue where Chromatics could close itself with a crash dialog if a connected device (Hue, OpenRGB, etc.) had a brief network hiccup. These transient errors are now ignored.
- Saving your layer setup is more reliable: if antivirus, OneDrive, or Dropbox briefly locks the file, Chromatics will retry rather than failing the save.
- Quietened expected startup messages - if iCUE or OpenRGB isn't running, the app no longer treats it as a crash report.
- Updated dependency libraries to latest version

## 4.0.153

Initial public release of Chromatics 4.0
