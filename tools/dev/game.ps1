# Dev helper for test runs on Windows.
#   game.ps1 start [seconds]   launch through Steam, wait, bring the game window to the front
#   game.ps1 stop              close the game (only do this from a menu, it does not save)
#   game.ps1 front             bring the game window to the front
param([string]$cmd = 'start', [int]$wait = 45)
$appId = 2232880
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public class BsWin {
  public delegate bool EP(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EP e, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
  public static bool Front(uint pid) {
    bool ok = false;
    EnumWindows((h, l) => {
      uint p; GetWindowThreadProcessId(h, out p);
      if (p == pid && IsWindowVisible(h)) {
        var c = new StringBuilder(256); GetClassName(h, c, 256);
        if (c.ToString() == "UnityWndClass") {
          keybd_event(0x12, 0, 0, UIntPtr.Zero); keybd_event(0x12, 0, 2, UIntPtr.Zero);
          ShowWindow(h, 9); ok = SetForegroundWindow(h);
        }
      }
      return true;
    }, IntPtr.Zero);
    return ok;
  }
}
'@
function Front { $p = Get-Process BeastSaga -ErrorAction SilentlyContinue; if ($p) { [BsWin]::Front([uint32]$p.Id) } else { $false } }
switch ($cmd) {
  'stop'  { Stop-Process -Name BeastSaga -Force -ErrorAction SilentlyContinue; Start-Sleep 3; 'stopped' }
  'front' { Front }
  default {
    if (-not (Get-Process BeastSaga -ErrorAction SilentlyContinue)) { Start-Process "steam://rungameid/$appId" }
    Start-Sleep $wait
    $p = Get-Process BeastSaga -ErrorAction SilentlyContinue
    if ($p) { "running pid $($p.Id), front: $(Front)" } else { 'NOT running' }
  }
}
