param([Parameter(ValueFromRemainingArguments=$true)][string[]]$Cmds)
$p = "C:\Program Files (x86)\Steam\steamapps\common\Beast Saga\BepInEx\plugins\BS_UI_EN"
foreach ($c in $Cmds) {
  if ($c -match '^wait (\d+)$') { Start-Sleep -Milliseconds ([int]$Matches[1]); continue }
  $before = (Get-Item "$p\dev_out.txt").LastWriteTimeUtc
  [IO.File]::WriteAllText("$p\dev_command.txt", $c)
  for ($i = 0; $i -lt 100; $i++) { Start-Sleep -Milliseconds 200; if ((Get-Item "$p\dev_out.txt").LastWriteTimeUtc -ne $before) { break } }
  Start-Sleep -Milliseconds 300
  Get-Content "$p\dev_out.txt" -Encoding UTF8
}
