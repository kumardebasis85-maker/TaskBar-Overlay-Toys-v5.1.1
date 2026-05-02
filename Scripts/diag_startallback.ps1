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
}
"@

$windows = New-Object System.Collections.Generic.List[PSCustomObject]
[Win32]::EnumWindows({
    param($hwnd, $lparam)
    
    $sbClass = New-Object System.Text.StringBuilder 256
    [Win32]::GetClassName($hwnd, $sbClass, 256)
    $cls = $sbClass.ToString()
    
    if ($cls -match "Tray" -or $cls -match "Taskbar" -or $cls -match "Shell" -or $cls -match "Start") {
        $sbText = New-Object System.Text.StringBuilder 256
        [Win32]::GetWindowText($hwnd, $sbText, 256)
        
        $rect = New-Object RECT
        [Win32]::GetWindowRect($hwnd, [ref]$rect)
        
        $visible = [Win32]::IsWindowVisible($hwnd)
        
        $windows.Add([PSCustomObject]@{
            Handle = $hwnd
            Class = $cls
            Title = $sbText.ToString()
            Visible = $visible
            Rect = "$($rect.Left), $($rect.Top), $($rect.Right), $($rect.Bottom)"
        })
    }
    return $true
}, [IntPtr]::Zero)

$windows | Format-Table -AutoSize
