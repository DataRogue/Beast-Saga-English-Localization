# Save a picture of the game window even when another window is in front (nobody's work is disturbed).
#   grab.ps1 <name>     ->  <repo>\staged\shots\<name>.jpg
param([string]$name = "shot")
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public class BsGrab {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
}
"@
$game = Get-Process BeastSaga -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $game) { "the game is not running"; exit 1 }
$r = New-Object BsGrab+RECT
[BsGrab]::GetClientRect($game.MainWindowHandle, [ref]$r) | Out-Null
$bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$dc = $g.GetHdc()
$ok = [BsGrab]::PrintWindow($game.MainWindowHandle, $dc, 3)
$g.ReleaseHdc($dc); $g.Dispose()
$dir = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) "staged\shots"
New-Item -ItemType Directory -Force $dir | Out-Null
$out = Join-Path $dir "$name.jpg"
$codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object { $_.MimeType -eq "image/jpeg" }
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1
$ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), 80L
$bmp.Save($out, $codec, $ep); $bmp.Dispose()
"$ok $out"
