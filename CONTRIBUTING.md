# Contributing to Smile

Code, comments, documentation and commit messages are in English.

## What you need

- Windows 10 or 11
- [.NET SDK 11](https://dotnet.microsoft.com/download)
- Boomerang Fu, to test in the game. You don't need it to build

```powershell
git clone https://github.com/FreshMag/Smile
cd Smile
.\smile setup
.\smile test
```

`setup` downloads the official version of BepInEx into `.tools` and checks its hash. `test` builds everything and runs the automated tests, without touching the game.

If the game isn't in `C:\Program Files (x86)\Steam\steamapps\common\Boomerang Fu`, set the `BOOMERANGFU_DIR` environment variable or create `local.props` next to this file:

```xml
<Project><PropertyGroup><GameDir>D:\Games\Boomerang Fu</GameDir></PropertyGroup></Project>
```

## Commands

`.\smile` without arguments lists them all. The most common ones:

| Command | What it does |
|---|---|
| `.\smile install` | Builds Smile and all the mods and puts them into the game |
| `.\smile build` | Builds Smile and puts it into the game |
| `.\smile build Sprint` | Builds a mod and puts it into the game |
| `.\smile package Sprint` | Creates `dist\Sprint-<version>.smile` |
| `.\smile manager` | Creates `dist\SmileModManager.exe` |
| `.\smile test` | Builds the manager and runs the tests |
| `.\smile nomods` / `withmods` | Starts the game without mods, or with them again |
| `.\smile log` | Shows the last lines of the log |

## Folders

| Folder | Contents |
|---|---|
| `src\Smile` | The engine and its API |
| `manager` | SmileModManager and its tests |
| `mods` | Source of the included mods |
| `templates\mod` | Starting point used by `smile new` |
| `references` | Names and signatures from the game, to build where the game isn't installed |
| `tools` | The `smile` commands, export from Blender, references generator |
| `tests` | Load order tests and in-game testing |
| `docs` | Guides |

## Building without the game

The game's files are protected by copyright and can't be in the repository. GitHub Actions therefore builds with the libraries in `references`, which contain only the names and signatures used by Smile and the included mods: none of the game's code or assets. [NAMES.txt](references/NAMES.txt) lists everything they contain. The resulting code is the same you get by building with the game.

If a change uses a part of the game, of Unity or of another library that wasn't needed before, update the folder and include it in the commit:

```powershell
.\smile references
```

This needs the game. If you forget, the build on GitHub fails and reports the missing name. To run the same check on your computer:

```powershell
dotnet build src\Smile -c Release -p:WithoutGame=true
```

## Testing in the game

`tests\game.ps1` starts the game in a window, muted and with a copy of the saves, so the real ones don't change. Build the test plugin first:

```powershell
dotnet build tests\Harness -c Release
.\tests\game.ps1 -Dir C:\Temp\smile-test
```

`tests/run.sh` builds one of the scripts in `tests/scripts` and runs it in the open game. Use it from Git Bash:

```bash
tests/run.sh C:/Temp/smile-test tests/scripts/config1.cs
```

When you are done, close the game and delete `BepInEx\plugins\FuHarness` from its folder.

### Trying an update

Set the `SMILE_RELEASES` environment variable to a folder, and both Smile and SmileModManager use it instead of GitHub. The folder contains the files created by `.\smile release <version>` and a `latest.json` shaped like [GitHub's answer](https://api.github.com/repos/FreshMag/Smile/releases/latest): `tag_name`, `body`, and `name` and `digest` for each of the `assets`.

## Commits

Messages follow [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/), because they decide the next version:

| Message | Example | Release |
|---|---|---|
| `fix:` | `fix(manager): keep the imported mod selected` | 1.1.0 → 1.1.1 |
| `feat:` | `feat: sub-menus in mod settings` | 1.1.0 → 1.2.0 |
| `feat!:`, or `BREAKING CHANGE:` at the end of the message | `feat!: new key API` | 1.1.0 → 2.0.0 |
| `docs:`, `test:`, `refactor:`, `chore:`, `ci:` | `docs: fix the guide` | none |

`!` is for changes that stop existing mods from working.

## Releases

Every change that reaches `main` is built and tested. If the commits contain something to release, [semantic-release](https://semantic-release.gitbook.io) does everything by itself:

1. it works out the version, writes it to `Version.props` and updates `CHANGELOG.md`;
2. it runs `.\smile release <version>`, which builds, tests and creates the files in `dist`;
3. it saves the two files to the repository, creates the tag and publishes the release with the files attached.

| File | Contents |
|---|---|
| `SmileModManager.exe` | The program, with Smile and BepInEx inside |
| `Smile-<version>.zip` | Smile and BepInEx, to install by hand |
| `<Mod>-<version>.smile` | One for each folder in `mods` |
| `SHA256SUMS.txt` | The hashes of the files |

`SmileModManager.exe` and `Smile-<version>.zip` are also what installed copies download to update themselves: don't rename them, and don't publish releases without them.

Don't change `Version.props`, `CHANGELOG.md` or the tags by hand.

**Mods have their own version.** If you change one, update `version` in its `mod.json` and in the `.csproj`, and `minSmileVersion` if it uses something new in Smile.

## What doesn't belong in the repository

- Game files or decompiled code. `.reference` and `.tools` are excluded on purpose
- Saves, logs and build output
- Graphics, sounds or models you don't have the rights to
