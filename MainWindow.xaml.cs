using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace TaskBarOverlayToys
{
    public partial class MainWindow : Window, IVisualizerDataProvider
    {
        private readonly VisualizerEngine _visualizerEngine;
        private readonly WindowManagementService _windowManager;
        private readonly SystemService _systemService = new SystemService();
        private ResourceWidgetWindow? _resourceWidget;
        public ResourceWidgetWindow? ResourceWidget => _resourceWidget;
        public ContentControl VisualizerContainerProxy => VisualizerContainer;

        private readonly SecondaryWindowManager _secondaryWindowManager;
        public VisualizerEngine Engine => _visualizerEngine;
        public float CurrentVolume => _visualizerEngine.AudioAnalyzer.CurrentVolume;
        public float LeftVolume => _visualizerEngine.AudioAnalyzer.LeftVolume;
        public float RightVolume => _visualizerEngine.AudioAnalyzer.RightVolume;
        public double NormVolL => _visualizerEngine.NormVolL;
        public double NormVolR => _visualizerEngine.NormVolR;
        public double PeakVolume => _visualizerEngine.CurrentHeights.Length > 0 ? _visualizerEngine.CurrentHeights.Max() / this.Height : 0;
public double[] CurrentHeights => _visualizerEngine.CurrentHeights;
public double[] PeakHeights => _visualizerEngine.PeakHeights;
public double SmoothedEnergy => _visualizerEngine.SmoothedEnergy;
public PeakState HorizPeakStateL => _visualizerEngine.HorizPeakStateL;
public PeakState HorizPeakStateR => _visualizerEngine.HorizPeakStateR;
public PeakState[] PeakStates => _visualizerEngine.PeakStates;

public Color GetAccentColor() => GetGlowColor();
public Color GetSystemWindowsAccentColor() => _systemService.GetSystemAccentColor();

private VisualizerControl visualizerControl;private IntPtr _locationHook;
private IntPtr _foregroundHook;
private Win32Helper.WinEventDelegate? _hookDelegate;
private double _gradientFlowTimer = 0;
private DateTime _lastRenderTime = DateTime.Now;
private DateTime _lastShellCheckTime = DateTime.Now;

public AppSettings Settings { get; set; }
        private SettingsWindow? _settingsWindow;
        private TrayIconManager? _trayManager;
        private PositionWarningWindow? _warningWindow;
        private MMDeviceEnumerator _deviceEnumerator = new MMDeviceEnumerator();
        
        private bool _isShellVisible = true;
        private bool _isTaskbarHorizontal = true;
        private bool _userDismissedWarning = false;
        private DateTime _lastShellDetectTime = DateTime.MinValue;

        public MainWindow()
        {
            InitializeComponent();
            Settings = AppSettings.Load();
            _visualizerEngine = new VisualizerEngine(Settings);
            _windowManager = new WindowManagementService(this);
            _secondaryWindowManager = new SecondaryWindowManager(this);
            _warningWindow = new PositionWarningWindow();

            this.Opacity = Settings.Opacity;
            this.Background = new SolidColorBrush(Color.FromArgb(2, 0, 0, 0));

            visualizerControl = new VisualizerControl(this);
            visualizerControl.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 20, ShadowDepth = 0, Opacity = 0.6, Color = System.Windows.Media.Colors.Cyan
            };
            VisualizerContainer.Content = visualizerControl;

            this.Closing += (s, e) => { 
                if (_locationHook != IntPtr.Zero) Win32Helper.UnhookWinEvent(_locationHook);
                if (_foregroundHook != IntPtr.Zero) Win32Helper.UnhookWinEvent(_foregroundHook);
                _secondaryWindowManager.CloseAll();
                _visualizerEngine.Stop(); 
                _trayManager?.Dispose(); 
                _warningWindow?.Close();
                Settings.Save(); 
            };
            this.MouseLeftButtonDown += (s, e) => 
            { 
                if (!Settings.IsLocked) 
                {
                    this.DragMove();
                    // After DragMove completes, save the custom position
                    Settings.Alignment = "Custom";
                    Settings.VisualizerPositionX = this.Left;
                    Settings.Save();

                    // Update Settings UI if it's open
                    if (_settingsWindow != null && _settingsWindow.IsVisible)
                    {
                        _settingsWindow.UpdateDynamicAccent(); // This also updates highlights
                    }
                }
            };
            
            _settingsWindow = new SettingsWindow(this);
            _trayManager = new TrayIconManager(this);

            SetupHooks();
            UpdateStartupRegistry(Settings.RunAtStartup);
        }

        private void SetupHooks()
        {
            _hookDelegate = new Win32Helper.WinEventDelegate(WinEventProc);
            _locationHook = Win32Helper.SetWinEventHook(Win32Helper.EVENT_OBJECT_LOCATIONCHANGE, Win32Helper.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _hookDelegate, 0, 0, Win32Helper.WINEVENT_OUTOFCONTEXT);
            _foregroundHook = Win32Helper.SetWinEventHook(Win32Helper.EVENT_SYSTEM_FOREGROUND, Win32Helper.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _hookDelegate, 0, 0, Win32Helper.WINEVENT_OUTOFCONTEXT);
            
            _secondaryWindowManager.SynchronizeTaskbars(_windowManager);
            UpdateState();
        }

        private void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (eventType == Win32Helper.EVENT_OBJECT_LOCATIONCHANGE)
            {
                StringBuilder sb = new StringBuilder(256);
                Win32Helper.GetClassName(hwnd, sb, sb.Capacity);
                string className = sb.ToString();
                
                if (className == "Shell_TrayWnd" || className == "Shell_SecondaryTrayWnd")
                {
                    _secondaryWindowManager.SynchronizeTaskbars(_windowManager);
                }
            }
            UpdateState();
        }

        private void UpdateState()
        {
            bool currentHorizontal = _windowManager.IsTaskbarHorizontal();
            
            if (currentHorizontal != _isTaskbarHorizontal)
            {
                _isTaskbarHorizontal = currentHorizontal;
                _userDismissedWarning = false; 
                if (_isTaskbarHorizontal)
                {
                    if (_warningWindow != null) _warningWindow.Hide();
                    this.Opacity = Settings.EnableVisualizer ? Settings.Opacity : 0;
                    if (_resourceWidget != null) _resourceWidget.Opacity = Settings.WidgetOpacity;
                }
            }

            if (!_isTaskbarHorizontal)
            {
                if (this.Opacity > 0) this.Opacity = 0;
                if (_resourceWidget != null && _resourceWidget.Opacity > 0) _resourceWidget.Opacity = 0;
                
                if (_warningWindow != null && !_warningWindow.IsVisible && !_userDismissedWarning) 
                {
                    _warningWindow.Show();
                    _warningWindow.IsVisibleChanged += (sw, ew) => { if (!_warningWindow.IsVisible) _userDismissedWarning = true; };
                }
                return;
            }

            UpdateShellVisibility();
            if (Settings.IsLocked && _isShellVisible) 
            {
                _windowManager.PositionOnTaskbar(Settings);
                _secondaryWindowManager.UpdatePositions();
                if (_resourceWidget != null && Settings.WidgetIsLocked) _resourceWidget.PositionOnTaskbar();
            }
            if (_isShellVisible) _windowManager.EnsureTopmost();
        }

        public void ShowSettings() => _settingsWindow?.Show();

        public void UpdateStartupRegistry(bool enable) => _systemService.UpdateStartupRegistry(enable);
        public void UpdatePositionAndBars() 
        {
            _windowManager.PositionOnTaskbar(Settings);
            _secondaryWindowManager.UpdatePositions();
        }

        private void UpdateShellVisibility()
        {
            bool shouldShow = _windowManager.CheckShellVisibility(Settings);

            if (shouldShow && (DateTime.Now - _lastShellDetectTime).TotalMilliseconds < 1500)
            {
                Dispatcher.BeginInvoke(new Action(() => _windowManager.PositionOnTaskbar(Settings)), DispatcherPriority.Render);
            }

            if (shouldShow != _isShellVisible)
            {
                _isShellVisible = shouldShow;
                if (_isShellVisible)
                {
                    _lastShellDetectTime = DateTime.Now;
                    _windowManager.PositionOnTaskbar(Settings);
                    Dispatcher.BeginInvoke(new Action(() => {
                        this.Opacity = Settings.EnableVisualizer ? Settings.Opacity : 0;
                        if (_resourceWidget != null) _resourceWidget.Opacity = Settings.WidgetOpacity;
                    }), DispatcherPriority.Background);
                }
                else 
                {
                    this.Opacity = 0;
                    if (_resourceWidget != null) _resourceWidget.Opacity = 0;
                }
            }
        }

        public void ApplyWindowLock()
        {
            _windowManager.ApplyWindowLock(Settings.IsLocked);
            _secondaryWindowManager.ApplyWindowLock();
            if (Settings.IsLocked)
            {
                this.Background = new SolidColorBrush(Color.FromArgb(2, 0, 0, 0));
                _windowManager.PositionOnTaskbar(Settings);
                EditModeOverlay.Visibility = Visibility.Collapsed;
            }
            else 
            {
                this.Background = new SolidColorBrush(Color.FromArgb(40, 0, 229, 255)); // Subtle cyan tint
                EditModeOverlay.Visibility = Visibility.Visible;
            }
        }

        public void ApplyGpuSettings()
        {
            _windowManager.ApplyGpuSettings(Settings.UseGpuAcceleration);
            visualizerControl.CacheMode = null; 
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyWindowLock();
            ApplyGpuSettings();
            InitializeBars();
            _windowManager.PositionOnTaskbar(Settings);
            UpdateResourceWidgetState();
            
            MMDevice? target = null;
            if (!string.IsNullOrEmpty(Settings.SelectedDeviceId))
            {
                try { target = _deviceEnumerator.GetDevice(Settings.SelectedDeviceId); } catch { }
            }
            StartAudioCapture(target);
            CompositionTarget.Rendering += OnRendering;
        }

        public void UpdateResourceWidgetState()
        {
            if (Settings.ShowSystemResources)
            {
                if (_resourceWidget == null)
                {
                    _resourceWidget = new ResourceWidgetWindow(Settings);
                    _resourceWidget.Show();
                    _resourceWidget.UpdateSettings();
                }
                else
                {
                    _resourceWidget.UpdateSettings();
                }
            }
            else
            {
                _resourceWidget?.Close();
                _resourceWidget = null;
            }
        }

        public void InitializeBars()
        {
            _visualizerEngine.InitializeBars();
            UpdateGradientCache();
        }

        private List<(Color Color, double Offset)> _parsedGradientStops = new();

        public void UpdateGradientCache()
        {
            _parsedGradientStops.Clear();
            if (Settings.CustomGradientStops != null)
            {
                foreach (var stop in Settings.CustomGradientStops.OrderBy(s => s.Offset))
                {
                    try { _parsedGradientStops.Add(((Color)ColorConverter.ConvertFromString(stop.Color), stop.Offset)); }
                    catch { _parsedGradientStops.Add((System.Windows.Media.Colors.White, stop.Offset)); }
                }
            }
            visualizerControl.UpdateVisuals();
            _secondaryWindowManager.UpdateVisuals();
            ApplyGpuSettings();
            if (visualizerControl.Effect is System.Windows.Media.Effects.DropShadowEffect glow) glow.Color = GetAccentColor();
            if (_settingsWindow?.IsVisible == true) _settingsWindow.UpdateDynamicAccent();
        }

        public void StartAudioCapture(MMDevice? device = null)
        {
            _visualizerEngine.StartCapture(device, () => { if (this.IsVisible) StartAudioCapture(); });
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            _visualizerEngine.Update(this.ActualWidth, this.ActualHeight);

            if ((DateTime.Now - _lastShellCheckTime).TotalMilliseconds > 250)
            {
                _lastShellCheckTime = DateTime.Now;
                UpdateShellVisibility();
            }

            if (visualizerControl.Effect is System.Windows.Media.Effects.DropShadowEffect glow)
            {
                glow.Opacity = 0.6;
                glow.BlurRadius = 20;
            }

            _gradientFlowTimer = (_gradientFlowTimer + 0.01) % 1.0; // Use fixed increment for gradient flow

            if (!Settings.EnableVisualizer || !_isShellVisible || !_isTaskbarHorizontal)
            {
                this.Opacity = 0;
            }
            else if (_visualizerEngine.AudioAnalyzer.CurrentVolume < 0.0001f)
            {
                this.Opacity = Settings.AutoHideWhenSilent ? Math.Max(0, this.Opacity - 0.03) : Math.Min(Settings.Opacity, this.Opacity + 0.03);
            }
            else
            {
                this.Opacity = Math.Min(Settings.Opacity, this.Opacity + 0.06);
            }
            visualizerControl.InvalidateVisual();
        }

        public Color GetColorForBar(int index, int total)
        {
            if (Settings.UseGradients) return SampleGradient((double)index / Math.Max(1, total - 1));
            return GetGlowColor();
        }

        private Color SampleGradient(double offset)
        {
            if (_parsedGradientStops.Count == 0) return GetGlowColor();
            offset = (offset + _gradientFlowTimer) % 1.0;
            if (offset <= _parsedGradientStops[0].Offset) return _parsedGradientStops[0].Color;
            if (offset >= _parsedGradientStops.Last().Offset) return _parsedGradientStops.Last().Color;
            for (int i = 0; i < _parsedGradientStops.Count - 1; i++)
            {
                if (offset >= _parsedGradientStops[i].Offset && offset <= _parsedGradientStops[i+1].Offset)
                {
                    double t = (offset - _parsedGradientStops[i].Offset) / (_parsedGradientStops[i+1].Offset - _parsedGradientStops[i].Offset);
                    var c1 = _parsedGradientStops[i].Color; var c2 = _parsedGradientStops[i+1].Color;
                    return Color.FromRgb((byte)(c1.R + (c2.R - c1.R) * t), (byte)(c1.G + (c2.G - c1.G) * t), (byte)(c1.B + (c2.B - c1.B) * t));
                }
            }
            return GetGlowColor();
        }

        public Color GetGlowColor()
        {
            if (Settings.CustomGradientStops.Count > 0)
            {
                try { return (Color)ColorConverter.ConvertFromString(Settings.CustomGradientStops[0].Color); }
                catch { return System.Windows.Media.Colors.White; }
            }
            return _systemService.GetSystemAccentColor();
        }
    }
}
