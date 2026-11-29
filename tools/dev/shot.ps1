# Dev helper: set the Latin font in the plugin config, then run the build-publish-start cycle.
#   shot.ps1 <font bundle file name, or none for the game's own font> [seconds to wait]
param([string]$font = 'Alegreya-Regular.bundle', [int]$wait = 45)
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$game = Split-Path $repo -Parent
$cfg = "$game\BepInEx\config\bs.ui.en.cfg"
Stop-Process -Name BeastSaga -Force -ErrorAction SilentlyContinue
Start-Sleep 2
if ($font -eq 'none') { $font = '' }
if (Test-Path $cfg) {
  $t = Get-Content $cfg -Raw
  $t = [regex]::Replace($t, '(?m)^File = .*$', "File = $font")
  [IO.File]::WriteAllText($cfg, $t)
}
& "$PSScriptRoot\cycle.ps1" $wait
