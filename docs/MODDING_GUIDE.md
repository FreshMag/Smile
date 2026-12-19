# Making a mod

## Quick start

```powershell
.\smile new SuperJump pesco
.\smile build SuperJump
.\smile dev
.\smile play
```

With development mode on, after every `smile build` press **F9** in the game to reload the mod. **F10** exports to `Mods\_export` all the graphics and models loaded at that moment, plus lists of sounds, texts and menus: that is where you find the names to use in replacements. The export takes about ten seconds.

You need a copy of this repository and the .NET SDK 11: the steps are in the [README](../README.md#making-a-mod). Complete code to copy from is in `mods\Sprint` (patches, keys, settings) and `mods\Examples` (everything else).

## Structure

```
Mods\MyMod\
  mod.json
  MyMod.dll               optional
  preview.png, README.md  shown by SmileModManager
  screenshots\            more images
  config.json             created by the game
  assets\
    lang\en.json
    replace\textures|models|sounds
```

The fields of `mod.json`, the cover and the other images are described in [The .smile format](SMILE_FORMAT.md).

The order chosen by the player always applies, except where a dependency forces a mod to move. If two mods change the same thing, the one loaded later wins.

## Replacing graphics and sounds without code

All you need is a `mod.json` without `assembly`, plus files with the same names as the game's own:

```
assets\replace\textures\Eggplant_DIFF.png     texture or sprite
assets\replace\models\WoodCrate_01.obj        model
assets\replace\sounds\music\menu.ogg          event:/music/menu
assets\replace\sounds\ui\on.wav               event:/ui/on
```

Audio formats: wav, ogg, mp3, flac. The originals come back when the mod is turned off.

## Code

```csharp
public sealed class MyMod : ModBase
{
    private ConfigEntry<float> strength;
    private KeyBind key;

    protected override void OnLoad()      // once: settings and keys
    {
        strength = Config.Slider("strength", 1.5f, 1f, 3f, 0.1f, "Strength");
        key = Keys.Add("use", "Use", KeyCode.Space, KeyCode.LeftShift, PadButton.LeftStick);
    }

    protected override void OnEnable()    // every time it is turned on: registrations
    {
        Events.PlayerDied += death => UI.ShowMessage(death.Victim.name);
    }
}
```

Other methods: `OnGameReady`, `OnDisable`, `OnUpdate`, `OnLateUpdate`, `OnFixedUpdate`.

**Everything that goes through the properties of `ModBase` is undone by itself** when the mod is turned off: patches, events, buttons, power-ups, modes, sounds, created objects. The only thing left to you is what the mod changes directly in the game's objects: restore it in `OnDisable`. To have a Unity object created by the mod destroyed by itself: `Assets.Own(obj)`.

| Property | What it is for |
|---|---|
| `Game` (static) | Access to the game's systems: `Manager`, `Levels`, `Menus`, `Sound`, `Settings`, `Players`, `Humans`, `Alive`... |
| `Events` | Matches, rounds, deaths, throws, dashes, power-ups, menus. `PlayerDying` and `PowerupStarting` can be canceled |
| `Patches` | Changing any method of the game, even private ones |
| `Config`, `Keys` | Settings, split into menus and sub-menus, and keys: they appear by themselves in Mods |
| `UI` | Buttons in the main and pause menus, pages, messages, on-screen texts |
| `Assets` | The mod's files, texture and model replacement, AssetBundles |
| `Models` | Creating objects, attaching them to characters, changing size and looks |
| `Audio` | Playing files, replacing sounds, adding music |
| `Powerups` | New power-ups, how often the existing ones appear, giving or removing them |
| `GameModes` | New modes |
| `Lang` | Texts from `assets\lang`; `ReplaceGameText` changes the game's own |

Your editor shows a description of every method.

### Settings with menus and sub-menus

`Config` is the mod's page, opened in the game from **Mods** by choosing the mod and then *Settings and order*. `Menu(...)` adds a sub-menu, which can contain others:

```csharp
private ConfigEntry<bool> boss;
private ConfigEntry<float> health;

protected override void OnLoad()
{
    var enemies = Config.Menu("Enemies", "How many and how strong");
    enemies.Number("enemies.count", 3, 1, 10, "How many");

    var page = enemies.Menu("Boss");
    boss = page.Toggle("boss.active", true, "Appears");
    health = page.Slider("boss.health", 2f, 1f, 5f, 0.5f, "Health").ShowIf(() => boss);
}
```

Entries appear in the order they are defined. `Config` and every menu have the same ones:

| Entry | What it shows |
|---|---|
| `Toggle`, `Slider`, `Number`, `Choice` | Yes/No, decimal number, whole number, choice from a list |
| `Menu` | A row that opens another page |
| `Section`, `Text` | Heading and text. `Text(() => "Record: " + record)` updates while the page is open |
| `Button` | A button that runs an action |
| `Key` | A key created with `Keys.Add`. Keys not placed in a menu stay at the bottom of the mod's page |

- Use the value like a variable (`if (boss) ...`); changes apply right away. To react to one: `health.Changed += value => ...`.
- `ShowIf(() => ...)` works on every entry, sub-menus included. Headings and menus left empty disappear by themselves.
- The first parameter is the name in `config.json` and must be unique in the whole mod. As long as you keep it, you can move an entry to another menu without losing the player's choice.
- Holding "reset" restores the defaults of the open page and its sub-menus.
- `Config.Hidden` saves a value without showing it.
- Texts can be keys from `assets\lang`.

This needs Smile 1.1.0: write `"minSmileVersion": "1.1.0"` in `mod.json`. Complete example: `OnLoad` and `CrownSettings` in `mods\Examples\ExamplesMod.cs`.

### Texts and translations

Smile is in English, but your mod can speak other languages too. Put one file per language in `assets\lang`, named after its code: `en.json`, `it.json`, `fr.json`...

```json
{ "strength": "Strength" }
```

Then use the key instead of the text: `Config.Slider("strength", 1.5f, 1f, 3f, 0.1f, "strength")`, or `Lang["strength"]` in code. Smile picks the game's language and falls back to English if a translation is missing.

### Patches

You can use the game's private members as if they were public. Parameters follow Harmony's conventions:

```csharp
protected override void OnEnable() =>
    Patches.Postfix(typeof(Player), "GetMoveSpeed", nameof(Faster));

private static void Faster(Player __instance, ref float __result)
{
    if (__instance.IsHuman()) __result *= 1.2f;
}
```

With `Prefix`, returning `false` skips the original method. Alternatively, `Patches.ApplyAll()` applies all the mod's `[HarmonyPatch]` classes.

### Power-ups

```csharp
var p = Powerups.Add("giant", "Giant", Assets.LoadSprite("giant.png"), Color.magenta);
p.Duration = 8;        // 0 = until the end of the round
p.Weight = 2;          // twice as frequent as the game's own, which count as 1
p.OnStart = player => Models.SetScale(player, 1.6f);
p.OnEnd = player => Models.SetScale(player, 1f);

Powerups.SetWeight(PowerupType.Shield, 0);   // leaves out one of the game's power-ups
```

Icon: 512×512, white on a transparent background. New power-ups join the draw from the next match. At most 14 mod power-ups can be active together.

### Modes

Derive from `GameMode` and register it with `GameModes.Add(...)`. The mode builds on one of the game's own (`BaseType`) and appears in "Game mode → Mod modes". `ConfigureRules` works on a copy of the rules: the player's own are not touched. Complete example: `CrownMode` in `mods\Examples\ExamplesMod.cs`.

### Menus

```csharp
UI.AddPage("Tournament", page =>
{
    page.Header("Tournament");
    page.Toggle("Final only", finalOnly, v => finalOnly = v);
    page.Button("Ranking", "Reset", ResetRanking);
}, inMainMenu: true, inPauseMenu: true);
```

For the game's own menus: `Events.MenuOpened` plus the menu's Unity objects (their structure is in `Mods\_export\menu.txt`).

### Models from Blender

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background model.blend --python tools\export_from_blender.py -- hat.obj
```

Or open the script in Blender's Scripting tab, select the objects and run it. Then:

```csharp
var hat = Models.Create(Assets.LoadMesh("hat.obj"), Assets.LoadTexture("hat.png"));
Models.Attach(player, hat, BodyPart.Head);
```

A character is about 2 units tall. OBJ files don't contain animations: animated models and effects need AssetBundles made with Unity **2022.3.62** and loaded with `Assets.LoadBundle`.

## Limits

- There is no map editor. You can change an existing map from code in `Events.LevelLoaded`; a new one needs an AssetBundle made with Unity.
- Changing only the body of a method already changed by another mod works, but the effect depends on the load order.
- Mods are code that runs on the computer without restrictions: install only the ones you trust.

## Distributing

`.\smile package MyMod` creates `dist\MyMod-1.0.0.smile`, to import with SmileModManager. Add `preview.png`, `README.md` and the `screenshots` folder to the project: SmileModManager shows them to your players. Don't include original game files.
