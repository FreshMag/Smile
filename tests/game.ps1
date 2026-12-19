# Avvia il gioco in modalità collaudo: finestra, senza audio, salvataggi isolati nella cartella indicata.
param([Parameter(Mandatory)][string]$Dir, [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Boomerang Fu', [int]$Width = 1280, [int]$Height = 720)
New-Item -ItemType Directory -Force $Dir | Out-Null
Remove-Item "$Dir\run.txt", "$Dir\result.txt" -ErrorAction SilentlyContinue
# Si lavora su una copia dei salvataggi: quella fissa in backup, se c'è, altrimenti quella di chi gioca.
$saves = Join-Path (Split-Path $PSScriptRoot) 'backup\salvataggi'
if (-not (Test-Path $saves)) { $saves = "$env:USERPROFILE\AppData\LocalLow\Cranky Watermelon\Boomerang Fu" }
$o = Get-Content "$saves\options.json" -Raw | ConvertFrom-Json
$o.graphicsFullscreen = 3; $o.graphicsResolutionWidth = $Width; $o.graphicsResolutionHeight = $Height
$o.sfxVolume = 0; $o.musicVolume = 0; $o.vibrationEnabled = $false
[IO.File]::WriteAllText("$Dir\options.json", ($o | ConvertTo-Json -Depth 5 -Compress))
Copy-Item "$saves\modifiers.json", "$saves\save.data" $Dir -Force
New-Item -ItemType Directory -Force "$Game\BepInEx\plugins\FuHarness" | Out-Null
Copy-Item "$PSScriptRoot\Harness\bin\Release\FuHarness.*" "$Game\BepInEx\plugins\FuHarness"
$env:SMILE_HARNESS = $Dir; $env:SteamAppId = '965680'; $env:SteamGameId = '965680'
$p = Start-Process "$Game\Boomerang Fu.exe" -ArgumentList '-screen-fullscreen','0','-screen-width',$Width,'-screen-height',$Height -WorkingDirectory $Game -PassThru
$p.Id | Set-Content "$Dir\pid.txt"
"PID $($p.Id)"
