<div align="center">
  <img src="docs/immagini/smile.png" width="96" alt="">

  # Smile

  Le mod per Boomerang Fu: un motore che le carica nel gioco e un programma per gestirle.

  [![Versione](https://img.shields.io/github/v/release/FreshMag/Smile?label=versione)](https://github.com/FreshMag/Smile/releases/latest)
  [![Compilazione](https://github.com/FreshMag/Smile/actions/workflows/rilascio.yml/badge.svg)](https://github.com/FreshMag/Smile/actions/workflows/rilascio.yml)
  [![Licenza](https://img.shields.io/badge/licenza-Apache--2.0-blue)](LICENSE)

  **[Scarica SmileModManager.exe](https://github.com/FreshMag/Smile/releases/latest/download/SmileModManager.exe)**
</div>

![La finestra di SmileModManager, con le mod a sinistra e la scheda di una mod a destra](docs/immagini/smilemodmanager.png)

- **Smile** è il motore: carica le mod e aggiunge la voce **Mods** al menu del gioco.
- **SmileModManager** installa Smile nel gioco, importa le mod e le gestisce. Rimuove anche tutto, lasciando il gioco com'era.
- I file **`.smile`** sono le mod pronte da importare.

Nessun file originale del gioco viene modificato. Smile è fatto per la versione Steam 1.4.2 su Windows 10 o 11.

## Installazione

1. Scarica **[SmileModManager.exe](https://github.com/FreshMag/Smile/releases/latest/download/SmileModManager.exe)**. È un file solo: mettilo dove vuoi, non si installa.
2. Chiudi Boomerang Fu e apri SmileModManager. Il gioco viene trovato da solo; se non succede, premi **Scegli un'altra cartella…** e indica quella che contiene `Boomerang Fu.exe`.
3. Premi **Installa Smile**.
4. Scarica le mod che vuoi dalla [pagina dei rilasci](https://github.com/FreshMag/Smile/releases/latest), per esempio `Sprint-….smile`, e trascinale nella finestra.
5. Premi **Gioca**. Nel menu principale trovi la voce **Mods**.

Il programma non ha una firma digitale, quindi al primo avvio Windows può mostrare un avviso: **Ulteriori informazioni**, poi **Esegui comunque**. Per controllare il file scaricato, confronta la sua impronta con quella in `SHA256SUMS.txt`, nella stessa pagina:

```powershell
Get-FileHash .\SmileModManager.exe
```

### Aggiornare

Scarica il nuovo `SmileModManager.exe`, aprilo e premi **Aggiorna Smile**. Mod e impostazioni restano al loro posto.

### Rimuovere

In SmileModManager premi la riga in basso a sinistra, con la versione di Smile, poi **Rimuovi Smile…**. Nella cartella restano solo i file originali del gioco. Le mod si possono conservare: tornano se reinstalli Smile.

<details>
<summary>Installare a mano, senza SmileModManager</summary>

1. Scarica `Smile-….zip` dalla [pagina dei rilasci](https://github.com/FreshMag/Smile/releases/latest) ed estrailo nella cartella del gioco, accanto a `Boomerang Fu.exe`.
2. Crea lì la cartella `Mods`. Un file `.smile` è uno zip: estrai ogni mod in una sua cartella, per esempio `Mods\Sprint`.

Per rimuovere tutto cancella `BepInEx`, `Mods`, `winhttp.dll`, `doorstop_config.ini` e `.doorstop_version`.
</details>

## Mod incluse

- **Corsa** (`Sprint`): si corre a velocità ×1,5 tenendo premuto **Spazio** (tastiera 1), **Maiusc sinistro** (tastiera 2) o la **levetta sinistra** (gamepad). Mentre si mira o si richiama il boomerang non ha effetto.
- **Esempi**: il power-up "Gigante", la modalità "Caccia alla corona" e menu di impostazioni. È pensata per chi vuole creare mod; appena importata è spenta.

## Nel gioco

La voce **Mods** elenca le mod nell'ordine di caricamento. I cambiamenti valgono subito e restano salvati.

| Azione | Tastiera |
|---|---|
| Accendere o spegnere una mod | Invio, oppure ← → |
| Aprire impostazioni, tasti e ordine di caricamento della mod | L |
| Ripristinare i valori iniziali della pagina aperta | L tenuto premuto |
| Cambiare un tasto | Invio, poi il nuovo tasto. Backspace lo toglie, Esc annulla |

Con il gamepad si usano i pulsanti indicati in fondo alla pagina. Ogni mod può avere le proprie impostazioni, divise in menu e sotto-menu:

![Una pagina di impostazioni della mod Esempi nel gioco](docs/immagini/impostazioni.png)

## In SmileModManager

| Per | Si fa così |
|---|---|
| Importare una mod | Trascina il file `.smile` nella finestra, oppure **Importa una mod…**. Prima di confermare si vedono immagini, descrizione e contenuto |
| Accendere o spegnere | L'interruttore accanto al nome. La faccina sorride se la mod è attiva, dorme se è spenta, è triste se non può partire: il motivo è scritto sotto il nome |
| Cambiare l'ordine di caricamento | Trascina la riga, oppure Alt+↑ e Alt+↓. Se due mod cambiano la stessa cosa, vince quella caricata dopo |
| Condividere una mod | **Crea pacchetto…** nella sua scheda |
| Giocare una volta senza mod | Riga in basso a sinistra, poi **Metti in pausa le mod** |

Mentre il gioco è aperto il manager non cambia niente: usa il menu **Mods** del gioco. Le mod rimosse vanno nel Cestino.

## Creare una mod

Servono il gioco, [Git](https://git-scm.com) e il [.NET SDK 11](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/FreshMag/Smile
cd Smile
.\smile installa
.\smile nuova SuperSalto iltuonome
.\smile compila SuperSalto
```

`installa` mette nel gioco Smile e le mod incluse, `nuova` crea il progetto in `mods\SuperSalto`, `compila` lo copia nel gioco. `.\smile pacchetto SuperSalto` crea il file `.smile` da condividere. Per sostituire solo grafica e suoni non serve scrivere codice.

- [Guida per creare mod](docs/GUIDA_MOD.md): tasti, impostazioni, power-up, modalità, menu, modelli, suoni
- [Il formato `.smile`](docs/FORMATO_SMILE.md)
- [Com'è fatto il gioco](docs/ANALISI_GIOCO.md)

## Se qualcosa non va

- **Una mod si è fermata.** Una mod che continua a dare errori viene fermata da sola; il motivo compare nel menu Mods.
- **Serve capire che cosa è successo.** In SmileModManager premi **Apri il registro** (`BepInEx\LogOutput.log` nella cartella del gioco). Allegalo quando [segnali un problema](https://github.com/FreshMag/Smile/issues), con le versioni di Smile e delle mod.
- **Il gioco si è aggiornato e non parte più.** Metti in pausa le mod e controlla se c'è una nuova versione di Smile.
- **I file originali sono rovinati.** In SmileModManager premi **Verifica i file con Steam**.

Le mod sono programmi e nel gioco possono fare ciò che può fare un programma: importa solo quelle di cui ti fidi.

## Contribuire

[CONTRIBUTING.md](CONTRIBUTING.md) spiega come compilare, provare e proporre modifiche, e come nascono i rilasci. Le novità di ogni versione sono nella [pagina dei rilasci](https://github.com/FreshMag/Smile/releases).

## Licenza

Smile è distribuito con licenza [Apache 2.0](LICENSE). I pacchetti contengono BepInEx, UnityDoorstop, HarmonyX, MonoMod, Mono.Cecil e Newtonsoft.Json, ognuno con la [propria licenza](manager/SmileModManager/Resources/LICENZE.txt).

È un progetto amatoriale, non collegato a Cranky Watermelon né approvato da loro. Boomerang Fu e la sua grafica, visibile nelle immagini, appartengono ai rispettivi autori. Per usare Smile serve una copia del gioco.
