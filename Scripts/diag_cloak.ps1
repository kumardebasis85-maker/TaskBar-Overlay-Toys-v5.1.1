Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
[StructLayout(LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }
public class Win32 {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
}
"@

$primary = [Win32]::FindWindow("Shell_TrayWnd", $null)
$cloaked = 0
[Win32]::DwmGetWindowAttribute($primary, 14, [ref]$cloaked, 4) # 14 is DWMWA_CLOAKED
"Shell_TrayWnd Cloaked: $cloaked"

$rect = New-Object RECT
[Win32]::GetWindowRect($primary, [ref]$rect)
"Taskbar Rect: $($rect.Left), $($rect.Top), $($rect.Right), $($rect.Bottom)"
