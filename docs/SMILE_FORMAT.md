# The .smile format

A `.smile` file is a zip with another name: any zip program can create and open it. It contains a single mod.

```
MyMod-1.0.0.smile
  mod.json            required, at the top level
  preview.png         cover
  README.md           long description
  CHANGELOG.md        what's new
  screenshots\*.png   more images, in alphabetical order
  MyMod.dll           the code, if any
  assets\...          graphics, models, sounds, texts
```

Only `mod.json` is required. SmileModManager reads and shows all of this without running anything from the mod. Images, description and contents appear **before** importing.

## Images and texts

| File | Notes |
|---|---|
| `preview.png` | 1280×720. The mod's page shows the central band: keep the subject in the middle. If it is missing, the first screenshot is used |
| `screenshots\` | Start the names with a number to choose the order. A click enlarges them |
| `README.md`, `CHANGELOG.md` | Simple Markdown: headings, lists, **bold**, *italic*, `code`, links to web pages |

`.jpg` and `.jpeg` work too. Limits: 20 MB per image, 512 KB per text.

## mod.json

```json
{
  "format": 1,
  "id": "pesco.sprint",
  "name": "Sprint",
  "version": "1.0.0",
  "author": "pesco",
  "description": "Hold a key to run faster.",
  "assembly": "Sprint.dll",
  "minSmileVersion": "1.0.0",
  "tags": ["movement"],
  "gameVersion": "1.4.2",
  "website": "https://example.com/sprint"
}
```

| Field | Meaning |
|---|---|
| `format` | Version of this format, currently `1`. A newer version is rejected with a request to update |
| `id` | Required and unique: 2 to 64 lowercase letters, digits, `.` `-` `_`. Never change it again: it is how an update finds the mod to replace |
| `name`, `version`, `author`, `description` | Shown in the game and in the manager. The description is a single sentence |
| `assembly` | The DLL. Without it, the mod contains only assets |
| `minSmileVersion` | Minimum version of Smile |
| `tags`, `gameVersion`, `website` | Information for people who download it, shown in the manager |
| `dependencies` | Required mods, e.g. `["pesco.base>=1.2"]`. They are loaded first |
| `loadAfter`, `loadBefore` | Order constraints, which only count if the other mod is on |
| `incompatible` | Mods that can't be on together with this one |
| `enabledByDefault` | If `false`, the mod is off when first imported |

## Creating a package

- From a project in this repository: `.\smile package MyMod` creates `dist\MyMod-1.0.0.smile`.
- From an installed mod: in SmileModManager, **Create package…**
- By hand: zip the contents of the folder and change the extension to `.smile`.

`config.json`, with the player's settings, is never included or imported.

## What importing checks

The package is rejected, without writing anything into the game, if:

- `mod.json` is missing or invalid, or the DLL it names is missing;
- a path leaves the mod's folder or uses names Windows doesn't allow;
- it contains the same file twice, more than 10,000 files or more than 1 GB;
- it contains more than one mod.

A `.zip` is accepted too, even with everything inside a single folder.

When you import a different version of a mod you already have, the old files are replaced; its settings, place in the order and on or off state stay.

These checks cover the files, not their behavior: a mod's code can do anything a program can do once the game runs. Import only mods you trust.
