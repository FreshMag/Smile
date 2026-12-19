# Creare una mod

## Partenza rapida

```powershell
.\smile nuova SuperSalto pesco
.\smile compila SuperSalto
.\smile sviluppo
.\smile gioca
```

Con la modalità sviluppo accesa, dopo ogni `smile compila` basta premere **F9** nel gioco per ricaricare la mod. **F10** esporta in `Mods\_export` tutta la grafica e i modelli caricati in quel momento, più gli elenchi di suoni, testi e menu: da lì si prendono i nomi da usare nelle sostituzioni. L'esportazione dura una decina di secondi.

Servono una copia di questo repository e il .NET SDK 11: i passaggi sono nel [README](../README.md#creare-una-mod). Il codice completo da cui copiare è in `mods\Sprint` (patch, tasti, impostazioni) e `mods\Esempi` (tutto il resto).

## Struttura

```
Mods\MiaMod\
  mod.json
  MiaMod.dll              facoltativa
  preview.png, README.md  mostrati da SmileModManager
  screenshots\            altre immagini
  config.json             creato dal gioco
  assets\
    lang\it.json, en.json
    replace\textures|models|sounds
```

I campi di `mod.json`, la copertina e le altre immagini sono descritti in [Il formato .smile](FORMATO_SMILE.md).

L'ordine scelto dal giocatore vale sempre, tranne dove una dipendenza obbliga a spostare una mod. Se due mod cambiano la stessa cosa, vince quella caricata dopo.

## Sostituire grafica e suoni senza codice

Basta `mod.json` senza `assembly`, più i file con lo stesso nome di quelli del gioco:

```
assets\replace\textures\Eggplant_DIFF.png     texture o sprite
assets\replace\models\WoodCrate_01.obj        modello
assets\replace\sounds\music\menu.ogg          event:/music/menu
assets\replace\sounds\ui\on.wav               event:/ui/on
```

Formati audio: wav, ogg, mp3, flac. Spegnendo la mod tornano gli originali.

## Codice

```csharp
public sealed class MiaMod : ModBase
{
    private ConfigEntry<float> forza;
    private KeyBind tasto;

    protected override void OnLoad()      // una volta: impostazioni e tasti
    {
        forza = Config.Slider("forza", 1.5f, 1f, 3f, 0.1f, "Forza");
        tasto = Keys.Add("usa", "Usa", KeyCode.Space, KeyCode.LeftShift, PadButton.LeftStick);
    }

    protected override void OnEnable()    // a ogni accensione: registrazioni
    {
        Events.PlayerDied += morte => UI.ShowMessage(morte.Victim.name);
    }
}
```

Altri metodi: `OnGameReady`, `OnDisable`, `OnUpdate`, `OnLateUpdate`, `OnFixedUpdate`.

**Tutto ciò che passa dalle proprietà di `ModBase` viene annullato da solo** quando la mod si spegne: patch, eventi, pulsanti, power-up, modalità, suoni, oggetti creati. A mano resta solo ciò che la mod cambia direttamente negli oggetti del gioco: si ripristina in `OnDisable`. Per distruggere da solo un oggetto Unity creato dalla mod: `Assets.Own(oggetto)`.

| Proprietà | A cosa serve |
|---|---|
| `Game` (statica) | Accesso ai sistemi del gioco: `Manager`, `Levels`, `Menus`, `Sound`, `Settings`, `Players`, `Humans`, `Alive`... |
| `Events` | Partite, round, morti, lanci, scatti, power-up, menu. `PlayerDying` e `PowerupStarting` si possono annullare |
| `Patches` | Modificare qualsiasi metodo del gioco, anche privato |
| `Config`, `Keys` | Impostazioni, divise in menu e sotto-menù, e tasti: compaiono da soli in Mods |
| `UI` | Pulsanti nel menu principale e di pausa, pagine, messaggi, testi a schermo |
| `Assets` | File della mod, sostituzione di texture e modelli, AssetBundle |
| `Models` | Creare oggetti, agganciarli ai personaggi, cambiare dimensione e aspetto |
| `Audio` | Suonare file, sostituire suoni, aggiungere musiche |
| `Powerups` | Nuovi power-up, frequenza di quelli esistenti, darli o toglierli |
| `GameModes` | Nuove modalità |
| `Lang` | Testi tradotti da `assets\lang`; `ReplaceGameText` cambia quelli del gioco |

Le descrizioni di ogni metodo compaiono nell'editor.

### Impostazioni con menu e sotto-menù

`Config` è la pagina della mod, che si apre nel gioco da **Mods**, scegliendo la mod e poi *Impostazioni e ordine*. `Menu(...)` aggiunge un sotto-menù, che può contenerne altri:

```csharp
private ConfigEntry<bool> boss;
private ConfigEntry<float> vita;

protected override void OnLoad()
{
    var nemici = Config.Menu("Nemici", "Quanti e quanto forti");
    nemici.Number("nemici.quanti", 3, 1, 10, "Quanti");

    var pagina = nemici.Menu("Boss");
    boss = pagina.Toggle("boss.attivo", true, "Compare");
    vita = pagina.Slider("boss.vita", 2f, 1f, 5f, 0.5f, "Vita").ShowIf(() => boss);
}
```

Le voci compaiono nell'ordine in cui sono definite. `Config` e ogni menu hanno le stesse:

| Voce | Cosa mostra |
|---|---|
| `Toggle`, `Slider`, `Number`, `Choice` | Sì/No, numero con decimali, numero intero, scelta da un elenco |
| `Menu` | Riga che apre un'altra pagina |
| `Section`, `Text` | Titolo e testo. `Text(() => "Record: " + record)` si aggiorna mentre la pagina è aperta |
| `Button` | Pulsante che esegue un'azione |
| `Key` | Un tasto creato con `Keys.Add`. Quelli non messi in un menu restano in fondo alla pagina della mod |

- Il valore si usa come una variabile (`if (boss) ...`) e vale subito. Per reagire a un cambio: `vita.Changed += nuova => ...`.
- `ShowIf(() => ...)` funziona su ogni voce, anche sui sotto-menù. Titoli e menu rimasti vuoti scompaiono da soli.
- Il primo parametro è il nome in `config.json` e deve essere unico in tutta la mod. Se non lo cambi, puoi spostare una voce in un altro menu senza far perdere la scelta al giocatore.
- Tenere premuto "ripristina" riporta ai valori iniziali la pagina aperta e i suoi sotto-menù.
- `Config.Hidden` salva un valore senza mostrarlo.
- I testi possono essere chiavi di `assets\lang`.

Serve Smile 1.1.0: scrivi `"minSmileVersion": "1.1.0"` in `mod.json`. Esempio completo: `OnLoad` e `CrownSettings` in `mods\Esempi\EsempiMod.cs`.

### Patch

I membri privati del gioco si usano come se fossero pubblici. I parametri seguono le convenzioni di Harmony:

```csharp
protected override void OnEnable() =>
    Patches.Postfix(typeof(Player), "GetMoveSpeed", nameof(PiuVeloce));

private static void PiuVeloce(Player __instance, ref float __result)
{
    if (__instance.IsHuman()) __result *= 1.2f;
}
```

Con `Prefix`, restituire `false` salta il metodo originale. In alternativa `Patches.ApplyAll()` applica tutte le classi `[HarmonyPatch]` della mod.

### Power-up

```csharp
var p = Powerups.Add("gigante", "Gigante", Assets.LoadSprite("gigante.png"), Color.magenta);
p.Duration = 8;        // 0 = fino a fine round
p.Weight = 2;          // due volte più frequente di quelli del gioco, che valgono 1
p.OnStart = player => Models.SetScale(player, 1.6f);
p.OnEnd = player => Models.SetScale(player, 1f);

Powerups.SetWeight(PowerupType.Shield, 0);   // esclude un power-up del gioco
```

Icona: 512×512, bianca su fondo trasparente. Entrano nel sorteggio dalla partita successiva. Massimo 14 power-up di mod attivi insieme.

### Modalità

Si eredita da `GameMode` e si registra con `GameModes.Add(...)`. La modalità si appoggia a una di quelle del gioco (`BaseType`) e compare in "Modalità di gioco → Modalità mod". `ConfigureRules` lavora su una copia delle regole: quelle del giocatore non vengono toccate. Esempio completo: `CrownMode` in `mods\Esempi\EsempiMod.cs`.

### Menu

```csharp
UI.AddPage("Torneo", page =>
{
    page.Header("Torneo");
    page.Toggle("Solo finale", soloFinale, v => soloFinale = v);
    page.Button("Classifica", "Azzera", Azzera);
}, inMainMenu: true, inPauseMenu: true);
```

Per i menu del gioco: `Events.MenuOpened` più gli oggetti Unity del menu (la struttura è in `Mods\_export\menu.txt`).

### Modelli da Blender

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" --background modello.blend --python tools\esporta_da_blender.py -- cappello.obj
```

Oppure si apre lo script nella scheda Scripting di Blender, si selezionano gli oggetti e lo si esegue. Poi:

```csharp
var cappello = Models.Create(Assets.LoadMesh("cappello.obj"), Assets.LoadTexture("cappello.png"));
Models.Attach(player, cappello, BodyPart.Head);
```

Un personaggio è alto circa 2 unità. Gli OBJ non contengono animazioni: per modelli animati o effetti servono AssetBundle creati con Unity **2022.3.62** e letti con `Assets.LoadBundle`.

## Limiti

- Non c'è un editor di mappe. Una mappa esistente si può cambiare da codice in `Events.LevelLoaded`; per una nuova serve un AssetBundle fatto con Unity.
- Cambiare solo il corpo di un metodo già modificato da un'altra mod funziona, ma l'effetto dipende dall'ordine di caricamento.
- Le mod sono codice eseguito sul computer senza restrizioni: installa solo quelle di cui ti fidi.

## Distribuire

`.\smile pacchetto MiaMod` crea `dist\MiaMod-1.0.0.smile`, da importare con SmileModManager. Metti nel progetto `preview.png`, `README.md` e la cartella `screenshots`: sono ciò che si vede prima di importare. Non includere file originali del gioco.
