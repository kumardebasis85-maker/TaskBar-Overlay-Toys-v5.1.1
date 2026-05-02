using System.Diagnostics;
using Microsoft.Win32;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace TaskBarOverlayToys
{
    public class SystemService
    {
        private Color? _cachedAccentColor = null;
        private DateTime _lastAccentCheck = DateTime.MinValue;

        public Color GetSystemAccentColor()
        {
            if (_cachedAccentColor.HasValue && (DateTime.Now - _lastAccentCheck).TotalSeconds < 5)
                return _cachedAccentColor.Value;

            _lastAccentCheck = DateTime.Now;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
                if (key?.GetValue("AccentColor") is int colorInt)
                {
                    byte a = (byte)((colorInt >> 24) & 0xFF);
                    byte b = (byte)((colorInt >> 16) & 0xFF);
                    byte g = (byte)((colorInt >> 8) & 0xFF);
                    byte r = (byte)(colorInt & 0xFF);
                    if (a == 0) a = 255;
                    _cachedAccentColor = Color.FromArgb(a, r, g, b);
                    return _cachedAccentColor.Value;
                }
            }
            catch { }

            _cachedAccentColor = Colors.DeepSkyBlue;
            return _cachedAccentColor.Value;
        }

        public void UpdateStartupRegistry(bool enable)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
                string? path = Process.GetCurrentProcess().MainModule?.FileName;
                if (path == null || key == null) return;
                if (enable) key.SetValue("TaskBarOverlayToys", path);
                else key.DeleteValue("TaskBarOverlayToys", false);
            }
            catch { }
        }
    }
}
