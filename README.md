# Jumplight Odyssey Recontinued

UNOFFICIAL mod aimed primarily at fixing bugs and (rarely) adding new content to the discontinued game Jumplight Odyssey.



The mod will be discontinued if the developers decide to continue development on Jumplight Odyssey.



This ENTIRE mod is unofficial. All the mod's code is under Unlicense.



AI is used for most, if not all code since I don't really know much about Unity. I primarily use GPT 6.3 Astra.



# Features

This mod was created since the Jumplight Odyssey developers abandoned the game (or temporarily halted development on the game), the game was left in a state with hundreds of bugs, almost unplayable for those who didn't want to lose a lot of progress or reload the game every 5 minutes.



This mod is aimed at fixing bugs the developers didn't fix, improving core game features, and potentially adding more content or balance changes. Multiplayer is one of the main features that are planned, after a majority of the bugs have been fixed.

## Automatic graphics calibration

Open **Settings → Display** from the main menu or pause menu. Select **Auto-Calibrate Graphics** beside Display Mode. Move the slider to **Performance**, **Balanced** (the default) or **Quality**, then select **Apply**. You can also click a label to select it. **Cancel** leaves your settings unchanged.

JLOR estimates suitable settings from your hardware and the monitor running the game. It does not run a benchmark.

The game asks you to confirm a resolution change if it can match your Windows desktop. If the desktop size would put a window offscreen or is unavailable, calibration uses your current game resolution. JLOR may lower the internal resolution and use FSR to improve performance.

You can fine-tune the result in Display before choosing **Save** or **Revert**. JLOR leaves your display mode, film grain and chromatic aberration unchanged.

## Compatibility with existing saves

This mod is likely compatible with most existing saves, though I suggest you back everything up if you're planning to use an existing save.



Do not report bugs if you are using a save that wasn't created with the mod.



# Installation

Bepinex is a dependency, download it from:


[https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6)



Then extract it into your Jumplight Odyssey files (usually \[drive]:\\SteamLibrary\\steamapps\\common\\Jumplight Odyssey).



Then run the game once and close it.



JLOR checks this on launch and shows a prompt on the main menu if the setting is off, with a button to enable it and relaunch the game. You can also set it yourself: open BepInEx\\config\\BepInEx.cfg and set HideManagerGameObject = true. Jumplight Odyssey destroys the BepInEx manager object during startup.


Place the versioned mod DLL (for example `JumplightOdysseyRecontinuedv3.dll`) in BepInEx\\plugins.



JLOR checks GitHub for a newer build every time the game starts. When one is found it downloads the new DLL, replaces the old one and restarts the game. Turn this off in Settings -> JLOR -> "Automatic updates".

