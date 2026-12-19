# Com'è fatto Boomerang Fu

Analisi della versione 1.4.2 per Windows, fatta con REA, ILSpy e prove nel gioco avviato.

## Tecnologia

| Parte | Cosa usa |
|---|---|
| Motore | Unity 2022.3.62f2, Mono, C# non offuscato |
| Codice del gioco | `Boomerang Fu_Data\Managed\Assembly-CSharp.dll` |
| Comandi | Rewired |
| Audio | FMOD Studio, 190 eventi |
| Menu | Unity UI, TextMeshPro, DOTween |
| Testi | I2 Localization |
| Percorsi dei bot | A* Pathfinding Project |

Il gioco non ha un sistema di script o di mod proprio: si interviene sul codice C# mentre è in memoria.

## Sistemi principali

Sono singleton, raggiungibili da `Game.*` nell'API.

| Classe | Compito |
|---|---|
| `GameManager` | Stato del gioco, partita, round, giocatori, personaggi e cappelli |
| `LevelManager` | Mappe, scaletta della partita, sorteggio dei power-up (`possiblePowerups`) |
| `UIManager` | Pila dei menu: `PushMenu`, `PopMenu` |
| `SettingsManager` | Opzioni, regole (`MatchSettings`), tasti |
| `AudioManager` | Musica ed effetti |
| `DataManager` | Salvataggi |
| `ParticleManager`, `CellManager` | Effetti; fuoco, ghiaccio e melma sul terreno |

**Personaggi.** `Actor` contiene fisica e stati, `Player` deriva da `Actor`. I comandi arrivano da `PlayerInput`, alimentato da `RewiredController` (umani) o `PlayerAI` (bot). L'aspetto è in `Character`.

**Velocità.** La fisica chiede `Player.GetMoveSpeed()` a ogni passo: 200 con il boomerang, 230 senza, ×1,4 con il power-up. Qui si aggancia la mod Corsa.

**Flusso.** Lobby → `GameManager.StartMatch` → `CreatePlayer` → `LevelManager.InitNewLevel` → `StartRound` → `EndRound` → round successivo o `EndMatch`.

**Power-up.** `PowerupType` è a bit, fino a `0x10000`. Smile assegna alle mod i bit da 17 a 30.

**Menu.** Ogni schermata deriva da `UIMenuBase`. Le pagine delle mod sono copie del menu Opzioni, quindi ne hanno grafica, suoni e comportamento.

**Grafica.** Ogni sprite ha la propria texture. I materiali dei personaggi usano lo shader Toony Colors Pro 2 con la texture `<Nome>_DIFF`.

**Audio.** Ogni suono passa da `RuntimeManager.CreateInstance(Guid)`. Per sostituirlo, Smile lascia attivo ma muto l'evento originale e suona il file della mod.

**Salvataggi.** `%USERPROFILE%\AppData\LocalLow\Cranky Watermelon\Boomerang Fu`. Smile non ci scrive.

## Come si inserisce Smile

1. `winhttp.dll` (BepInEx 5.4.23.6) viene caricata dal gioco all'avvio e avvia `Smile.dll`.
2. Smile legge `Mods\*\mod.json` e `Mods\mods.json`, calcola l'ordine e accende le mod.
3. Ogni mod ha il proprio contesto, che registra ciò che fa e lo annulla allo spegnimento.
4. Ogni chiamata a una mod è protetta: un errore viene attribuito alla mod responsabile, che viene fermata se gli errori si ripetono.
