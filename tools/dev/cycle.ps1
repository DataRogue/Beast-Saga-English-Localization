# Dev loop on Windows: stop the game, build the plugin, publish it, start the game.
#   cycle.ps1 [seconds to wait after launch] [-NoStart] [-Kill] [-Plain]
#   The text goes in as it ships (tools/hash_text.py: keyed on hashes, no Chinese); -Plain copies the Chinese tables.
#   A running game is NOT closed any more: the script stops and says so. Someone may be playing in it (on 2026-12-01 a
#   build closed the game the owner was in). Close it with game.ps1 stop once you know it is yours, or pass -Kill.
param([int]$wait = 45, [switch]$NoStart, [switch]$Kill, [switch]$Plain)
$running = Get-Process -Name BeastSaga -ErrorAction SilentlyContinue
if ($running -and -not $Kill) {
    "NOT BUILT: the game is running (started $($running[0].StartTime.ToString('HH:mm:ss'))). It may be someone's game, so it was left alone."
    'Check who is in it (idle time, front window, the other threads). If it is yours: game.ps1 stop, or cycle.ps1 -Kill.'
    exit 2
}
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$game = Split-Path $repo -Parent
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'
Stop-Process -Name BeastSaga -Force -ErrorAction SilentlyContinue
Start-Sleep 2
$out = dotnet build "$repo\src\BS_UI_EN\BS_UI_EN.csproj" -c Release -v q 2>&1
if ($LASTEXITCODE -ne 0) { $out | Select-Object -Last 20; 'BUILD FAILED'; exit 1 }
$dest = "$game\BepInEx\plugins\BS_UI_EN"
New-Item -ItemType Directory -Force "$dest\text", "$dest\fonts" | Out-Null
Copy-Item "$repo\src\BS_UI_EN\bin\Release\BS_UI_EN.dll" $dest -Force
Copy-Item "$repo\src\BS_UI_EN\PLAYER_README.txt" "$dest\README.txt" -Force
Copy-Item "$repo\src\BS_UI_EN\THIRD_PARTY_NOTICES.txt" $dest -Force
Remove-Item "$dest\text\*.tsv" -ErrorAction SilentlyContinue
if ($Plain) { Copy-Item "$repo\workspace\text\*.tsv" "$dest\text" -Force }
else {
    python "$repo\tools\hash_text.py"
    if ($LASTEXITCODE -ne 0) { 'HASH FAILED'; exit 1 }
    Copy-Item "$repo\workspace\text_ship\*.tsv" "$dest\text" -Force
}
Remove-Item "$dest\fonts\*.ttf" -ErrorAction SilentlyContinue
Copy-Item "$repo\workspace\fonts\bundles\*.bundle" "$dest\fonts" -Force
Copy-Item "$repo\workspace\fonts\OFL_*.txt" "$dest\fonts" -Force
if (Test-Path "$repo\workspace\layout.json") { Copy-Item "$repo\workspace\layout.json" $dest -Force }
if (Test-Path "$dest\art") { Remove-Item "$dest\art" -Recurse -Force }
if (Test-Path "$repo\workspace\art") { Copy-Item "$repo\workspace\art" "$dest\art" -Recurse -Force }
'built and published'
if (-not $NoStart) { & "$PSScriptRoot\game.ps1" start $wait }
