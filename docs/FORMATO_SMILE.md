# Il formato .smile

Un file `.smile` è uno zip con un altro nome: si crea e si apre con qualsiasi programma per gli zip. Contiene una sola mod.

```
MiaMod-1.0.0.smile
  mod.json            obbligatorio, al primo livello
  preview.png         copertina
  README.md           descrizione lunga
  CHANGELOG.md        novità
  screenshots\*.png   altre immagini, in ordine alfabetico
  MiaMod.dll          il codice, se c'è
  assets\...          grafica, modelli, suoni, testi
```

Solo `mod.json` è obbligatorio. SmileModManager legge e mostra tutto questo **prima** di importare, senza eseguire niente della mod.

## Immagini e testi

| File | Indicazioni |
|---|---|
| `preview.png` | 1280×720. Nella scheda si vede la fascia centrale: tieni il soggetto al centro. Se manca, si usa la prima schermata |
| `screenshots\` | Nomi che iniziano con un numero per scegliere l'ordine. Un clic le ingrandisce |
| `README.md`, `CHANGELOG.md` | Markdown semplice: titoli, elenchi, **grassetto**, *corsivo*, `codice`, link a pagine web |

Vanno bene anche `.jpg` e `.jpeg`. Limite: 20 MB per immagine, 512 KB per testo.

## mod.json

```json
{
  "format": 1,
  "id": "pesco.sprint",
  "name": "Corsa",
  "version": "1.0.0",
  "author": "pesco",
  "description": "Tieni premuto un tasto per correre più veloce.",
  "assembly": "Sprint.dll",
  "minSmileVersion": "1.0.0",
  "tags": ["movimento"],
  "gameVersion": "1.4.2",
  "website": "https://example.com/corsa"
}
```

| Campo | Significato |
|---|---|
| `format` | Versione di questo formato, oggi `1`. Una versione più recente viene rifiutata con l'invito ad aggiornare |
| `id` | Obbligatorio e unico: da 2 a 64 tra minuscole, cifre, `.` `-` `_`. Non va più cambiato: è così che un aggiornamento trova la mod da sostituire |
| `name`, `version`, `author`, `description` | Mostrati nel gioco e nel manager. La descrizione è una frase sola |
| `assembly` | La DLL. Se manca, la mod è di soli contenuti |
| `minSmileVersion` | Versione minima di Smile |
| `tags`, `gameVersion`, `website` | Informazioni per chi la scarica, mostrate nel manager |
| `dependencies` | Mod obbligatorie, es. `["pesco.base>=1.2"]`. Vengono caricate prima |
| `loadAfter`, `loadBefore` | Vincoli di ordine, validi solo se l'altra mod è attiva |
| `incompatible` | Mod che non possono essere attive insieme a questa |
| `enabledByDefault` | Se `false`, appena importata è spenta |

## Creare un pacchetto

- Da un progetto di questa cartella: `.\smile pacchetto MiaMod` crea `dist\MiaMod-1.0.0.smile`.
- Da una mod installata: in SmileModManager, **Crea pacchetto…**
- A mano: comprimi in zip il contenuto della cartella e cambia l'estensione in `.smile`.

`config.json`, con le impostazioni di chi gioca, non viene mai incluso né importato.

## Che cosa controlla l'importazione

Il pacchetto viene rifiutato, senza scrivere niente nel gioco, se:

- `mod.json` manca o non è valido, oppure manca la DLL che indica;
- un percorso esce dalla cartella della mod o usa nomi che Windows non ammette;
- contiene due volte lo stesso file, più di 10.000 file o più di 1 GB;
- contiene più di una mod.

Si accetta anche uno `.zip`, pure con tutto dentro una sola cartella.

Importando una versione diversa di una mod già presente, i vecchi file vengono sostituiti; restano impostazioni, posto nell'ordine e stato acceso o spento.

Questi controlli riguardano i file, non il comportamento: il codice di una mod nel gioco può fare ciò che può fare un programma. Importa solo mod di cui ti fidi.
