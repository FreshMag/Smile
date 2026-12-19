# Contribuire a Smile

## Che cosa serve

- Windows 10 o 11
- [.NET SDK 11](https://dotnet.microsoft.com/download)
- Boomerang Fu, per provare nel gioco. Per compilare non è necessario

```powershell
git clone https://github.com/FreshMag/Smile
cd Smile
.\smile prepara
.\smile prova
```

`prepara` scarica in `.tools` la versione ufficiale di BepInEx e ne controlla l'impronta. `prova` compila tutto ed esegue le prove automatiche, senza toccare il gioco.

Se il gioco non è in `C:\Program Files (x86)\Steam\steamapps\common\Boomerang Fu`, imposta la variabile d'ambiente `BOOMERANGFU_DIR` oppure crea `local.props` accanto a questo file:

```xml
<Project><PropertyGroup><GameDir>D:\Giochi\Boomerang Fu</GameDir></PropertyGroup></Project>
```

## Comandi

`.\smile` senza argomenti li elenca tutti. I più usati:

| Comando | Che cosa fa |
|---|---|
| `.\smile installa` | Compila Smile e tutte le mod e le mette nel gioco |
| `.\smile compila` | Compila Smile e lo mette nel gioco |
| `.\smile compila Sprint` | Compila una mod e la mette nel gioco |
| `.\smile pacchetto Sprint` | Crea `dist\Sprint-<versione>.smile` |
| `.\smile manager` | Crea `dist\SmileModManager.exe` |
| `.\smile prova` | Compila il manager ed esegue le prove |
| `.\smile senzamod` / `conmod` | Avvia il gioco senza mod, o di nuovo con le mod |
| `.\smile registro` | Mostra le ultime righe del registro |

## Cartelle

| Cartella | Contenuto |
|---|---|
| `src\Smile` | Il motore e la sua API |
| `manager` | SmileModManager e le sue prove |
| `mods` | Sorgenti delle mod incluse |
| `templates\mod` | Base usata da `smile nuova` |
| `riferimenti` | Nomi e firme del gioco, per compilare dove il gioco non c'è |
| `tools` | Comandi di `smile`, esportazione da Blender, generatore dei riferimenti |
| `tests` | Prove dell'ordine di caricamento e collaudo nel gioco |
| `docs` | Guide |

## Compilare senza il gioco

I file del gioco sono protetti da copyright e non possono stare nel repository. GitHub Actions compila quindi con le librerie in `riferimenti`, che contengono solo i nomi e le firme usati da Smile e dalle mod incluse: nessun codice né risorsa del gioco. [ELENCO.txt](riferimenti/ELENCO.txt) riporta tutto ciò che contengono. Il codice prodotto è lo stesso che si ottiene compilando con il gioco.

Se una modifica usa una parte del gioco, di Unity o di un'altra libreria che prima non serviva, aggiorna la cartella e includila nel commit:

```powershell
.\smile riferimenti
```

Serve il gioco. Se te ne dimentichi, la compilazione su GitHub non riesce e indica il nome che manca. Per fare la stessa verifica sul tuo computer:

```powershell
dotnet build src\Smile -c Release -p:SenzaGioco=true
```

## Provare nel gioco

`tests\game.ps1` avvia il gioco in finestra, senza audio e con una copia dei salvataggi, così quelli veri non cambiano. Prima va compilato il plugin di collaudo:

```powershell
dotnet build tests\Harness -c Release
.\tests\game.ps1 -Dir C:\Temp\collaudo
```

`tests/run.sh` compila uno degli script in `tests/scripts` e lo esegue nel gioco aperto. Si usa da Git Bash:

```bash
tests/run.sh C:/Temp/collaudo tests/scripts/config1.cs
```

Alla fine chiudi il gioco e cancella `BepInEx\plugins\FuHarness` dalla sua cartella.

## Commit

I messaggi seguono i [Conventional Commits](https://www.conventionalcommits.org/it/v1.0.0/), perché decidono la versione successiva:

| Messaggio | Esempio | Rilascio |
|---|---|---|
| `fix:` | `fix(manager): la mod importata resta selezionata` | 1.1.0 → 1.1.1 |
| `feat:` | `feat: sotto-menu nelle impostazioni delle mod` | 1.1.0 → 1.2.0 |
| `feat!:`, o `BREAKING CHANGE:` in fondo al messaggio | `feat!: nuova API dei tasti` | 1.1.0 → 2.0.0 |
| `docs:`, `test:`, `refactor:`, `chore:`, `ci:` | `docs: correggi la guida` | nessuno |

`!` serve quando le mod già fatte smettono di funzionare.

## Rilasci

Ogni modifica che arriva su `main` viene compilata e provata. Se tra i commit c'è qualcosa da rilasciare, [semantic-release](https://semantic-release.gitbook.io) fa tutto da solo:

1. calcola la versione, la scrive in `Version.props` e aggiorna `CHANGELOG.md`;
2. esegue `.\smile rilascio <versione>`, che compila, prova e crea i file in `dist`;
3. salva i due file nel repository, crea il tag e pubblica il rilascio con i file allegati.

| File | Contenuto |
|---|---|
| `SmileModManager.exe` | Il programma, con Smile e BepInEx all'interno |
| `Smile-<versione>.zip` | Smile e BepInEx, per l'installazione a mano |
| `<Mod>-<versione>.smile` | Una per ogni cartella in `mods` |
| `SHA256SUMS.txt` | Le impronte dei file |

Non cambiare a mano `Version.props`, `CHANGELOG.md` o i tag.

**Le mod hanno una versione propria.** Se ne modifichi una, aggiorna `version` nel suo `mod.json` e nel `.csproj`, e `minSmileVersion` se usa qualcosa di nuovo in Smile.

## Che cosa non va nel repository

- File del gioco o codice decompilato. `.reference` e `.tools` sono esclusi apposta
- Salvataggi, registri e file compilati
- Grafica, suoni o modelli di cui non hai i diritti
