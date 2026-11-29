# Look at a screen of the running game without playing up to it:
#   look.ps1 <shot name> "<dev command>" ["<dev command>" ...]
# Sends each dev command to the plugin (config [Dev] Commands = true), saves a screenshot as
# staged\shots\<shot name>.jpg, then prints the texts on screen (dev command uitext) and what the
# plugin logged as untranslated. Needs no input focus: nothing is clicked or typed.
param([Parameter(Mandatory=$true)][string]$Name, [Parameter(ValueFromRemainingArguments=$true)][string[]]$Cmds)
$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$plug = Join-Path (Split-Path -Parent $repo) 'BepInEx\plugins\BS_UI_EN'
$enc = New-Object Text.UTF8Encoding $false
function Dev([string]$c, [int]$lines) {
    $cmd = Join-Path $plug 'dev_command.txt'
    [IO.File]::WriteAllText($cmd, $c, $enc)
    for ($i = 0; $i -lt 40 -and (Test-Path $cmd); $i++) { Start-Sleep -Milliseconds 150 }
    Start-Sleep -Milliseconds 400
    Get-Content (Join-Path $plug 'dev_out.txt') -Encoding UTF8 | Select-Object -First $lines
}
if (-not (Get-Process BeastSaga -ErrorAction SilentlyContinue)) { 'the game is not running'; exit 1 }
foreach ($c in $Cmds) { if ($c -match '^wait (\d+)$') { Start-Sleep -Milliseconds ([int]$Matches[1]) } else { Dev $c 6 } }
Start-Sleep -Milliseconds 1800
& (Join-Path $PSScriptRoot 'grab.ps1') $Name
# One line per text: the last two steps of its path, its size and box, the first 70 letters.
Dev 'uitext' 130 | ForEach-Object {
    $p = $_ -split ' \| ', 3
    if ($p.Count -lt 3) { $_ } else {
        $segs = $p[0] -split ' > '
        $short = if ($segs.Count -gt 2) { $segs[-2..-1] -join ' > ' } else { $p[0] }
        $t = $p[2]; if ($t.Length -gt 70) { $t = $t.Substring(0, 70) + '...' }
        $short + ' | ' + ($p[1] -replace ' font BS_Latin', '' -replace ' scale 1\.00', '') + ' | ' + $t
    }
}
$u = Join-Path $plug 'logs\untranslated.tsv'
if (Test-Path $u) { "untranslated: $((Get-Content $u -Encoding UTF8 | Measure-Object).Count) lines"; Get-Content $u -Encoding UTF8 | Select-Object -Last 12 }
