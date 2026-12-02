# Print how long the PC has had no keyboard or mouse input and which program is in front (check before driving the game).
Add-Type @"
using System; using System.Runtime.InteropServices;
public class BsIdle { [StructLayout(LayoutKind.Sequential)] struct L { public uint s; public uint t; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref L l); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p); public static uint Ms() { L l = new L(); l.s = 8; GetLastInputInfo(ref l); return (uint)Environment.TickCount - l.t; } }
"@
$p = 0; [void][BsIdle]::GetWindowThreadProcessId([BsIdle]::GetForegroundWindow(), [ref]$p)
"idle " + [int]([BsIdle]::Ms() / 1000) + " s, in front: " + (Get-Process -Id $p).ProcessName
