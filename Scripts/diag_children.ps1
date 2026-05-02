Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
[StructLayout(LayoutKind.Sequential)]
public struct RECT { public int Left, Top, Right, Bottom; }
public class Win32 {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
    [DllImport("user32.dll")] public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
    [DllImport("user32.dll")] public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
}
"@

function Get-Children($parent) {
    $child = [Win32]::FindWindowEx($parent, 0, $null, $null)
    while ($child -ne 0) {
        $rect = New-Object RECT
        [Win32]::GetWindowRect($child, [ref]$rect)
        $sb = New-Object System.Text.StringBuilder 256
        [Win32]::GetClassName($child, $sb, 256)
        [PSCustomObject]@{ Handle = $child; Class = $sb.ToString(); Rect = "$($rect.Left), $($rect.Top), $($rect.Right), $($rect.Bottom)" }
        $child = [Win32]::FindWindowEx($parent, $child, $null, $null)
    }
}

$primary = [Win32]::FindWindow("Shell_TrayWnd", $null)
"Shell_TrayWnd: $primary"
Get-Children $primary | Format-Table -AutoSize
