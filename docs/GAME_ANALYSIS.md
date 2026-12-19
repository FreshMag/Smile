# How Boomerang Fu works

Analysis of version 1.4.2 for Windows, made with REA, ILSpy and tests in the running game.

## Technology

| Part | What it uses |
|---|---|
| Engine | Unity 2022.3.62f2, Mono, unobfuscated C# |
| Game code | `Boomerang Fu_Data\Managed\Assembly-CSharp.dll` |
| Input | Rewired |
| Audio | FMOD Studio, 190 events |
| Menus | Unity UI, TextMeshPro, DOTween |
| Texts | I2 Localization |
| Bot pathfinding | A* Pathfinding Project |

The game has no scripting or modding system of its own: mods act on the C# code while it is in memory.

## Main systems

They are singletons, reachable through `Game.*` in the API.

| Class | Role |
|---|---|
| `GameManager` | Game state, match, rounds, players, characters and hats |
| `LevelManager` | Maps, match playlist, power-up draw (`possiblePowerups`) |
| `UIManager` | Menu stack: `PushMenu`, `PopMenu` |
| `SettingsManager` | Options, rules (`MatchSettings`), keys |
| `AudioManager` | Music and effects |
| `DataManager` | Saves |
| `ParticleManager`, `CellManager` | Effects; fire, ice and slime on the ground |

**Characters.** `Actor` holds physics and states, `Player` derives from `Actor`. Input comes from `PlayerInput`, fed by `RewiredController` (humans) or `PlayerAI` (bots). The looks are in `Character`.

**Speed.** The physics asks for `Player.GetMoveSpeed()` at every step: 200 with the boomerang, 230 without it, ×1.4 with the power-up. This is where the Sprint mod hooks in.

**Flow.** Lobby → `GameManager.StartMatch` → `CreatePlayer` → `LevelManager.InitNewLevel` → `StartRound` → `EndRound` → next round or `EndMatch`.

**Power-ups.** `PowerupType` is a bit field, up to `0x10000`. Smile gives mods bits 17 to 30.

**Menus.** Every screen derives from `UIMenuBase`. Mod pages are copies of the Options menu, so they share its graphics, sounds and behavior.

**Graphics.** Every sprite has its own texture. Character materials use the Toony Colors Pro 2 shader with the `<Name>_DIFF` texture.

**Audio.** Every sound goes through `RuntimeManager.CreateInstance(Guid)`. To replace one, Smile keeps the original event running but silent and plays the mod's file.

**Saves.** `%USERPROFILE%\AppData\LocalLow\Cranky Watermelon\Boomerang Fu`. Smile doesn't write there.

## How Smile gets in

1. The game loads `winhttp.dll` (BepInEx 5.4.23.6) at startup, which starts `Smile.dll`.
2. Smile reads `Mods\*\mod.json` and `Mods\mods.json`, works out the order and turns the mods on.
3. Each mod has its own context, which records what it does and undoes it when the mod is turned off.
4. Every call to a mod is guarded: an error is attributed to the mod responsible, which is stopped if errors keep coming.
