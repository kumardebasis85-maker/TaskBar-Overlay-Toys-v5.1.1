Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;

[StructLayout(LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }

public class Win32 {
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc enumProc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
}
"@

$windows = New-Object System.Collections.Generic.List[PSCustomObject]
[Win32]::EnumWindows({
    param($hwnd, $lparam)
    
    $sbClass = New-Object System.Text.StringBuilder 256
    [Win32]::GetClassName($hwnd, $sbClass, 256)
    $cls = $sbClass.ToString()
    
    $sbText = New-Object System.Text.StringBuilder 256
    [Win32]::GetWindowText($hwnd, $sbText, 256)
    $title = $sbText.ToString()

    $rect = New-Object RECT
    [Win32]::GetWindowRect($hwnd, [ref]$rect)
    
    $visible = [Win32]::IsWindowVisible($hwnd)
    $cloaked = 0
    [Win32]::DwmGetWindowAttribute($hwnd, 14, [ref]$cloaked, 4)
    
    $windows.Add([PSCustomObject]@{
        Handle = $hwnd
        Class = $cls
        Title = $title
        Visible = $visible
        Cloaked = $cloaked
        Rect = "$($rect.Left), $($rect.Top), $($rect.Right), $($rect.Bottom)"
    })
    return $true
}, [IntPtr]::Zero)

# Filter for anything that looks like a taskbar or system UI
$windows | Where-Object { 
    $_.Class -match "Tray" -or 
    $_.Class -match "Taskbar" -or 
    $_.Class -match "Shell" -or 
    $_.Class -match "Start" -or
    $_.Title -match "Taskbar" -or
    $_.Title -match "Tray"
} | Format-Table -AutoSize
