# Smile: gestione delle mod di Boomerang Fu da riga di comando. Senza argomenti mostra l'aiuto.
param(
    [Parameter(Position = 0)][string]$Comando = 'aiuto',
    [Parameter(Position = 1)][string]$Nome,
    [Parameter(Position = 2)][string]$Valore
)
$ErrorActionPreference = 'Stop'
trap { [Console]::Error.WriteLine('Errore: ' + $_.Exception.Message); exit 1 }
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path $PSScriptRoot
$utf8 = New-Object Text.UTF8Encoding $false

function Get-GameDir {
    $props = Join-Path $root 'local.props'
    if (Test-Path $props) {
        $dir = ([xml](Get-Content $props -Raw)).Project.PropertyGroup.GameDir
        if ($dir) { return $dir }
    }
    if ($env:BOOMERANGFU_DIR) { return $env:BOOMERANGFU_DIR }
    return 'C:\Program Files (x86)\Steam\steamapps\common\Boomerang Fu'
}
$game = Get-GameDir
# Questi comandi servono anche dove il gioco non c'è, per esempio su GitHub Actions.
$withoutGame = 'aiuto', 'prepara', 'nuova', 'pacchetto', 'manager', 'prova', 'rilascio', 'gioca'
if ($Comando -notin $withoutGame -and -not (Test-Path "$game\Boomerang Fu.exe")) { throw "Gioco non trovato in '$game'. Imposta GameDir in local.props (vedi CONTRIBUTING.md)." }
$modsDir = Join-Path $game 'Mods'
$listFile = Join-Path $modsDir 'mods.json'

function Test-Running { [bool](Get-Process 'Boomerang Fu' -ErrorAction SilentlyContinue) }
function Assert-Closed { if (Test-Running) { throw 'Chiudi il gioco: le sue scelte nel menu Mods sovrascriverebbero questa modifica.' } }

function Read-Mods {
    # Stesso ordine del gioco: prima quelle in mods.json, poi le nuove.
    $saved = @()
    if (Test-Path $listFile) { $saved = @((Get-Content $listFile -Raw -Encoding UTF8 | ConvertFrom-Json).mods) }
    $found = @()
    if (Test-Path $modsDir) {
        foreach ($d in Get-ChildItem $modsDir -Directory | Sort-Object Name) {
            $file = Join-Path $d.FullName 'mod.json'
            if (-not (Test-Path $file)) { continue }
            try { $m = Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json } catch { Write-Warning "$($d.Name): mod.json non valido"; continue }
            $index = -1
            for ($i = 0; $i -lt $saved.Count; $i++) { if ($saved[$i].id -eq $m.id) { $index = $i } }
            $on = if ($index -ge 0) { $saved[$index].enabled } elseif ($null -ne $m.enabledByDefault) { $m.enabledByDefault } else { $true }
            $name = if ($m.name) { $m.name } else { $m.id }
            $found += [pscustomobject]@{ Id = $m.id; Nome = $name; Versione = $m.version; Attiva = [bool]$on; Cartella = $d.Name
                Posto = $(if ($index -ge 0) { $index } else { 100000 + $found.Count }) }
        }
    }
    return @($found | Sort-Object Posto)
}

function Save-Mods($mods) {
    $data = [ordered]@{ mods = @($mods | ForEach-Object { [ordered]@{ id = $_.Id; enabled = $_.Attiva } }) }
    [IO.File]::WriteAllText($listFile, ($data | ConvertTo-Json -Depth 4), $utf8)
}

function Find-Mod($mods, $name) {
    if (-not $name) { throw 'Indica il nome, l''id o la cartella della mod.' }
    $hit = @($mods | Where-Object { $_.Id -eq $name -or $_.Nome -eq $name -or $_.Cartella -eq $name })
    if ($hit.Count -ne 1) { throw "Mod non trovata: $name. Usa 'smile elenco'." }
    return $hit[0]
}

function Show-Mods {
    $n = 0
    $mods = Read-Mods
    if ($mods.Count -eq 0) { 'Nessuna mod installata.'; return }
    $mods | ForEach-Object { $n++; [pscustomobject]@{ '#' = $n; Stato = $(if ($_.Attiva) { 'Attiva' } else { 'Spenta' }); Nome = $_.Nome; Versione = $_.Versione; Id = $_.Id } } | Format-Table -AutoSize
}

function Invoke-Build($project) { Invoke-BuildOnly $project '-p:Deploy=true' }

# I messaggi di dotnet si mostrano solo se la compilazione non riesce.
function Invoke-BuildOnly($project, [string[]]$Options) {
    $output = & dotnet build $project -c Release -v q --nologo '-clp:ErrorsOnly;NoSummary' @Options
    if ($LASTEXITCODE -ne 0) { $output; throw "Compilazione non riuscita: $project" }
}

function Get-ModProjects { Get-ChildItem "$root\mods" -Directory | Where-Object { Test-Path "$($_.FullName)\mod.json" } | ForEach-Object Name }

# BepInEx non è nel repository: si scarica la versione ufficiale e se ne controlla l'impronta.
$bepVersion = '5.4.23.6'
$bepHash = '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'
$bepDir = "$root\.tools\bepinex\$bepVersion"
function Get-BepInEx {
    if (Test-Path "$bepDir\BepInEx\core\BepInEx.dll") { return }
    $file = "BepInEx_win_x64_$bepVersion.zip"
    $zip = "$root\.tools\bepinex\$file"
    New-Item -ItemType Directory -Force (Split-Path $zip) | Out-Null
    if (-not (Test-Path $zip)) {
        $ProgressPreference = 'SilentlyContinue'
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest "https://github.com/BepInEx/BepInEx/releases/download/v$bepVersion/$file" -OutFile $zip -UseBasicParsing
    }
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $bepHash) { Remove-Item $zip; throw "Il file scaricato non è quello atteso: $file. Riprova." }
    Expand-Archive $zip $bepDir -Force
    "BepInEx $bepVersion pronto in .tools."
}

# Non Compress-Archive: scrive i percorsi con la barra rovesciata, fuori dallo standard zip.
function New-Zip($folder, $path, [string[]]$Except) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    if (Test-Path $path) { Remove-Item $path }
    $zip = [IO.Compression.ZipFile]::Open($path, 'Create')
    try {
        foreach ($f in Get-ChildItem $folder -Recurse -File -Force) {
            $entry = $f.FullName.Substring($folder.Length + 1).Replace('\', '/')
            if ($entry -in $Except) { continue }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $entry, 'Optimal')
        }
    } finally { $zip.Dispose() }
}

function Build-Manager {
    Get-BepInEx
    Invoke-BuildOnly "$root\manager\SmileModManager"
    New-Item -ItemType Directory -Force "$root\dist" | Out-Null
    Copy-Item "$root\manager\SmileModManager\bin\Release\SmileModManager.exe" "$root\dist"
    "Pronto: $root\dist\SmileModManager.exe"
}

function Build-Package($name) {
    $project = Get-ModProject $name
    Get-BepInEx
    Invoke-BuildOnly "$root\src\Smile"
    $stage = Join-Path $root 'dist\.lavoro'
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    Invoke-BuildOnly $project '-p:Deploy=true', "-p:ModDeployDir=$stage"
    $version = (Get-Content "$project\mod.json" -Raw -Encoding UTF8 | ConvertFrom-Json).version
    $package = Join-Path $root "dist\$name-$version.smile"
    New-Zip $stage $package
    Remove-Item $stage -Recurse -Force
    "Pronta: $package (si importa con SmileModManager)"
}

# Le prove del manager usano ciò che prepara la sua compilazione: va compilato prima.
function Invoke-Tests {
    foreach ($test in @('tests\LoadOrder', 'LoadOrderTests'), @('manager\Tests', 'SmileTests')) {
        Invoke-BuildOnly "$root\$($test[0])"
        & "$root\$($test[0])\bin\Release\$($test[1]).exe"
        if ($LASTEXITCODE -ne 0) { throw "Prove non riuscite: $($test[0])" }
    }
}

function Get-ModProject($name) {
    $dir = Join-Path $root "mods\$name"
    if (-not (Test-Path "$dir\mod.json")) { throw "Progetto non trovato: mods\$name" }
    return $dir
}

switch ($Comando.ToLowerInvariant()) {
    'installa' {
        # BepInEx fa solo da avvio: non modifica nessun file del gioco.
        Get-BepInEx
        if (-not (Test-Path "$game\BepInEx\core\BepInEx.dll")) {
            Assert-Closed
            Copy-Item "$bepDir\*" $game -Recurse -Force
            "BepInEx $bepVersion installato."
        }
        if (Test-Path "$game\winhttp.dll.spento") { Move-Item "$game\winhttp.dll.spento" "$game\winhttp.dll" -Force }
        New-Item -ItemType Directory -Force $modsDir | Out-Null
        Assert-Closed
        Invoke-Build "$root\src\Smile"
        foreach ($m in Get-ModProjects) { Invoke-Build "$root\mods\$m" }
        Show-Mods
    }
    'compila' {
        Get-BepInEx
        if ($Nome) { Invoke-Build (Get-ModProject $Nome); "$Nome copiata in Mods. Con il gioco aperto in modalità sviluppo premi F9 per ricaricarla." }
        else { Assert-Closed; Invoke-Build "$root\src\Smile"; 'Smile aggiornato.' }
    }
    'nuova' {
        if ($Nome -notmatch '^[A-Za-z][A-Za-z0-9]{1,40}$') { throw 'Il nome del progetto può avere solo lettere e cifre, senza spazi. Esempio: smile nuova SuperSalto' }
        $target = Join-Path $root "mods\$Nome"
        if (Test-Path $target) { throw "Esiste già: mods\$Nome" }
        New-Item -ItemType Directory $target | Out-Null
        $author = if ($Valore) { $Valore } else { 'autore' }
        $id = (($author -replace '[^A-Za-z0-9]', '') + '.' + $Nome).ToLowerInvariant()
        foreach ($f in Get-ChildItem "$root\templates\mod" -File) {
            $text = [IO.File]::ReadAllText($f.FullName).Replace('__CLASSE__', $Nome).Replace('__NOME__', $Nome).Replace('__ID__', $id).Replace('__AUTORE__', $author)
            [IO.File]::WriteAllText((Join-Path $target ($f.Name -creplace '^Mod\.', "$Nome.")), $text, $utf8)
        }
        "Creata mods\$Nome. Compilala con: smile compila $Nome"
    }
    'elenco' { Show-Mods }
    { $_ -in 'attiva', 'spegni' } {
        Assert-Closed
        $mods = Read-Mods
        (Find-Mod $mods $Nome).Attiva = ($_ -eq 'attiva')
        Save-Mods $mods
        Show-Mods
    }
    'sposta' {
        Assert-Closed
        $mods = Read-Mods
        $mod = Find-Mod $mods $Nome
        $to = 0
        if (-not [int]::TryParse($Valore, [ref]$to) -or $to -lt 1 -or $to -gt $mods.Count) { throw "Indica la posizione, da 1 a $($mods.Count)." }
        $rest = New-Object Collections.ArrayList
        foreach ($m in $mods) { if ($m.Id -ne $mod.Id) { [void]$rest.Add($m) } }
        $rest.Insert($to - 1, $mod)
        Save-Mods $rest
        Show-Mods
    }
    'prepara' { Get-BepInEx; 'Tutto pronto per compilare.' }
    'pacchetto' { Build-Package $Nome }
    'manager' { Build-Manager }
    'prova' { Build-Manager; Invoke-Tests }
    'riferimenti' {
        # Aggiorna i nomi e le firme del gioco con cui si compila dove il gioco non c'è.
        Get-BepInEx
        $real = '-p:SenzaGioco=false'
        Invoke-BuildOnly "$root\src\Smile" $real
        $dlls = @("$root\src\Smile\bin\Release\Smile.dll")
        foreach ($m in Get-ModProjects) { Invoke-BuildOnly "$root\mods\$m" $real; $dlls += "$root\mods\$m\bin\Release\$m.dll" }
        Invoke-BuildOnly "$root\tests\Harness" $real
        $dlls += "$root\tests\Harness\bin\Release\FuHarness.dll"
        Invoke-BuildOnly "$root\tools\Riferimenti"
        & "$root\tools\Riferimenti\bin\Release\Riferimenti.exe" "$game\Boomerang Fu_Data\Managed" "$bepDir\BepInEx\core" "$root\riferimenti" @dlls
        if ($LASTEXITCODE -ne 0) { throw 'Riferimenti non aggiornati.' }
        Invoke-BuildOnly "$root\src\Smile" '-p:SenzaGioco=true', '--no-incremental'
        foreach ($m in Get-ModProjects) { Invoke-BuildOnly "$root\mods\$m" '-p:SenzaGioco=true', '--no-incremental' }
        'Riferimenti aggiornati: Smile e le mod si compilano anche senza il gioco.'
    }
    'rilascio' {
        # Lo usa semantic-release: prepara in dist\ tutti i file da pubblicare.
        if ($Nome -notmatch '^\d+\.\d+\.\d+$') { throw 'Indica la versione, per esempio: smile rilascio 1.2.0' }
        $props = "$root\Version.props"
        $text = [IO.File]::ReadAllText($props)
        [IO.File]::WriteAllText($props, ($text -replace '<SmileVersion>[^<]*<', "<SmileVersion>$Nome<"), $utf8)
        if (Test-Path "$root\dist") { Get-ChildItem "$root\dist" -File | Where-Object { $_.Extension -in '.exe', '.zip', '.smile', '.txt' } | Remove-Item }
        Build-Manager
        Invoke-Tests
        New-Zip "$root\manager\SmileModManager\obj\payload" "$root\dist\Smile-$Nome.zip" 'versione.txt'
        "Pronto: $root\dist\Smile-$Nome.zip"
        foreach ($m in Get-ModProjects) { Build-Package $m }
        $sums = Get-ChildItem "$root\dist" -File | Sort-Object Name | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name }
        [IO.File]::WriteAllText("$root\dist\SHA256SUMS.txt", (($sums -join "`n") + "`n"), $utf8)
        $sums
    }
    'sviluppo' {
        $flag = Join-Path $modsDir 'dev.txt'
        if ($Nome -eq 'no') { if (Test-Path $flag) { Remove-Item $flag }; 'Modalità sviluppo spenta.' }
        else { [IO.File]::WriteAllText($flag, ''); 'Modalità sviluppo accesa: F9 ricarica le mod cambiate, F10 esporta la grafica in Mods\_export.' }
    }
    'registro' { Get-Content "$game\BepInEx\LogOutput.log" -Encoding UTF8 -Tail 60 }
    'senzamod' {
        Assert-Closed
        if (Test-Path "$game\winhttp.dll") { Move-Item "$game\winhttp.dll" "$game\winhttp.dll.spento" -Force }
        'Il gioco ora parte senza mod. Per riaverle: smile conmod'
    }
    'conmod' {
        Assert-Closed
        if (Test-Path "$game\winhttp.dll.spento") { Move-Item "$game\winhttp.dll.spento" "$game\winhttp.dll" -Force }
        'Il gioco parte con le mod.'
    }
    'gioca' { Start-Process 'steam://rungameid/965680' }
    default {
        @'
Uso: smile <comando>

Gestione
  elenco                     mod installate, nell'ordine di caricamento
  attiva <mod>               accende una mod
  spegni <mod>               spegne una mod
  sposta <mod> <posizione>   cambia l'ordine di caricamento
  senzamod / conmod          avvia il gioco senza mod, o di nuovo con le mod
  gioca                      avvia il gioco da Steam

Sviluppo
  prepara                    scarica BepInEx, che serve per compilare
  installa                   installa Smile e le mod di questa cartella nel gioco
  nuova <Nome> [autore]      crea un progetto in mods\<Nome>
  compila [Nome]             compila e copia una mod (senza nome: Smile)
  pacchetto <Nome>           crea il file .smile da distribuire in dist\
  manager                    compila SmileModManager.exe in dist\
  prova                      compila il manager ed esegue le prove automatiche
  riferimenti                aggiorna la cartella riferimenti dopo aver usato nuove parti del gioco
  rilascio <versione>        crea in dist\ tutti i file di un rilascio
  sviluppo [no]              accende (o spegne) i tasti F9 e F10 nel gioco
  registro                   ultime righe del log
'@
    }
}
