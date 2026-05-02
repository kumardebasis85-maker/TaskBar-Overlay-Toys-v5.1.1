using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace TaskBarOverlayToys
{
    public class WindowManagementService
    {
        private readonly Window _window;
        private IntPtr _hwnd;

        public WindowManagementService(Window window)
        {
            _window = window;
            var helper = new WindowInteropHelper(window);
            _hwnd = helper.EnsureHandle();
        }

        public bool IsTaskbarHorizontal()
        {
            Win32Helper.APPBARDATA abd = new Win32Helper.APPBARDATA();
            abd.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.APPBARDATA));
            abd.hWnd = Win32Helper.FindWindow("Shell_TrayWnd", null);
            if (abd.hWnd != IntPtr.Zero)
            {
                IntPtr ret = Win32Helper.SHAppBarMessage(Win32Helper.ABM_GETTASKBARPOS, ref abd);
                if (ret != IntPtr.Zero)
                {
                    return (abd.uEdge == Win32Helper.ABE_TOP || abd.uEdge == Win32Helper.ABE_BOTTOM);
                }
            }
            return true; // Default to true if not found
        }

        public void PositionOnTaskbar(AppSettings settings, IntPtr targetTaskbar = default)
        {
            if (_hwnd == IntPtr.Zero) return;

            Win32Helper.RECT taskbarRect = new Win32Helper.RECT();
            IntPtr hTray = targetTaskbar == default ? Win32Helper.FindWindow("Shell_TrayWnd", null) : targetTaskbar;
            
            IntPtr hMonitor = Win32Helper.MonitorFromWindow(hTray != IntPtr.Zero ? hTray : _hwnd, Win32Helper.MONITOR_DEFAULTTOPRIMARY);
            Win32Helper.MONITORINFO mi = new Win32Helper.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.MONITORINFO)) };
            bool hasMonitor = Win32Helper.GetMonitorInfo(hMonitor, ref mi);
            
            int edge = Win32Helper.ABE_BOTTOM;
            bool found = false;

            if (hTray != IntPtr.Zero && hasMonitor)
            {
                Win32Helper.APPBARDATA abd = new Win32Helper.APPBARDATA();
                abd.cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.APPBARDATA));
                abd.hWnd = hTray;
                IntPtr ret = Win32Helper.SHAppBarMessage(Win32Helper.ABM_GETTASKBARPOS, ref abd);
                if (ret != IntPtr.Zero)
                {
                    taskbarRect = abd.rc;
                    edge = (int)abd.uEdge;
                    found = true;
                }
                else if (Win32Helper.GetWindowRect(hTray, out taskbarRect))
                {
                    // Fallback for secondary taskbars where ABM_GETTASKBARPOS might fail
                    int w = taskbarRect.Right - taskbarRect.Left;
                    int h = taskbarRect.Bottom - taskbarRect.Top;
                    if (w > h) edge = (taskbarRect.Top < mi.rcMonitor.Top + (mi.rcMonitor.Bottom - mi.rcMonitor.Top) / 2) ? Win32Helper.ABE_TOP : Win32Helper.ABE_BOTTOM;
                    else edge = (taskbarRect.Left < mi.rcMonitor.Left + (mi.rcMonitor.Right - mi.rcMonitor.Left) / 2) ? Win32Helper.ABE_LEFT : Win32Helper.ABE_RIGHT;
                    found = true;
                }
            }

            if (!found && hasMonitor)
            {
                taskbarRect = new Win32Helper.RECT { Left = mi.rcMonitor.Left, Top = mi.rcWork.Bottom, Right = mi.rcMonitor.Right, Bottom = mi.rcMonitor.Bottom };
                edge = Win32Helper.ABE_BOTTOM;
            }

            var dpi = VisualTreeHelper.GetDpi(_window);
            bool isVertical = (edge == Win32Helper.ABE_LEFT || edge == Win32Helper.ABE_RIGHT);
            
            double logicalWidth = (settings.ChannelBarCount * 2) * (settings.BarWidth + settings.BarGap) + 20;
            double tbWidth = (taskbarRect.Right - taskbarRect.Left) / dpi.DpiScaleX;
            double tbHeight = (taskbarRect.Bottom - taskbarRect.Top) / dpi.DpiScaleY;

            if (isVertical)
            {
                _window.Width = tbWidth;
                _window.Height = logicalWidth; 
                _window.Left = taskbarRect.Left / dpi.DpiScaleX;
                double physY = (settings.Alignment == "Left") ? taskbarRect.Top : (taskbarRect.Bottom - (_window.Height * dpi.DpiScaleY));
                if (settings.Alignment == "Center") physY = taskbarRect.Top + ((taskbarRect.Bottom - taskbarRect.Top) / 2.0) - ((_window.Height * dpi.DpiScaleY) / 2.0);
                _window.Top = physY / dpi.DpiScaleY;
            }
            else
            {
                _window.Width = logicalWidth;
                _window.Height = tbHeight;
                double physX = (settings.Alignment == "Left") ? taskbarRect.Left : (taskbarRect.Right - (_window.Width * dpi.DpiScaleX));
                if (settings.Alignment == "Center") physX = taskbarRect.Left + ((taskbarRect.Right - taskbarRect.Left) / 2.0) - ((_window.Width * dpi.DpiScaleX) / 2.0);
                
                if (settings.Alignment == "Custom" && settings.VisualizerPositionX != -1) 
                    _window.Left = settings.VisualizerPositionX;
                else
                    _window.Left = physX / dpi.DpiScaleX;

                _window.Top = taskbarRect.Top / dpi.DpiScaleY;
            }
        }

        public bool CheckShellVisibility(AppSettings settings)
        {
            if (_hwnd == IntPtr.Zero) return true;
            
            IntPtr hMonitor = Win32Helper.MonitorFromWindow(_hwnd, Win32Helper.MONITOR_DEFAULTTOPRIMARY);
            Win32Helper.MONITORINFO mi = new Win32Helper.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.MONITORINFO)) };
            bool hasMonitorInfo = Win32Helper.GetMonitorInfo(hMonitor, ref mi);

            // 1. Fullscreen App Detection
            IntPtr foregroundWnd = Win32Helper.GetForegroundWindow();
            if (foregroundWnd != IntPtr.Zero && foregroundWnd != _hwnd && hasMonitorInfo)
            {
                Win32Helper.RECT foregroundRect;
                if (Win32Helper.GetWindowRect(foregroundWnd, out foregroundRect))
                {
                    var m = mi.rcMonitor;
                    if (foregroundRect.Left <= m.Left + 1 && foregroundRect.Top <= m.Top + 1 &&
                        foregroundRect.Right >= m.Right - 1 && foregroundRect.Bottom >= m.Bottom - 1)
                    {
                        var sb = new StringBuilder(256);
                        Win32Helper.GetClassName(foregroundWnd, sb, sb.Capacity);
                        string cls = sb.ToString();
                        if (cls != "WorkerW" && cls != "Progman" && cls != "Shell_TrayWnd" && cls != "Shell_SecondaryTrayWnd") return false;
                    }
                }
            }

            // 2. Taskbar Auto-Hide Detection
            if (settings.HideWhenTaskbarHidden)
            {
                IntPtr hTray = GetTaskbarOnMonitor(hMonitor);
                if (hTray == IntPtr.Zero) hTray = Win32Helper.FindWindow("Shell_TrayWnd", null);
                
                if (hTray != IntPtr.Zero)
                {
                    if (!IsTaskbarVisible(hTray)) return false;
                }
            }
            return true;
        }

        private bool IsTaskbarVisible(IntPtr hTray)
        {
            if (hTray == IntPtr.Zero) return true;

            // 1. Basic Visibility and Cloak check
            if (!Win32Helper.IsWindowVisible(hTray)) return false;
            
            int cloaked = 0;
            // DWMWA_CLOAKED = 14
            int hr = Win32Helper.DwmGetWindowAttribute(hTray, 14, out cloaked, 4);
            if (hr == 0 && cloaked != 0) return false;

            Win32Helper.RECT rect;
            if (Win32Helper.GetWindowRect(hTray, out rect))
            {
                IntPtr hMonitor = Win32Helper.MonitorFromWindow(hTray, Win32Helper.MONITOR_DEFAULTTOPRIMARY);
                Win32Helper.MONITORINFO mi = new Win32Helper.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.MONITORINFO)) };
                if (Win32Helper.GetMonitorInfo(hMonitor, ref mi))
                {
                    var m = mi.rcMonitor;
                    var w = mi.rcWork;

                    // 2. Working Area Check (The most reliable for auto-hide)
                    // If rcWork is the same as rcMonitor, the taskbar is definitely NOT docked/visible.
                    // We allow a 2px margin for rounding/scaling issues.
                    bool isWorkFull = (w.Left <= m.Left + 2 && w.Top <= m.Top + 2 && 
                                       w.Right >= m.Right - 2 && w.Bottom >= m.Bottom - 2);
                    
                    // If the working area is NOT full, the taskbar is reserving space, so it's definitely visible.
                    if (!isWorkFull) return true;

                    // 3. Position-based check for when Auto-Hide is ENABLED (and thus rcWork is full)
                    // We need to know which edge it's on. We'll calculate it since SHAppBarMessage can be hooked.
                    int edge = -1;
                    int tbW = rect.Right - rect.Left;
                    int tbH = rect.Bottom - rect.Top;

                    if (tbW > tbH) // Horizontal
                        edge = (rect.Top < m.Top + (m.Bottom - m.Top) / 2) ? Win32Helper.ABE_TOP : Win32Helper.ABE_BOTTOM;
                    else // Vertical
                        edge = (rect.Left < m.Left + (m.Right - m.Left) / 2) ? Win32Helper.ABE_LEFT : Win32Helper.ABE_RIGHT;

                    int threshold = 10;
                    switch (edge)
                    {
                        case Win32Helper.ABE_BOTTOM: return rect.Top < m.Bottom - threshold;
                        case Win32Helper.ABE_TOP: return rect.Bottom > m.Top + threshold;
                        case Win32Helper.ABE_LEFT: return rect.Right > m.Left + threshold;
                        case Win32Helper.ABE_RIGHT: return rect.Left < m.Right - threshold;
                    }
                }
            }
            return true;
        }

        public IntPtr GetTaskbarOnMonitor(IntPtr hMonitor)
        {
            foreach (var hTray in GetAllTaskbars())
            {
                if (Win32Helper.MonitorFromWindow(hTray, Win32Helper.MONITOR_DEFAULTTOPRIMARY) == hMonitor)
                    return hTray;
            }
            return IntPtr.Zero;
        }

        public List<IntPtr> GetAllTaskbars()
        {
            var taskbars = new List<IntPtr>();
            IntPtr primary = Win32Helper.FindWindow("Shell_TrayWnd", null);
            if (primary != IntPtr.Zero) taskbars.Add(primary);

            IntPtr secondary = IntPtr.Zero;
            while ((secondary = Win32Helper.FindWindowEx(IntPtr.Zero, secondary, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            {
                taskbars.Add(secondary);
            }
            return taskbars;
        }

        public void ApplyWindowLock(bool isLocked)
        {
            if (_hwnd == IntPtr.Zero) return;
            int currentStyle = Win32Helper.GetWindowLong(_hwnd, Win32Helper.GWL_EXSTYLE);
            if (isLocked) Win32Helper.SetWindowLong(_hwnd, Win32Helper.GWL_EXSTYLE, currentStyle | Win32Helper.WS_EX_TRANSPARENT);
            else Win32Helper.SetWindowLong(_hwnd, Win32Helper.GWL_EXSTYLE, currentStyle & ~Win32Helper.WS_EX_TRANSPARENT);
        }

        public void EnsureTopmost()
        {
            if (_hwnd == IntPtr.Zero) return;
            Win32Helper.SetWindowPos(_hwnd, Win32Helper.HWND_TOPMOST, 0, 0, 0, 0, 0x0001 | 0x0002 | Win32Helper.SWP_SHOWWINDOW | Win32Helper.SWP_NOACTIVATE);
        }

        public void ApplyGpuSettings(bool useGpu)
        {
            if (_hwnd == IntPtr.Zero) return;
            var source = HwndSource.FromHwnd(_hwnd);
            if (source?.CompositionTarget != null)
            {
                source.CompositionTarget.RenderMode = useGpu ? RenderMode.Default : RenderMode.SoftwareOnly;
            }
        }
    }
}
