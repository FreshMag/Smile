# Smile: manages Boomerang Fu mods from the command line. Without arguments it shows the help.
param(
    [Parameter(Position = 0)][string]$Command = 'help',
    [Parameter(Position = 1)][string]$Name,
    [Parameter(Position = 2)][string]$Value
)
$ErrorActionPreference = 'Stop'
trap { [Console]::Error.WriteLine('Error: ' + $_.Exception.Message); exit 1 }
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
# These commands also work where the game isn't installed, for example on GitHub Actions.
$withoutGame = 'help', 'setup', 'new', 'package', 'manager', 'test', 'release', 'play'
if ($Command -notin $withoutGame -and -not (Test-Path "$game\Boomerang Fu.exe")) { throw "Game not found in '$game'. Set GameDir in local.props (see CONTRIBUTING.md)." }
$modsDir = Join-Path $game 'Mods'
$listFile = Join-Path $modsDir 'mods.json'

# Version 1.1.0 and earlier renamed the file to winhttp.dll.spento.
function Enable-Loader {
    foreach ($off in "$game\winhttp.dll.off", "$game\winhttp.dll.spento") { if (Test-Path $off) { Move-Item $off "$game\winhttp.dll" -Force } }
}

function Test-Running { [bool](Get-Process 'Boomerang Fu' -ErrorAction SilentlyContinue) }
function Assert-Closed { if (Test-Running) { throw 'Close the game: its Mods menu would overwrite this change.' } }

function Read-Mods {
    # Same order as the game: first the ones in mods.json, then the new ones.
    $saved = @()
    if (Test-Path $listFile) { $saved = @((Get-Content $listFile -Raw -Encoding UTF8 | ConvertFrom-Json).mods) }
    $found = @()
    if (Test-Path $modsDir) {
        foreach ($d in Get-ChildItem $modsDir -Directory | Sort-Object Name) {
            $file = Join-Path $d.FullName 'mod.json'
            if (-not (Test-Path $file)) { continue }
            try { $m = Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json } catch { Write-Warning "$($d.Name): invalid mod.json"; continue }
            $index = -1
            for ($i = 0; $i -lt $saved.Count; $i++) { if ($saved[$i].id -eq $m.id) { $index = $i } }
            $on = if ($index -ge 0) { $saved[$index].enabled } elseif ($null -ne $m.enabledByDefault) { $m.enabledByDefault } else { $true }
            $name = if ($m.name) { $m.name } else { $m.id }
            $found += [pscustomobject]@{ Id = $m.id; Name = $name; Version = $m.version; Enabled = [bool]$on; Folder = $d.Name
                Position = $(if ($index -ge 0) { $index } else { 100000 + $found.Count }) }
        }
    }
    return @($found | Sort-Object Position)
}

function Save-Mods($mods) {
    $data = [ordered]@{ mods = @($mods | ForEach-Object { [ordered]@{ id = $_.Id; enabled = $_.Enabled } }) }
    [IO.File]::WriteAllText($listFile, ($data | ConvertTo-Json -Depth 4), $utf8)
}

function Find-Mod($mods, $name) {
    if (-not $name) { throw 'Give the name, id or folder of the mod.' }
    $hit = @($mods | Where-Object { $_.Id -eq $name -or $_.Name -eq $name -or $_.Folder -eq $name })
    if ($hit.Count -ne 1) { throw "Mod not found: $name. Try 'smile list'." }
    return $hit[0]
}

function Show-Mods {
    $n = 0
    $mods = Read-Mods
    if ($mods.Count -eq 0) { 'No mods installed.'; return }
    $mods | ForEach-Object { $n++; [pscustomobject]@{ '#' = $n; State = $(if ($_.Enabled) { 'On' } else { 'Off' }); Name = $_.Name; Version = $_.Version; Id = $_.Id } } | Format-Table -AutoSize
}

function Invoke-Build($project) { Invoke-BuildOnly $project '-p:Deploy=true' }

# dotnet's messages are shown only if the build fails.
function Invoke-BuildOnly($project, [string[]]$Options) {
    $output = & dotnet build $project -c Release -v q --nologo '-clp:ErrorsOnly;NoSummary' @Options
    if ($LASTEXITCODE -ne 0) { $output; throw "Build failed: $project" }
}

function Get-ModProjects { Get-ChildItem "$root\mods" -Directory | Where-Object { Test-Path "$($_.FullName)\mod.json" } | ForEach-Object Name }

# BepInEx isn't in the repository: the official version is downloaded and its hash checked.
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
    if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $bepHash) { Remove-Item $zip; throw "The downloaded file isn't the expected one: $file. Try again." }
    Expand-Archive $zip $bepDir -Force
    "BepInEx $bepVersion is ready in .tools."
}

# Not Compress-Archive: it writes paths with backslashes, against the zip standard.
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
    "Ready: $root\dist\SmileModManager.exe"
}

function Build-Package($name) {
    $project = Get-ModProject $name
    Get-BepInEx
    Invoke-BuildOnly "$root\src\Smile"
    $stage = Join-Path $root 'dist\.work'
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    Invoke-BuildOnly $project '-p:Deploy=true', "-p:ModDeployDir=$stage"
    $version = (Get-Content "$project\mod.json" -Raw -Encoding UTF8 | ConvertFrom-Json).version
    $package = Join-Path $root "dist\$name-$version.smile"
    New-Zip $stage $package
    Remove-Item $stage -Recurse -Force
    "Ready: $package (import it with SmileModManager)"
}

# The manager's tests use what its build prepares: build it first.
function Invoke-Tests {
    foreach ($test in @('tests\LoadOrder', 'LoadOrderTests'), @('manager\Tests', 'SmileTests')) {
        Invoke-BuildOnly "$root\$($test[0])"
        & "$root\$($test[0])\bin\Release\$($test[1]).exe"
        if ($LASTEXITCODE -ne 0) { throw "Tests failed: $($test[0])" }
    }
}

function Get-ModProject($name) {
    $dir = Join-Path $root "mods\$name"
    if (-not (Test-Path "$dir\mod.json")) { throw "Project not found: mods\$name" }
    return $dir
}

switch ($Command.ToLowerInvariant()) {
    'install' {
        # BepInEx only starts Smile: it doesn't modify any of the game's files.
        Get-BepInEx
        if (-not (Test-Path "$game\BepInEx\core\BepInEx.dll")) {
            Assert-Closed
            Copy-Item "$bepDir\*" $game -Recurse -Force
            "BepInEx $bepVersion installed."
        }
        Enable-Loader
        New-Item -ItemType Directory -Force $modsDir | Out-Null
        Assert-Closed
        Invoke-Build "$root\src\Smile"
        foreach ($m in Get-ModProjects) { Invoke-Build "$root\mods\$m" }
        Show-Mods
    }
    'build' {
        Get-BepInEx
        if ($Name) { Invoke-Build (Get-ModProject $Name); "$Name copied to Mods. With the game running in development mode, press F9 to reload it." }
        else { Assert-Closed; Invoke-Build "$root\src\Smile"; 'Smile updated.' }
    }
    'new' {
        if ($Name -notmatch '^[A-Za-z][A-Za-z0-9]{1,40}$') { throw 'The project name can only contain letters and digits, no spaces. Example: smile new SuperJump' }
        $target = Join-Path $root "mods\$Name"
        if (Test-Path $target) { throw "Already exists: mods\$Name" }
        New-Item -ItemType Directory $target | Out-Null
        $author = if ($Value) { $Value } else { 'author' }
        $id = (($author -replace '[^A-Za-z0-9]', '') + '.' + $Name).ToLowerInvariant()
        foreach ($f in Get-ChildItem "$root\templates\mod" -File) {
            $text = [IO.File]::ReadAllText($f.FullName).Replace('__CLASS__', $Name).Replace('__NAME__', $Name).Replace('__ID__', $id).Replace('__AUTHOR__', $author)
            [IO.File]::WriteAllText((Join-Path $target ($f.Name -creplace '^Mod\.', "$Name.")), $text, $utf8)
        }
        "Created mods\$Name. Build it with: smile build $Name"
    }
    'list' { Show-Mods }
    { $_ -in 'enable', 'disable' } {
        Assert-Closed
        $mods = Read-Mods
        (Find-Mod $mods $Name).Enabled = ($_ -eq 'enable')
        Save-Mods $mods
        Show-Mods
    }
    'move' {
        Assert-Closed
        $mods = Read-Mods
        $mod = Find-Mod $mods $Name
        $to = 0
        if (-not [int]::TryParse($Value, [ref]$to) -or $to -lt 1 -or $to -gt $mods.Count) { throw "Give the position, from 1 to $($mods.Count)." }
        $rest = New-Object Collections.ArrayList
        foreach ($m in $mods) { if ($m.Id -ne $mod.Id) { [void]$rest.Add($m) } }
        $rest.Insert($to - 1, $mod)
        Save-Mods $rest
        Show-Mods
    }
    'setup' { Get-BepInEx; 'Ready to build.' }
    'package' { Build-Package $Name }
    'manager' { Build-Manager }
    'test' { Build-Manager; Invoke-Tests }
    'references' {
        # Updates the game's names and signatures, used to build where the game isn't installed.
        Get-BepInEx
        $real = '-p:WithoutGame=false'
        Invoke-BuildOnly "$root\src\Smile" $real
        $dlls = @("$root\src\Smile\bin\Release\Smile.dll")
        foreach ($m in Get-ModProjects) { Invoke-BuildOnly "$root\mods\$m" $real; $dlls += "$root\mods\$m\bin\Release\$m.dll" }
        Invoke-BuildOnly "$root\tests\Harness" $real
        $dlls += "$root\tests\Harness\bin\Release\FuHarness.dll"
        Invoke-BuildOnly "$root\tools\References"
        & "$root\tools\References\bin\Release\References.exe" "$game\Boomerang Fu_Data\Managed" "$bepDir\BepInEx\core" "$root\references" @dlls
        if ($LASTEXITCODE -ne 0) { throw 'References not updated.' }
        Invoke-BuildOnly "$root\src\Smile" '-p:WithoutGame=true', '--no-incremental'
        foreach ($m in Get-ModProjects) { Invoke-BuildOnly "$root\mods\$m" '-p:WithoutGame=true', '--no-incremental' }
        'References updated: Smile and the mods build without the game too.'
    }
    'release' {
        # Used by semantic-release: prepares in dist\ all the files to publish.
        if ($Name -notmatch '^\d+\.\d+\.\d+$') { throw 'Give the version, for example: smile release 1.2.0' }
        $props = "$root\Version.props"
        $text = [IO.File]::ReadAllText($props)
        [IO.File]::WriteAllText($props, ($text -replace '<SmileVersion>[^<]*<', "<SmileVersion>$Name<"), $utf8)
        if (Test-Path "$root\dist") { Get-ChildItem "$root\dist" -File | Where-Object { $_.Extension -in '.exe', '.zip', '.smile', '.txt' } | Remove-Item }
        Build-Manager
        Invoke-Tests
        New-Zip "$root\manager\SmileModManager\obj\payload" "$root\dist\Smile-$Name.zip" 'version.txt'
        "Ready: $root\dist\Smile-$Name.zip"
        foreach ($m in Get-ModProjects) { Build-Package $m }
        $sums = Get-ChildItem "$root\dist" -File | Sort-Object Name | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $_.Name }
        [IO.File]::WriteAllText("$root\dist\SHA256SUMS.txt", (($sums -join "`n") + "`n"), $utf8)
        $sums
    }
    'dev' {
        $flag = Join-Path $modsDir 'dev.txt'
        if ($Name -eq 'off') { if (Test-Path $flag) { Remove-Item $flag }; 'Development mode off.' }
        else { [IO.File]::WriteAllText($flag, ''); 'Development mode on: F9 reloads changed mods, F10 exports the graphics to Mods\_export.' }
    }
    'log' { Get-Content "$game\BepInEx\LogOutput.log" -Encoding UTF8 -Tail 60 }
    'nomods' {
        Assert-Closed
        if (Test-Path "$game\winhttp.dll") { Move-Item "$game\winhttp.dll" "$game\winhttp.dll.off" -Force }
        'The game now starts without mods. To get them back: smile withmods'
    }
    'withmods' {
        Assert-Closed
        Enable-Loader
        'The game starts with mods.'
    }
    'play' { Start-Process 'steam://rungameid/965680' }
    default {
        @'
Usage: smile <command>

Managing mods
  list                       installed mods, in load order
  enable <mod>               turns a mod on
  disable <mod>              turns a mod off
  move <mod> <position>      changes the load order
  nomods / withmods          starts the game without mods, or with them again
  play                       starts the game from Steam

Development
  setup                      downloads BepInEx, needed to build
  install                    installs Smile and the mods in this folder into the game
  new <Name> [author]        creates a project in mods\<Name>
  build [Name]               builds and copies a mod (without a name: Smile)
  package <Name>             creates the .smile file to distribute in dist\
  manager                    builds SmileModManager.exe in dist\
  test                       builds the manager and runs the automated tests
  references                 updates the references folder after using new parts of the game
  release <version>          creates all the files of a release in dist\
  dev [off]                  turns the F9 and F10 keys in the game on (or off)
  log                        last lines of the log
'@
    }
}
