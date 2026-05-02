using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Controls;
using System.Windows.Shapes;

namespace TaskBarOverlayToys
{
    public partial class ResourceWidgetWindow : Window
    {
        private readonly ResourceMonitorService _monitor;
        public ResourceMonitorService Monitor => _monitor;
        private readonly AppSettings _settings;
        private readonly WindowManagementService _windowManager;
        private bool _isDragging = false;
        private System.Windows.Point _clickPosition;
        private IntPtr _hwnd;
        private bool _isShellVisible = true;
        private bool _disposed = false;
        
        private double _dpiX = 1.0, _dpiY = 1.0;
        private string? _lastBgColor, _lastBgColorAlt, _lastBorderColor, _lastSparkColor, _lastGlowColor;
        private double _lastBgOpacity = -1, _lastSparkOpacity = -1, _lastGlowOpacity = -1, _lastGlowBlur = -1, _lastBorderThickness = -1;
        private readonly System.Windows.Threading.DispatcherTimer _settingsUpdateTimer;

        // Smooth Interpolation Fields
        private float _curCpu, _curGpu, _curRam, _curDisk, _curUp, _curDl;
        public float CurCpu => _curCpu;
        public float CurGpu => _curGpu;
        public float CurRam => _curRam;
        private float _targetCpu, _targetGpu, _targetRam, _targetDisk, _targetUp, _targetDl;

        public ResourceWidgetWindow(AppSettings settings)
        {
            InitializeComponent();
            _settings = settings;
            _windowManager = new WindowManagementService(this);
            _hwnd = new WindowInteropHelper(this).EnsureHandle();
            
            try {
                var dpi = VisualTreeHelper.GetDpi(this);
                _dpiX = dpi.DpiScaleX; _dpiY = dpi.DpiScaleY;
            } catch { _dpiX = 1.0; _dpiY = 1.0; }

            bool isSystemBoot = Environment.TickCount < 60000;
            _monitor = new ResourceMonitorService(settings.WidgetRefreshInterval, settings, isSystemBoot);
            _monitor.ValuesUpdated += OnValuesUpdated;
            
            _settingsUpdateTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _settingsUpdateTimer.Tick += (s, e) => { _settingsUpdateTimer.Stop(); ApplySettingsInternal(); };

            this.Opacity = settings.WidgetOpacity;
            this.MouseDown += OnMouseDown;
            this.MouseMove += OnMouseMove;
            this.MouseUp += OnMouseUp;

            UpdateUi();
            this.Owner = System.Windows.Application.Current.MainWindow;
            CompositionTarget.Rendering += OnRendering;
            this.Loaded += (s, e) => ApplyWindowLock();
        }

        public void ApplyWindowLock()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int extendedStyle = Win32Helper.GetWindowLong(hwnd, Win32Helper.GWL_EXSTYLE);
                if (_settings.WidgetIsLocked) 
                {
                    Win32Helper.SetWindowLong(hwnd, Win32Helper.GWL_EXSTYLE, extendedStyle | Win32Helper.WS_EX_TRANSPARENT);
                    EditModeOverlay.Visibility = Visibility.Collapsed;
                    PositionOnTaskbar();
                }
                else 
                {
                    Win32Helper.SetWindowLong(hwnd, Win32Helper.GWL_EXSTYLE, extendedStyle & ~Win32Helper.WS_EX_TRANSPARENT);
                    EditModeOverlay.Visibility = Visibility.Visible;
                }
            }
            catch { }
        }

        private const int WM_DEVICECHANGE = 0x0219;
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            PositionOnTaskbar();
            var source = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_DEVICECHANGE) Dispatcher.BeginInvoke(new Action(() => _monitor.RefreshHardware()), System.Windows.Threading.DispatcherPriority.Background);
            return IntPtr.Zero;
        }

        private readonly Dictionary<string, SolidColorBrush> _colorBrushCache = new();
        private readonly Dictionary<string, System.Windows.Media.FontFamily> _fontCache = new();

        private SolidColorBrush GetCachedBrush(string hex)
        {
            if (!_colorBrushCache.TryGetValue(hex, out var brush))
            {
                try {
                    brush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex));
                    brush.Freeze();
                    _colorBrushCache[hex] = brush;
                } catch { return System.Windows.Media.Brushes.White; }
            }
            return brush;
        }

        private System.Windows.Media.FontFamily GetCachedFont(string familyName)
        {
            if (!_fontCache.TryGetValue(familyName, out var font))
            {
                font = new System.Windows.Media.FontFamily(familyName);
                _fontCache[familyName] = font;
            }
            return font;
        }

        private void OnValuesUpdated()
        {
            if (_disposed) return;
            try {
                _targetCpu = _monitor.CpuUsage;
                _targetGpu = _monitor.GpuUsage;
                _targetRam = _monitor.RamPercent;
                _targetDisk = _monitor.DiskUsage;
                _targetUp = _monitor.UploadSpeed;
                _targetDl = _monitor.DownloadSpeed;
                Dispatcher.BeginInvoke(() => { try { if (!_disposed && _settings.EnableSparklines) UpdateSparklines(); } catch { } });
            } catch (Exception ex) { Logger.LogError("Widget Values Update Callback Error", ex); }
        }

        private DateTime _lastShellCheckTime = DateTime.MinValue;
        private void OnRendering(object? sender, EventArgs e)
        {
            if (_disposed) return;
            if ((DateTime.Now - _lastShellCheckTime).TotalMilliseconds > 250) {
                _lastShellCheckTime = DateTime.Now;
                _isShellVisible = _windowManager.CheckShellVisibility(_settings);
            }
            this.Opacity = _isShellVisible ? _settings.WidgetOpacity : 0;

            if (!_settings.EnableSmoothValueInterpolation) {
                _curCpu = _targetCpu; _curGpu = _targetGpu; _curRam = _targetRam;
                _curDisk = _targetDisk; _curUp = _targetUp; _curDl = _targetDl;
            } else {
                float lerpFactor = 0.15f;
                _curCpu += (_targetCpu - _curCpu) * lerpFactor;
                _curGpu += (_targetGpu - _curGpu) * lerpFactor;
                _curRam += (_targetRam - _curRam) * lerpFactor;
                _curDisk += (_targetDisk - _curDisk) * lerpFactor;
                _curUp += (_targetUp - _curUp) * lerpFactor;
                _curDl += (_targetDl - _curDl) * lerpFactor;
            }
            UpdateUiThrottled();
        }

        private DateTime _lastUiUpdate = DateTime.MinValue;
        private double _pulsePhase = 0;
        private void UpdateUiThrottled()
        {
            if (_disposed) return;
            if ((DateTime.Now - _lastUiUpdate).TotalMilliseconds < 100) return;
            _lastUiUpdate = DateTime.Now;
            try { UpdateUi(); } catch { }
        }

        private void UpdateUi()
        {
            bool anyCritical = _curCpu >= _settings.CriticalThreshold || _curGpu >= _settings.CriticalThreshold || _curRam >= _settings.CriticalThreshold;
            CpuText.Text = ((int)_curCpu).ToString() + "%";
            GpuText.Text = ((int)_curGpu).ToString() + "%";
            RamText.Text = ((int)_curRam).ToString() + "%";
            DiskText.Text = FormatSpeed(_curDisk);
            UpText.Text = " " + FormatSpeed(_curUp);
            DownText.Text = " " + FormatSpeed(_curDl);

            if (anyCritical) {
                _pulsePhase += 0.2;
                double pulse = Math.Sin(_pulsePhase) * 0.4 + 0.6; 
                WidgetGlow.Opacity = _settings.WidgetGlowOpacity * pulse;
                WidgetGlow.Color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.CriticalColor);
            } else {
                WidgetGlow.Opacity = _settings.WidgetGlowOpacity;
                WidgetGlow.Color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.WidgetGlowColor);
            }

            if (_settings.EnableCriticalColorGrading) {
                ApplyCriticalColor(CpuText, _curCpu, _settings.CpuValueColor);
                ApplyCriticalColor(GpuText, _curGpu, _settings.GpuValueColor);
                ApplyCriticalColor(RamText, _curRam, _settings.RamValueColor);
                DiskText.Foreground = GetCachedBrush(_settings.DiskValueColor);
                UpText.Foreground = GetCachedBrush(_settings.UpValueColor);
                DownText.Foreground = GetCachedBrush(_settings.DlValueColor);
            }
        }

        private void ApplyCriticalColor(TextBlock tb, float value, string defaultColor) {
            tb.Foreground = GetCachedBrush(value >= _settings.CriticalThreshold ? _settings.CriticalColor : defaultColor);
        }

        private void UpdateSparklines()
        {
            DrawSparkline(CpuSparkline, _monitor.CpuHistory);
            DrawSparkline(GpuSparkline, _monitor.GpuHistory);
            DrawSparkline(RamSparkline, _monitor.RamHistory);
            DrawSparkline(DiskSparkline, _monitor.DiskHistory);
            DrawSparkline(NetUpSparkline, _monitor.NetUpHistory);
            DrawSparkline(NetDlSparkline, _monitor.NetDlHistory);
        }

        private void DrawSparkline(Path path, Queue<float> history)
        {
            float[] arr = _monitor.GetHistory(history);
            if (arr.Length < 2) return;
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                if (_settings.EnableAdaptiveSparklines) {
                    double w = 29.0;
                    ctx.BeginFigure(new System.Windows.Point(0, 1.0 - arr[0]), false, false);
                    for (int i = 0; i < arr.Length - 1; i++) {
                        double x0 = (i == 0) ? 0 : (i - 1), x1 = i, x2 = i + 1, x3 = (i + 2 >= arr.Length) ? (arr.Length - 1) : (i + 2);
                        double y0 = 1.0 - ((i == 0) ? arr[0] : arr[i - 1]), y1 = 1.0 - arr[i], y2 = 1.0 - arr[i + 1], y3 = 1.0 - ((i + 2 >= arr.Length) ? arr[arr.Length - 1] : arr[i + 2]);
                        double tension = 0.5;
                        ctx.BezierTo(new System.Windows.Point((x1 + (x2 - x0) / 6.0 * tension) / w, y1 + (y2 - y0) / 6.0 * tension),
                                     new System.Windows.Point((x2 - (x3 - x1) / 6.0 * tension) / w, y2 - (y3 - y1) / 6.0 * tension),
                                     new System.Windows.Point(x2 / w, y2), true, false);
                    }
                } else {
                    ctx.BeginFigure(new System.Windows.Point(0, 1.0 - arr[0]), false, false);
                    for (int i = 1; i < arr.Length; i++) ctx.LineTo(new System.Windows.Point(i / 29.0, 1.0 - arr[i]), true, false);
                }
            }
            geom.Freeze(); path.Data = geom;
        }

        private void Metric_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) {
                string tag = (sender as FrameworkElement)?.Name ?? "";
                try {
                    if (tag.Contains("Cpu") || tag.Contains("Ram")) System.Diagnostics.Process.Start("taskmgr.exe");
                    else if (tag.Contains("Net")) System.Diagnostics.Process.Start("control.exe", "ncpa.cpl");
                } catch { }
            }
        }

        private string FormatSpeed(float bytes) {
            if (bytes < 1024) return ((int)bytes).ToString() + " B/s";
            if (bytes < 1024 * 1024) return ((int)(bytes / 1024)).ToString() + " KB/s";
            return (bytes / (1024.0 * 1024.0)).ToString("F1") + " MB/s";
        }

        public void PositionOnTaskbar()
        {
            if (!_settings.WidgetIsLocked || _hwnd == IntPtr.Zero) return;
            Win32Helper.RECT tr = new Win32Helper.RECT();
            IntPtr hMon = Win32Helper.MonitorFromWindow(_hwnd, Win32Helper.MONITOR_DEFAULTTOPRIMARY);
            Win32Helper.MONITORINFO mi = new Win32Helper.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.MONITORINFO)) };
            bool hasMon = Win32Helper.GetMonitorInfo(hMon, ref mi);
            Win32Helper.APPBARDATA abd = new Win32Helper.APPBARDATA { cbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.APPBARDATA)), hWnd = Win32Helper.FindWindow("Shell_TrayWnd", null) };
            int edge = Win32Helper.ABE_BOTTOM; bool found = false;
            if (abd.hWnd != IntPtr.Zero && hasMon) { IntPtr ret = Win32Helper.SHAppBarMessage(Win32Helper.ABM_GETTASKBARPOS, ref abd); if (ret != IntPtr.Zero) { tr = abd.rc; edge = (int)abd.uEdge; found = true; } }
            if (!found && hasMon) { tr = new Win32Helper.RECT { Left = mi.rcMonitor.Left, Top = mi.rcWork.Bottom, Right = mi.rcMonitor.Right, Bottom = mi.rcMonitor.Bottom }; edge = Win32Helper.ABE_BOTTOM; }
            double tbW = (tr.Right - tr.Left) / _dpiX, tbH = (tr.Bottom - tr.Top) / _dpiY;
            bool isV = (edge == Win32Helper.ABE_LEFT || edge == Win32Helper.ABE_RIGHT);
            if (isV) {
                if (MainLayout.Orientation != System.Windows.Controls.Orientation.Vertical) { MainLayout.Orientation = System.Windows.Controls.Orientation.Vertical; MainLayout.Margin = new Thickness(0, 12, 0, 15); CpuGpuGroup.Margin = new Thickness(0, 0, 0, 10); RamDiskGroup.Margin = new Thickness(0, 0, 0, 10); }
                this.SizeToContent = SizeToContent.Height; this.Width = tbW; this.Left = tr.Left / _dpiX; this.Top = (tr.Bottom / _dpiY) - this.ActualHeight - 10;
            } else {
                if (MainLayout.Orientation != System.Windows.Controls.Orientation.Horizontal) { MainLayout.Orientation = System.Windows.Controls.Orientation.Horizontal; MainLayout.Margin = new Thickness(12, 0, 15, 0); CpuGpuGroup.Margin = new Thickness(0, 0, 10, 0); RamDiskGroup.Margin = new Thickness(0, 0, 10, 0); }
                this.SizeToContent = SizeToContent.Width; this.Height = tbH; this.Top = tr.Top / _dpiY;
                if (_settings.WidgetPositionX == -1) { this.Left = (tbW / 2.0) + 150; _settings.WidgetPositionX = this.Left; } else this.Left = _settings.WidgetPositionX;
            }
        }

        private void OnMouseDown(object s, MouseButtonEventArgs e) { if (!_settings.WidgetIsLocked && e.ChangedButton == MouseButton.Left) { _isDragging = true; _clickPosition = e.GetPosition(this); this.CaptureMouse(); } }
        private void OnMouseMove(object s, System.Windows.Input.MouseEventArgs e) { if (_isDragging) { var cur = e.GetPosition(this); double nx = this.Left + (cur.X - _clickPosition.X); 
            Win32Helper.MONITORINFO mi = new Win32Helper.MONITORINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win32Helper.MONITORINFO)) };
            if (Win32Helper.GetMonitorInfo(Win32Helper.MonitorFromWindow(_hwnd, Win32Helper.MONITOR_DEFAULTTOPRIMARY), ref mi)) {
                double min = mi.rcMonitor.Left / _dpiX, max = (mi.rcMonitor.Right / _dpiX) - this.Width;
                this.Left = Math.Clamp(nx, min, max); _settings.WidgetPositionX = this.Left;
            }
        } }
        private void OnMouseUp(object s, MouseButtonEventArgs e) { if (_isDragging) { _isDragging = false; this.ReleaseMouseCapture(); _settings.Save(); } }

        public void RefreshHardware() => _monitor.RefreshHardware();
        public void UpdateSettings() { _settingsUpdateTimer.Stop(); _settingsUpdateTimer.Start(); }

        private void ApplySettingsInternal()
        {
            if (_disposed) return;
            this.Opacity = _settings.WidgetOpacity; _monitor.UpdateInterval(_settings.WidgetRefreshInterval); ApplyWindowLock();
            CpuPanel.Visibility = _settings.ShowCpu ? Visibility.Visible : Visibility.Collapsed;
            GpuPanel.Visibility = _settings.ShowGpu ? Visibility.Visible : Visibility.Collapsed;
            RamPanel.Visibility = _settings.ShowRam ? Visibility.Visible : Visibility.Collapsed;
            DiskPanel.Visibility = _settings.ShowDisk ? Visibility.Visible : Visibility.Collapsed;
            UpPanel.Visibility = _settings.ShowUp ? Visibility.Visible : Visibility.Collapsed;
            DlPanel.Visibility = _settings.ShowDl ? Visibility.Visible : Visibility.Collapsed;
            var sv = _settings.EnableSparklines ? Visibility.Visible : Visibility.Collapsed;
            CpuSparkline.Visibility = sv; GpuSparkline.Visibility = sv; RamSparkline.Visibility = sv; DiskSparkline.Visibility = sv; NetUpSparkline.Visibility = sv; NetDlSparkline.Visibility = sv;

            if (_lastSparkColor != _settings.WidgetSparklineColor || _lastSparkOpacity != _settings.WidgetSparklineOpacity) {
                var b = GetCachedBrush(_settings.WidgetSparklineColor);
                CpuSparkline.Stroke = b; CpuSparkline.Opacity = _settings.WidgetSparklineOpacity;
                GpuSparkline.Stroke = b; GpuSparkline.Opacity = _settings.WidgetSparklineOpacity;
                RamSparkline.Stroke = b; RamSparkline.Opacity = _settings.WidgetSparklineOpacity;
                DiskSparkline.Stroke = b; DiskSparkline.Opacity = _settings.WidgetSparklineOpacity;
                NetUpSparkline.Stroke = b; NetUpSparkline.Opacity = _settings.WidgetSparklineOpacity;
                NetDlSparkline.Stroke = b; NetDlSparkline.Opacity = _settings.WidgetSparklineOpacity;
                _lastSparkColor = _settings.WidgetSparklineColor; _lastSparkOpacity = _settings.WidgetSparklineOpacity;
            }

            CpuGpuGroup.Visibility = (_settings.ShowCpu || _settings.ShowGpu) ? Visibility.Visible : Visibility.Collapsed;
            RamDiskGroup.Visibility = (_settings.ShowRam || _settings.ShowDisk) ? Visibility.Visible : Visibility.Collapsed;
            NetGroup.Visibility = (_settings.ShowUp || _settings.ShowDl) ? Visibility.Visible : Visibility.Collapsed;

            var f = GetCachedFont(_settings.WidgetFontFamily);
            if (_lastGlowColor != _settings.WidgetGlowColor || _lastGlowOpacity != _settings.WidgetGlowOpacity || _lastGlowBlur != _settings.WidgetGlowBlur) {
                WidgetGlow.Color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.WidgetGlowColor); WidgetGlow.Opacity = _settings.WidgetGlowOpacity; WidgetGlow.BlurRadius = _settings.WidgetGlowBlur;
                _lastGlowColor = _settings.WidgetGlowColor; _lastGlowOpacity = _settings.WidgetGlowOpacity; _lastGlowBlur = _settings.WidgetGlowBlur;
            }

            try {
                if (_lastBgColor != _settings.WidgetBackgroundColor || _lastBgColorAlt != _settings.WidgetBackgroundColorAlt || _lastBgOpacity != _settings.WidgetBackgroundOpacity) {
                    if (_settings.WidgetBackgroundColor == _settings.WidgetBackgroundColorAlt) GlassBorder.Background = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.WidgetBackgroundColor)) { Opacity = _settings.WidgetBackgroundOpacity };
                    else { var g = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(0, 1) }; g.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.WidgetBackgroundColor), 0)); g.GradientStops.Add(new GradientStop((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.WidgetBackgroundColorAlt), 1.0)); g.Opacity = _settings.WidgetBackgroundOpacity; g.Freeze(); GlassBorder.Background = g; }
                    _lastBgColor = _settings.WidgetBackgroundColor; _lastBgColorAlt = _settings.WidgetBackgroundColorAlt; _lastBgOpacity = _settings.WidgetBackgroundOpacity;
                }
                if (_lastBorderColor != _settings.WidgetBorderColor || _lastBorderThickness != _settings.WidgetBorderThickness) {
                    GlassBorder.BorderBrush = new SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(_settings.WidgetBorderColor)); GlassBorder.BorderThickness = new Thickness(_settings.WidgetBorderThickness);
                    _lastBorderColor = _settings.WidgetBorderColor; _lastBorderThickness = _settings.WidgetBorderThickness;
                }
            } catch { }

            FontWeight lw = _settings.WidgetLabelIsBold ? FontWeights.Bold : FontWeights.Normal;
            System.Windows.FontStyle ls = _settings.WidgetLabelIsItalic ? FontStyles.Italic : FontStyles.Normal;
            FontWeight vw = _settings.WidgetValueIsBold ? FontWeights.Bold : FontWeights.Normal;
            System.Windows.FontStyle vs = _settings.WidgetValueIsItalic ? FontStyles.Italic : FontStyles.Normal;

            UpdateElement(CpuLabel, _settings.CpuLabelColor, _settings.WidgetLabelFontSize, f, lw, ls); CpuLabel.Text = _settings.CpuDisplayName + "-";
            UpdateElement(GpuLabel, _settings.GpuLabelColor, _settings.WidgetLabelFontSize, f, lw, ls); GpuLabel.Text = _settings.GpuDisplayName + "-";
            UpdateElement(RamLabel, _settings.RamLabelColor, _settings.WidgetLabelFontSize, f, lw, ls); RamLabel.Text = _settings.RamDisplayName + "-";
            UpdateElement(DiskLabel, _settings.DiskLabelColor, _settings.WidgetLabelFontSize, f, lw, ls); DiskLabel.Text = _settings.DiskDisplayName + "-";
            UpdateElement(UpLabel, _settings.UpLabelColor, _settings.WidgetLabelFontSize, f, lw, ls); UpdateElement(DlLabel, _settings.DlLabelColor, _settings.WidgetLabelFontSize, f, lw, ls);
            UpdateElement(CpuText, _settings.CpuValueColor, _settings.WidgetValueFontSize, f, vw, vs); UpdateElement(GpuText, _settings.GpuValueColor, _settings.WidgetValueFontSize, f, vw, vs);
            UpdateElement(RamText, _settings.RamValueColor, _settings.WidgetValueFontSize, f, vw, vs); UpdateElement(DiskText, _settings.DiskValueColor, _settings.WidgetValueFontSize, f, vw, vs);
            UpdateElement(UpText, _settings.UpValueColor, _settings.WidgetValueFontSize, f, vw, vs); UpdateElement(DownText, _settings.DlValueColor, _settings.WidgetValueFontSize, f, vw, vs);
            Dispatcher.BeginInvoke(new Action(() => PositionOnTaskbar()), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        private void UpdateElement(FrameworkElement e, string c, double fs, System.Windows.Media.FontFamily f, FontWeight w, System.Windows.FontStyle s) {
            try { var b = GetCachedBrush(c); if (e is TextBlock tb) { tb.Foreground = b; tb.FontSize = fs; tb.FontFamily = f; tb.FontWeight = w; tb.FontStyle = s; } else if (e is Path p) { p.Fill = b; double sc = fs / 12.0; p.Width = 10 * sc; p.Height = 10 * sc; } } catch { }
        }

        protected override void OnClosed(EventArgs e) { _disposed = true; _settingsUpdateTimer.Stop(); CompositionTarget.Rendering -= OnRendering; _monitor.Stop(); base.OnClosed(e); }
    }
}
