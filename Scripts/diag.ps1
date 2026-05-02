Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
[StructLayout(LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }
public class Win32 {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll")] public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
}
"@

$primary = [Win32]::FindWindow("Shell_TrayWnd", $null)
$rect = New-Object RECT
[Win32]::GetWindowRect($primary, [ref]$rect)
"Taskbar Primary: $($rect.Left), $($rect.Top), $($rect.Right), $($rect.Bottom)"

Add-Type -AssemblyName System.Windows.Forms
foreach ($screen in [System.Windows.Forms.Screen]::AllScreens) {
    "Monitor: $($screen.Bounds.X), $($screen.Bounds.Y), $($screen.Bounds.Width), $($screen.Bounds.Height)"
    "WorkArea: $($screen.WorkingArea.X), $($screen.WorkingArea.Y), $($screen.WorkingArea.Width), $($screen.WorkingArea.Height)"
}
