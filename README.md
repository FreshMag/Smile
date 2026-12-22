<div align="center">
  <img src="docs/images/smile.png" width="96" alt="">

  # Smile

  Mods for Boomerang Fu: an engine that loads them into the game and a program to manage them.

  [![Version](https://img.shields.io/github/v/release/FreshMag/Smile?label=version)](https://github.com/FreshMag/Smile/releases/latest)
  [![Build](https://github.com/FreshMag/Smile/actions/workflows/release.yml/badge.svg)](https://github.com/FreshMag/Smile/actions/workflows/release.yml)
  [![License](https://img.shields.io/badge/license-Apache--2.0-blue)](LICENSE)

  **[Download SmileModManager.exe](https://github.com/FreshMag/Smile/releases/latest/download/SmileModManager.exe)**
</div>

![The SmileModManager window, with the mods on the left and one mod's page on the right](docs/images/smilemodmanager.png)

- **Smile** is the engine: it loads mods and adds **Mods** to the game's menu.
- **SmileModManager** installs Smile into the game, imports mods and manages them. It can also remove everything and leave the game as it was.
- **`.smile`** files are mods ready to import.

None of the game's original files are modified. Smile is made for Steam version 1.4.2 on Windows 10 or 11.

## Installation

1. Download **[SmileModManager.exe](https://github.com/FreshMag/Smile/releases/latest/download/SmileModManager.exe)**. It is a single file: put it wherever you like, there is nothing to install.
2. Close Boomerang Fu and open SmileModManager. It finds the game by itself; if it doesn't, press **Choose another folder…** and select the one that contains `Boomerang Fu.exe`.
3. Press **Install Smile**.
4. Download the mods you want from the [releases page](https://github.com/FreshMag/Smile/releases/latest), for example `Sprint-….smile`, and drag them into the window.
5. Press **Play**. You'll find **Mods** in the main menu.

The program isn't digitally signed, so Windows may show a warning the first time you open it: choose **More info**, then **Run anyway**. To check the downloaded file, compare its hash with the one in `SHA256SUMS.txt`, on the same page:

```powershell
Get-FileHash .\SmileModManager.exe
```

### Updating

When there is a new version, Smile tells you. Use whichever is handier:

- **In SmileModManager**, press **Update** in the bar at the top. The program replaces itself, opens again and puts the new Smile into the game.
- **In the game**, open **Mods** and choose the first item, **Smile … is available**. The new version starts the next time you open the game.

Mods and settings stay in place. Both look for new versions on GitHub when you open them, send nothing about you and install only files whose hash matches the published one.

Version 1.2.0 and earlier can't do this: download the new `SmileModManager.exe` once, open it and press **Update Smile**.

### Removing

In SmileModManager press the row at the bottom left, the one with Smile's version, then **Remove Smile…**. Only the game's original files stay in the folder. You can keep your mods: they come back if you reinstall Smile.

<details>
<summary>Installing by hand, without SmileModManager</summary>

1. Download `Smile-….zip` from the [releases page](https://github.com/FreshMag/Smile/releases/latest) and extract it into the game folder, next to `Boomerang Fu.exe`.
2. Create a `Mods` folder there. A `.smile` file is a zip: extract each mod into a folder of its own, for example `Mods\Sprint`.

To remove everything, delete `BepInEx`, `Mods`, `winhttp.dll`, `doorstop_config.ini` and `.doorstop_version`.
</details>

## Included mods

- **Sprint**: run 1.5 times faster while holding **Space** (keyboard 1), **Left Shift** (keyboard 2) or the **left stick** (gamepad). It has no effect while you aim or recall the boomerang.
- **Unlock Everything**: all characters and hats, without playing to unlock them. Your save keeps your real progress, so turning the mod off takes you back to it. Content from a DLC still needs that DLC.
- **Examples**: the "Giant" power-up, the "Crown hunt" mode and some settings menus. It is meant for people who want to make mods, and is off when you first import it.

## In the game

**Mods** lists your mods in load order. Changes apply right away and are saved.

| Action | Keyboard |
|---|---|
| Turn a mod on or off | Enter, or ← → |
| Open a mod's settings, keys and load order | L |
| Reset the open page to its defaults | Hold L |
| Change a key | Enter, then the new key. Backspace removes it, Esc cancels |

With a gamepad, use the buttons shown at the bottom of the page. Each mod can have its own settings, split into menus and sub-menus:

![A settings page of the Examples mod in the game](docs/images/settings.png)

## In SmileModManager

| To | Do this |
|---|---|
| Import a mod | Drag the `.smile` file into the window, or press **Import a mod…**. You see its images, description and contents before you confirm |
| Turn it on or off | Use the switch next to its name. The face smiles if the mod is on, sleeps if it is off and is sad if it can't start: the reason is written under the name |
| Change the load order | Drag the row, or press Alt+↑ and Alt+↓. If two mods change the same thing, the one loaded later wins |
| Share a mod | **Create package…** on its page |
| Play once without mods | Press the row at the bottom left, then **Pause mods** |

While the game is running the manager doesn't change anything: use the game's **Mods** menu. Removed mods go to the Recycle Bin.

## Making a mod

You need the game, [Git](https://git-scm.com) and the [.NET SDK 11](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/FreshMag/Smile
cd Smile
.\smile install
.\smile new SuperJump yourname
.\smile build SuperJump
```

`install` puts Smile and the included mods into the game, `new` creates the project in `mods\SuperJump`, `build` copies it into the game. `.\smile package SuperJump` creates the `.smile` file to share. You don't need to write any code to replace graphics and sounds.

- [Modding guide](docs/MODDING_GUIDE.md): keys, settings, power-ups, modes, menus, models, sounds
- [The `.smile` format](docs/SMILE_FORMAT.md)
- [How the game works](docs/GAME_ANALYSIS.md)

## If something goes wrong

- **A mod stopped.** Smile stops a mod that keeps failing; the reason appears in the Mods menu.
- **You want to know what happened.** In SmileModManager press **Open the log** (`BepInEx\LogOutput.log` in the game folder). Attach it when you [report a problem](https://github.com/FreshMag/Smile/issues), with the versions of Smile and of the mods.
- **The game was updated and no longer starts.** Pause mods and check whether there is a new version of Smile.
- **The original files are damaged.** In SmileModManager press **Verify files with Steam**.

Mods are programs, and in the game they can do anything a program can do: import only the ones you trust.

## Contributing

[CONTRIBUTING.md](CONTRIBUTING.md) explains how to build, test and propose changes, and how releases are made. What's new in each version is on the [releases page](https://github.com/FreshMag/Smile/releases).

## License

Smile is distributed under the [Apache 2.0](LICENSE) license. The packages contain BepInEx, UnityDoorstop, HarmonyX, MonoMod, Mono.Cecil and Newtonsoft.Json, each under [its own license](manager/SmileModManager/Resources/LICENSES.txt).

This is a fan project, not affiliated with or endorsed by Cranky Watermelon. Boomerang Fu and its artwork, visible in the images, belong to their respective owners. You need a copy of the game to use Smile.
