# Send guarded input to the running game: every step first checks that the game window is in front.
#   drive.ps1 "click 960 900" "wait 500" "key B" "hold W 1500" "hover 300 200" "clicks 10 960 900 650" "drag 1050 718 513 648" "wheel 1500 620 3" (three notches down)
# Stops with ABORT when another window is in front (someone is using the PC).
Add-Type @"
using System; using System.Runtime.InteropServices;
public class BsDrive {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint f, UIntPtr e);
  [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
  public static uint Fg() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; }
  public static void Down(byte vk) { keybd_event(vk, (byte)MapVirtualKey(vk, 0), 0, UIntPtr.Zero); }
  public static void Up(byte vk) { keybd_event(vk, (byte)MapVirtualKey(vk, 0), 2, UIntPtr.Zero); }
}
"@
$game = Get-Process BeastSaga -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $game) { "ABORT: the game is not running"; exit 1 }
$keys = @{ ESC = 0x1B; ENTER = 0x0D; SPACE = 0x20; TAB = 0x09; UP = 0x26; DOWN = 0x28; LEFT = 0x25; RIGHT = 0x27; SHIFT = 0x10; BACK = 0x08; ALT = 0xA4 }
function Vk($n) { $n = $n.ToUpper(); if ($keys.ContainsKey($n)) { return [byte]$keys[$n] }; return [byte][char]$n }
function Front { if ([BsDrive]::Fg() -ne $game.Id) { "ABORT: another window is in front"; exit 2 } }
function Click($x, $y) { Front; [BsDrive]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 80; [BsDrive]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60; [BsDrive]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
foreach ($step in $args) {
  $a = $step -split "\s+"
  switch ($a[0]) {
    "click"  { Click ([int]$a[1]) ([int]$a[2]) }
    "rclick" { Front; [BsDrive]::SetCursorPos([int]$a[1], [int]$a[2]) | Out-Null; Start-Sleep -Milliseconds 80; [BsDrive]::mouse_event(8, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60; [BsDrive]::mouse_event(16, 0, 0, 0, [UIntPtr]::Zero) }
    "clicks" { for ($i = 0; $i -lt [int]$a[1]; $i++) { Click ([int]$a[2]) ([int]$a[3]); Start-Sleep -Milliseconds ([int]$a[4]) } }
    "drag"   { Front; $x1=[int]$a[1]; $y1=[int]$a[2]; $x2=[int]$a[3]; $y2=[int]$a[4]; [BsDrive]::SetCursorPos($x1, $y1) | Out-Null; Start-Sleep -Milliseconds 120; [BsDrive]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150; for ($i = 1; $i -le 12; $i++) { [BsDrive]::SetCursorPos([int]($x1 + ($x2 - $x1) * $i / 12), [int]($y1 + ($y2 - $y1) * $i / 12)) | Out-Null; [BsDrive]::mouse_event(1, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 40 }; Start-Sleep -Milliseconds 150; [BsDrive]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
    "wheel"  { Front; [BsDrive]::SetCursorPos([int]$a[1], [int]$a[2]) | Out-Null; Start-Sleep -Milliseconds 120; for ($i = 0; $i -lt [int]$a[3]; $i++) { [BsDrive]::mouse_event(0x0800, 0, 0, [uint32](4294967296 - 120), [UIntPtr]::Zero); Start-Sleep -Milliseconds 80 } }
    "hover"  { Front; [BsDrive]::SetCursorPos([int]$a[1], [int]$a[2]) | Out-Null }
    "key"    { Front; $v = Vk $a[1]; [BsDrive]::Down($v); Start-Sleep -Milliseconds 90; [BsDrive]::Up($v) }
    "hold"   { Front; $v = Vk $a[1]; [BsDrive]::Down($v); Start-Sleep -Milliseconds ([int]$a[2]); [BsDrive]::Up($v) }
    "wait"   { Start-Sleep -Milliseconds ([int]$a[1]) }
    default  { "unknown step: $step"; exit 3 }
  }
}
"ok"
