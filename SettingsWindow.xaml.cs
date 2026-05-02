using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using NAudio.CoreAudioApi;
using System.Windows.Controls;
using System.Windows.Input;
using WButton = System.Windows.Controls.Button;
using WRadioButton = System.Windows.Controls.RadioButton;
using WBrush = System.Windows.Media.Brush;
using WColor = System.Windows.Media.Color;
using WColorConverter = System.Windows.Media.ColorConverter;
using WPoint = System.Windows.Point;
using WApplication = System.Windows.Application;
using WCheckBox = System.Windows.Controls.CheckBox;
using WBrushes = System.Windows.Media.Brushes;

namespace TaskBarOverlayToys
{
    public static class SmoothScrollViewerHelper
    {
        public static readonly DependencyProperty VerticalOffsetProperty = DependencyProperty.RegisterAttached(
            "VerticalOffset", typeof(double), typeof(SmoothScrollViewerHelper),
            new PropertyMetadata(0.0, OnVerticalOffsetChanged));
        public static void SetVerticalOffset(DependencyObject element, double value) => element.SetValue(VerticalOffsetProperty, value);
        public static double GetVerticalOffset(DependencyObject element) => (double)element.GetValue(VerticalOffsetProperty);
        private static void OnVerticalOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is ScrollViewer scrollViewer) scrollViewer.ScrollToVerticalOffset((double)e.NewValue);
        }
    }

    public partial class SettingsWindow : Window
    {
        private MainWindow _mainWindow;
        private bool _isUpdating = false;
        private double _currentScrollTarget = 0;
        private DispatcherTimer _saveDebounceTimer;
        private List<MMDevice> _devices = new List<MMDevice>();
        private double _smoothedL = 0, _smoothedR = 0;
        private double _peakL = 0, _peakR = 0;
        private double _peakTimerL = 0, _peakTimerR = 0;
        private DateTime _lastMeterUpdate = DateTime.Now;
        private class MotionState { public double CurrentScale = 1.0; public double TargetScale = 1.0; }
        private readonly Dictionary<WButton, MotionState> _buttonMotions = new();

        public SettingsWindow(MainWindow mainWindow)
        {
            InitializeComponent();
            _mainWindow = mainWindow;
            PopulateDevices();
            LoadSettingsIntoUI();
            DetectGpuAcceleration();
            this.PreviewMouseWheel += SettingsWindow_PreviewMouseWheel;
            CompositionTarget.Rendering += (s, ev) => { 
                if (this.IsVisible && this.WindowState != WindowState.Minimized) {
                    try {
                        DateTime now = DateTime.Now;
                        double deltaTime = (now - _lastMeterUpdate).TotalSeconds;
                        _lastMeterUpdate = now;
                        if (deltaTime > 0.1) deltaTime = 0.016;

                        double targetL = _mainWindow.NormVolL; double targetR = _mainWindow.NormVolR;
                        double uiSmoothness = 0.85; double lerpFactor = (1.0 - Math.Pow(uiSmoothness, deltaTime * 60.0));
                        _smoothedL += (targetL - _smoothedL) * lerpFactor; _smoothedR += (targetR - _smoothedR) * lerpFactor;
                        if (targetL >= _peakL) { _peakL = targetL; _peakTimerL = 1.5; } else { if (_peakTimerL > 0) _peakTimerL -= deltaTime; else _peakL = Math.Max(0, _peakL - (1.2 * deltaTime)); }
                        if (targetR >= _peakR) { _peakR = targetR; _peakTimerR = 1.5; } else { if (_peakTimerR > 0) _peakTimerR -= deltaTime; else _peakR = Math.Max(0, _peakR - (1.2 * deltaTime)); }
                        
                        foreach (var pair in _buttonMotions.ToList()) {
                            var btn = pair.Key; var state = pair.Value;
                            double motionLerp = (1.0 - Math.Pow(0.75, deltaTime * 60.0));
                            state.CurrentScale += (state.TargetScale - state.CurrentScale) * motionLerp;
                            if (btn.RenderTransform is ScaleTransform st) { st.ScaleX = state.CurrentScale; st.ScaleY = state.CurrentScale; }
                        }

                        if (MainTabControl.SelectedIndex == 0) {
                            var rw = _mainWindow.ResourceWidget;
                            if (rw != null) {
                                DashboardCpuText.Text = $"{(int)rw.CurCpu}%";
                                DashboardGpuText.Text = $"{(int)rw.CurGpu}%";
                                DashboardRamText.Text = $"{(int)rw.CurRam}%";
                            }
                            VisualizerStatusDot.Fill = _mainWindow.Settings.ShowPeaks ? WBrushes.Lime : WBrushes.Red;
                            WidgetStatusDot.Fill = _mainWindow.Settings.ShowSystemResources ? WBrushes.Lime : WBrushes.Red;
                        }

                        double availableWidth = VolumeMeterContainerL.ActualWidth - 2;
                        if (availableWidth > 0) {
                            VolumeMeterIndicatorL.Width = Math.Clamp(_smoothedL, 0, 1.0) * availableWidth;
                            VolumeMeterIndicatorR.Width = Math.Clamp(_smoothedR, 0, 1.0) * availableWidth;
                            Canvas.SetLeft(PeakIndicatorL, Math.Max(0, (Math.Clamp(_peakL, 0, 1.0) * availableWidth) - 1));
                            Canvas.SetLeft(PeakIndicatorR, Math.Max(0, (Math.Clamp(_peakR, 0, 1.0) * availableWidth) - 1));
                        }
                    } catch { }
                }
            };
            _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _saveDebounceTimer.Tick += (s, e) => { _saveDebounceTimer.Stop(); _mainWindow.Settings.Save(); };
        }

        private void MainTabControl_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.Source == MainTabControl) {
                var sb = this.Resources["TabSlideIn"] as System.Windows.Media.Animation.Storyboard;
                if (sb != null) {
                    var grid = VisualTreeHelper.GetChild(MainTabControl, 0) as Grid;
                    if (grid != null) {
                        var contentHost = grid.Children.Cast<UIElement>().FirstOrDefault(x => x is Border b && Grid.GetColumn(b) == 1) as Border;
                        if (contentHost != null) {
                            var presenter = contentHost.Child as Grid;
                            if (presenter != null) { presenter.RenderTransform = new TranslateTransform(0, 20); sb.Begin(presenter); }
                        }
                    }
                }
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e) { ApplyGlassEffect(); UpdateDynamicAccent(); }

        private void ApplyGlassEffect()
        {
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            int darkMode = 1; Win32Helper.DwmSetWindowAttribute(hwnd, Win32Helper.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkMode, sizeof(int));
            int cornerPreference = Win32Helper.DWMWCP_ROUND; Win32Helper.DwmSetWindowAttribute(hwnd, Win32Helper.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPreference, sizeof(int));
            int backdropType = Win32Helper.DWMWBT_MICA; int result = Win32Helper.DwmSetWindowAttribute(hwnd, Win32Helper.DWMWA_SYSTEMBACKDROP_TYPE, ref backdropType, sizeof(int));
            if (result != 0) {
                var accent = new Win32Helper.AccentPolicy { AccentState = Win32Helper.AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND, GradientColor = 0x01000000 };
                int accentStructSize = System.Runtime.InteropServices.Marshal.SizeOf(accent);
                IntPtr accentPtr = System.Runtime.InteropServices.Marshal.AllocHGlobal(accentStructSize);
                System.Runtime.InteropServices.Marshal.StructureToPtr(accent, accentPtr, false);
                var data = new Win32Helper.WindowCompositionAttributeData { Attribute = Win32Helper.WindowCompositionAttribute.WCA_ACCENT_POLICY, SizeOfData = accentStructSize, Data = accentPtr };
                Win32Helper.SetWindowCompositionAttribute(hwnd, ref data); System.Runtime.InteropServices.Marshal.FreeHGlobal(accentPtr);
            }
        }

        private void SettingsWindow_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            var scrollViewer = FindVisualChild<ScrollViewer>(MainTabControl.SelectedContent as DependencyObject);
            if (scrollViewer != null && scrollViewer.ScrollableHeight > 0) {
                if (Math.Abs(scrollViewer.VerticalOffset - _currentScrollTarget) > 150) _currentScrollTarget = scrollViewer.VerticalOffset;
                double newTarget = Math.Clamp(_currentScrollTarget - (e.Delta * 2.5), 0, scrollViewer.ScrollableHeight);
                if (Math.Abs(newTarget - _currentScrollTarget) < 1 && (newTarget <= 0 || newTarget >= scrollViewer.ScrollableHeight)) return;
                _currentScrollTarget = newTarget;
                var animation = new System.Windows.Media.Animation.DoubleAnimation { To = _currentScrollTarget, Duration = TimeSpan.FromMilliseconds(200), EasingFunction = new System.Windows.Media.Animation.QuadraticEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } };
                scrollViewer.BeginAnimation(SmoothScrollViewerHelper.VerticalOffsetProperty, animation); e.Handled = true;
            }
        }

        private T? FindVisualChild<T>(DependencyObject? obj) where T : DependencyObject
        {
            if (obj == null) return null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++) { var child = VisualTreeHelper.GetChild(obj, i); if (child is T t) return t; var childOfChild = FindVisualChild<T>(child); if (childOfChild != null) return childOfChild; }
            return null;
        }

        private void PopulateDevices()
        {
            _isUpdating = true; DeviceListContainer.Children.Clear();
            DeviceListContainer.Children.Add(CreateDeviceCard("Default Windows Output", null, "System Managed"));
            var enumerator = new MMDeviceEnumerator(); _devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).ToList();
            foreach (var device in _devices) DeviceListContainer.Children.Add(CreateDeviceCard(device.FriendlyName, device.ID, "Ready"));
            HighlightSelectedDevice(); _isUpdating = false;
        }

        private WRadioButton CreateDeviceCard(string name, string? id, string status)
        {
            var card = new WRadioButton { Content = name, Tag = id, Style = (Style)this.Resources["DeviceCardStyle"], GroupName = "AudioDevices" };
            card.Loaded += (s, e) => { if (s is WRadioButton rb && rb.Template.FindName("DeviceStatus", rb) is TextBlock st) st.Text = status; };
            card.Click += DeviceButton_Click; return card;
        }

        private void DeviceButton_Click(object sender, RoutedEventArgs e)
        {
            if (_isUpdating || _mainWindow == null) return;
            if (sender is WRadioButton rb) {
                string? deviceId = rb.Tag as string; _mainWindow.Settings.SelectedDeviceId = deviceId;
                if (string.IsNullOrEmpty(deviceId)) _mainWindow.StartAudioCapture(null);
                else { var device = _devices.FirstOrDefault(d => d.ID == deviceId); if (device != null) _mainWindow.StartAudioCapture(device); }
                HighlightSelectedDevice(); DebounceSave();
            }
        }

        private void HighlightSelectedDevice()
        {
            string? selectedId = _mainWindow.Settings.SelectedDeviceId;
            foreach (var child in DeviceListContainer.Children) { if (child is WRadioButton rb) { string? btnId = rb.Tag as string; rb.IsChecked = (string.IsNullOrEmpty(selectedId) && string.IsNullOrEmpty(btnId)) || (selectedId == btnId); } }
        }

        private void DebounceSave() { _saveDebounceTimer.Stop(); _saveDebounceTimer.Start(); }

        private void DetectGpuAcceleration()
        {
            int tier = RenderCapability.Tier >> 16;
            if (tier >= 2) { GpuStatusText.Text = "ACTIVE (GPU)"; GpuStatusDot.Fill = WBrushes.Lime; }
            else { GpuStatusText.Text = "INACTIVE (CPU)"; GpuStatusDot.Fill = WBrushes.Red; }
        }

        private void LoadSettingsIntoUI()
        {
            _isUpdating = true; var s = _mainWindow.Settings;
            AlignLeftRadio.IsChecked = s.Alignment == "Left"; AlignCenterRadio.IsChecked = s.Alignment == "Center"; AlignRightRadio.IsChecked = s.Alignment == "Right";
            GpuCheckBox.IsChecked = s.UseGpuAcceleration; AutoHideCheckBox.IsChecked = s.AutoHideWhenSilent;
            HideTaskbarHiddenCheckBox.IsChecked = s.HideWhenTaskbarHidden; StartupCheckBox.IsChecked = s.RunAtStartup;
            EnableFrequencySmoothingCheckBox.IsChecked = s.EnableFrequencySmoothing;
            VisualizerEnableCheckBox.IsChecked = s.EnableVisualizer;

            if (PeaksCheckBoxDesigner != null) PeaksCheckBoxDesigner.IsChecked = s.ShowPeaks;
            PeakFlashCheckBox.IsChecked = s.PeakImpactFlash;
            SmoothnessSlider.Value = s.Smoothness;

            // Pulse Designer Initial State
            UpdateWidgetColorBox(PulseColorStartBox, s.LaserPulseColorStart);
            UpdateWidgetColorBox(PulseColorEndBox, s.LaserPulseColorEnd);
            PulseOpacitySlider.Value = s.LaserPulseOpacity;
            PulseGlowSlider.Value = s.LaserPulseGlow;
            PulseSpeedSlider.Value = s.LaserPulseSpeed;
            UpdatePulsePreview();
            UpdatePulseDesignerVisibility();

            if (WidgetFontComboBox.Items.Count == 0) foreach (var font in Fonts.SystemFontFamilies.OrderBy(f => f.Source)) WidgetFontComboBox.Items.Add(font.Source);
            WidgetFontComboBox.SelectedItem = s.WidgetFontFamily;
            ShowSystemResourcesCheckBox.IsChecked = s.ShowSystemResources; WidgetIntervalSlider.Value = s.WidgetRefreshInterval;
            LockCheckBox.IsChecked = s.WidgetIsLocked; WidgetOpacitySlider.Value = s.WidgetOpacity;
            WidgetLabelSizeSlider.Value = s.WidgetLabelFontSize; LabelBoldCheckBox.IsChecked = s.WidgetLabelIsBold; LabelItalicCheckBox.IsChecked = s.WidgetLabelIsItalic;
            WidgetValueSizeSlider.Value = s.WidgetValueFontSize; ValueBoldCheckBox.IsChecked = s.WidgetValueIsBold; ValueItalicCheckBox.IsChecked = s.WidgetValueIsItalic;
            UpdateWidgetColorBox(WidgetBgColorBox, s.WidgetBackgroundColor);
            UpdateWidgetColorBox(WidgetBgColorAltBox, s.WidgetBackgroundColorAlt);
            WidgetBackgroundOpacitySlider.Value = s.WidgetBackgroundOpacity;
            UpdateWidgetColorBox(WidgetGlowColorBox, s.WidgetGlowColor); WidgetGlowIntensitySlider.Value = s.WidgetGlowOpacity; WidgetGlowBlurSlider.Value = s.WidgetGlowBlur;
            UpdateWidgetColorBox(CpuLabelColorBox, s.CpuLabelColor); UpdateWidgetColorBox(CpuValueColorBox, s.CpuValueColor);
            UpdateWidgetColorBox(GpuLabelColorBox, s.GpuLabelColor); UpdateWidgetColorBox(GpuValueColorBox, s.GpuValueColor);
            UpdateWidgetColorBox(RamLabelColorBox, s.RamLabelColor); UpdateWidgetColorBox(RamValueColorBox, s.RamValueColor);
            UpdateWidgetColorBox(DiskLabelColorBox, s.DiskLabelColor); UpdateWidgetColorBox(DiskValueColorBox, s.DiskValueColor);
            UpdateWidgetColorBox(UpLabelColorBox, s.UpLabelColor); UpdateWidgetColorBox(UpValueColorBox, s.UpValueColor);
            UpdateWidgetColorBox(DlLabelColorBox, s.DlLabelColor); UpdateWidgetColorBox(DlValueColorBox, s.DlValueColor);
            ShowCpuCheckBox.IsChecked = s.ShowCpu; ShowGpuCheckBox.IsChecked = s.ShowGpu; ShowRamCheckBox.IsChecked = s.ShowRam;
            ShowDiskCheckBox.IsChecked = s.ShowDisk; ShowUpCheckBox.IsChecked = s.ShowUp; ShowDlCheckBox.IsChecked = s.ShowDl;
            EnableSparklinesCheckBox.IsChecked = s.EnableSparklines; 
            EnableAdaptiveSparklinesCheckBox.IsChecked = s.EnableAdaptiveSparklines;
            EnableSmoothInterpolationCheckBox.IsChecked = s.EnableSmoothValueInterpolation;
            EnableCriticalColorCheckBox.IsChecked = s.EnableCriticalColorGrading; CriticalThresholdSlider.Value = s.CriticalThreshold;
            UpdateWidgetColorBox(SparklineColorBox, s.WidgetSparklineColor); SparklineIntensitySlider.Value = s.WidgetSparklineOpacity;
            CpuNameBox.Text = s.CpuDisplayName; GpuNameBox.Text = s.GpuDisplayName; RamNameBox.Text = s.RamDisplayName; DiskNameBox.Text = s.DiskDisplayName;
            PopulateHardwareLists();
            BeatDetectionCheckBox.IsChecked = s.EnableBeatDetection;
            GradientCheckBox.IsChecked = s.UseGradients; 
            MirrorCheckBox.IsChecked = s.MirrorMode;
            SplitStereoCheckBox.IsChecked = s.SplitStereo; SmoothingCheckBox.IsChecked = s.InterBarSmoothing;
            UpdateButtonHighlights(); HighlightPeakShape(s.PeakShape); HighlightAlignment(s.Alignment); UpdateDynamicAccent();
            var buttons = FindVisualChildren<WButton>(this);
            foreach (var btn in buttons) {
                if (!_buttonMotions.ContainsKey(btn)) {
                    _buttonMotions[btn] = new MotionState();
                    btn.RenderTransform = new ScaleTransform(1.0, 1.0); btn.RenderTransformOrigin = new WPoint(0.5, 0.5);
                    btn.MouseEnter += (s, ev) => { if (_buttonMotions.ContainsKey(btn)) _buttonMotions[btn].TargetScale = 1.05; };
                    btn.MouseLeave += (s, ev) => { if (_buttonMotions.ContainsKey(btn)) _buttonMotions[btn].TargetScale = 1.0; };
                }
            }
            _isUpdating = false;
        }

        private void UpdatePulsePreview()
        {
            try {
                PulseDesignerPreviewBrush.GradientStops[0].Color = (WColor)WColorConverter.ConvertFromString(_mainWindow.Settings.LaserPulseColorStart);
                PulseDesignerPreviewBrush.GradientStops[1].Color = (WColor)WColorConverter.ConvertFromString(_mainWindow.Settings.LaserPulseColorEnd);
                PulseDesignerPreviewBrush.Opacity = _mainWindow.Settings.LaserPulseOpacity;
            } catch { }
        }

        private void SyncPulseStart_Click(object sender, RoutedEventArgs e)
        {
            var color = _mainWindow.GetSystemWindowsAccentColor();
            string hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            _mainWindow.Settings.LaserPulseColorStart = hex; UpdateWidgetColorBox(PulseColorStartBox, hex);
            UpdatePulsePreview(); _mainWindow.UpdateGradientCache(); DebounceSave();
        }

        private void SyncPulseEnd_Click(object sender, RoutedEventArgs e)
        {
            var color = _mainWindow.GetSystemWindowsAccentColor();
            string hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
            _mainWindow.Settings.LaserPulseColorEnd = hex; UpdateWidgetColorBox(PulseColorEndBox, hex);
            UpdatePulsePreview(); _mainWindow.UpdateGradientCache(); DebounceSave();
        }

        private void PulseColorBox_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border) {
                using (var dialog = new System.Windows.Forms.ColorDialog()) {
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) {
                        string hex = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
                        UpdateWidgetColorBox(border, hex);
                        if (border == PulseColorStartBox) _mainWindow.Settings.LaserPulseColorStart = hex;
                        else if (border == PulseColorEndBox) _mainWindow.Settings.LaserPulseColorEnd = hex;
                        UpdatePulsePreview(); _mainWindow.UpdateGradientCache(); DebounceSave();
                    }
                }
            }
        }

        private void PulseDesigner_Changed(object sender, MouseButtonEventArgs e)
        {
            if (_isUpdating || _mainWindow == null) return;
            _mainWindow.Settings.LaserPulseOpacity = (float)PulseOpacitySlider.Value;
            _mainWindow.Settings.LaserPulseGlow = (float)PulseGlowSlider.Value;
            _mainWindow.Settings.LaserPulseSpeed = (float)PulseSpeedSlider.Value;
            UpdatePulsePreview(); _mainWindow.UpdateGradientCache(); DebounceSave();
        }

        private void ResetPulseDesigner_Click(object sender, RoutedEventArgs e)
        {
            var s = _mainWindow.Settings;
            s.LaserPulseColorStart = "#00FFFF"; s.LaserPulseColorEnd = "#7000FF"; s.LaserPulseOpacity = 0.8f;
            s.LaserPulseGlow = 0.6f; s.LaserPulseSpeed = 1.0f;
            UpdateWidgetColorBox(PulseColorStartBox, s.LaserPulseColorStart);
            UpdateWidgetColorBox(PulseColorEndBox, s.LaserPulseColorEnd);
            PulseOpacitySlider.Value = s.LaserPulseOpacity;
            PulseGlowSlider.Value = s.LaserPulseGlow;
            PulseSpeedSlider.Value = s.LaserPulseSpeed;
            UpdatePulsePreview(); _mainWindow.UpdateGradientCache(); DebounceSave();
        }

        private void UpdatePulseDesignerVisibility()
        {
            if (_mainWindow == null || SpectralPulseDesignerHeader == null) return;
            string[] spectralStyles = { "PeaksOnly", "Stardust", "Nebula", "Lasers", "LaserDouble", "LaserPulse", "LaserScan" };
            var vis = spectralStyles.Contains(_mainWindow.Settings.VisualStyle) ? Visibility.Visible : Visibility.Collapsed;
            SpectralPulseDesignerHeader.Visibility = vis;
            SpectralPulseDesignerBorder.Visibility = vis;
        }

        private IEnumerable<T> FindVisualChildren<T>(DependencyObject? depObj) where T : DependencyObject {
            if (depObj != null) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(depObj); i++) {
                DependencyObject child = VisualTreeHelper.GetChild(depObj, i);
                if (child != null && child is T t) yield return t;
                if (child != null) foreach (T childOfChild in FindVisualChildren<T>(child)) yield return childOfChild;
            } }
        }

        public void UpdateDynamicAccent()
        {
            if (_mainWindow == null) return;
            try {
                WColor color = _mainWindow.GetAccentColor();
                this.Resources["AccentColor"] = color; 
                this.Resources["AccentBrush"] = new SolidColorBrush(color);
                this.Resources["MutedAccentBrush"] = new SolidColorBrush(color) { Opacity = 0.15 };
                UpdateButtonHighlights();
            } catch { }
        }

        private void StylePeaks_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "PeaksOnly"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleEKG_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "EKG"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleStardust_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "Stardust"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleLasers_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "Lasers"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleLaserDouble_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "LaserDouble"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleLaserPulse_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "LaserPulse"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleLaserScan_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "LaserScan"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleNebula_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "Nebula"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StylePeakMeter_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "PeakMeter"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleNeonSpectrum_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "NeonSpectrum"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleRibbonVU_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "RibbonVU"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleRibbonFire_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "RibbonFire"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleRibbonIce_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "RibbonIce"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleGhostRibbon_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "GhostRibbon"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleLaserOsc_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "LaserOsc"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }
        private void StyleLaserGrid_Click(object s, RoutedEventArgs e) { _mainWindow.Settings.VisualStyle = "LaserGrid"; _mainWindow.UpdateGradientCache(); UpdateDynamicAccent(); UpdateButtonHighlights(); UpdatePulseDesignerVisibility(); DebounceSave(); }

        private void SettingsChanged(object sender, RoutedEventArgs e) {
            if (_mainWindow == null || _isUpdating) return;
            var s = _mainWindow.Settings;
            if (sender is WCheckBox cb) {
                if (cb == GpuCheckBox) { s.UseGpuAcceleration = cb.IsChecked ?? false; _mainWindow.ApplyGpuSettings(); DetectGpuAcceleration(); }
                else if (cb == StartupCheckBox) { s.RunAtStartup = cb.IsChecked ?? false; _mainWindow.UpdateStartupRegistry(s.RunAtStartup); }
                else if (cb == BeatDetectionCheckBox) s.EnableBeatDetection = cb.IsChecked ?? false;
                else if (cb == VisualizerEnableCheckBox)
                {
                    s.EnableVisualizer = cb.IsChecked ?? false;
                    VisualizerStatusDot.Fill = s.EnableVisualizer ? WBrushes.Lime : WBrushes.Red;
                    _mainWindow.Opacity = s.EnableVisualizer ? s.Opacity : 0;
                }
                else if (cb == PeaksCheckBoxDesigner)
                {
                    s.ShowPeaks = cb.IsChecked ?? false;
                }
                else if (cb == PeakFlashCheckBox) s.PeakImpactFlash = cb.IsChecked ?? false;
                else if (cb == GradientCheckBox) s.UseGradients = cb.IsChecked ?? false;
                else if (cb == AutoHideCheckBox) s.AutoHideWhenSilent = cb.IsChecked ?? false;
                else if (cb == HideTaskbarHiddenCheckBox) s.HideWhenTaskbarHidden = cb.IsChecked ?? false;
                else if (cb == EnableFrequencySmoothingCheckBox) s.EnableFrequencySmoothing = cb.IsChecked ?? false;
                else if (cb == MirrorCheckBox) { s.MirrorMode = cb.IsChecked ?? false; _mainWindow.UpdatePositionAndBars(); }
                else if (cb == SplitStereoCheckBox) { s.SplitStereo = cb.IsChecked ?? false; _mainWindow.UpdatePositionAndBars(); }
                else if (cb == SmoothingCheckBox) s.InterBarSmoothing = cb.IsChecked ?? false;
                _mainWindow.UpdateGradientCache(); UpdateDynamicAccent();
            }
            DebounceSave();
        }

        private void PeakShape_Click(object sender, RoutedEventArgs e) {
            if (_isUpdating || _mainWindow == null) return;
            if (sender is WButton btn) {
                string shape = "Rectangle";
                if (btn == BtnPeakRect) shape = "Rectangle"; else if (btn == BtnPeakCircle) shape = "Circle"; else if (btn == BtnPeakTriangle) shape = "Triangle"; else if (btn == BtnPeakPentagon) shape = "Pentagon"; else if (btn == BtnPeakHexagon) shape = "Hexagon"; else if (btn == BtnPeakHeptagon) shape = "Heptagon"; else if (btn == BtnPeakStar) shape = "Star";
                _mainWindow.Settings.PeakShape = shape; HighlightPeakShape(shape); DebounceSave();
            }
        }

        private void HighlightPeakShape(string shape) {
            var acc = (WBrush)this.FindResource("AccentBrush"); var surf = (WBrush)this.FindResource("CardBrush"); var bord = (WBrush)this.FindResource("BorderBrush");
            Highlight(BtnPeakRect, shape == "Rectangle", acc, surf, bord); Highlight(BtnPeakCircle, shape == "Circle", acc, surf, bord); Highlight(BtnPeakTriangle, shape == "Triangle", acc, surf, bord);
            Highlight(BtnPeakPentagon, shape == "Pentagon", acc, surf, bord); Highlight(BtnPeakHexagon, shape == "Hexagon", acc, surf, bord); Highlight(BtnPeakHeptagon, shape == "Heptagon", acc, surf, bord); Highlight(BtnPeakStar, shape == "Star", acc, surf, bord);
        }

        private void HighlightAlignment(string alignment)
        {
            AlignLeftRadio.IsChecked = alignment == "Left";
            AlignCenterRadio.IsChecked = alignment == "Center";
            AlignRightRadio.IsChecked = alignment == "Right";
            
            // If alignment is Custom, none of the radios will be checked
            // This is handled automatically by WPF RadioButton Grouping
        }

        private void AlignmentRadio_Click(object sender, RoutedEventArgs e) { if (_isUpdating || _mainWindow == null) return; if (sender is WRadioButton rb) { _mainWindow.Settings.Alignment = rb.Content.ToString() ?? "Center"; _mainWindow.UpdatePositionAndBars(); HighlightAlignment(_mainWindow.Settings.Alignment); DebounceSave(); } }

        private void UpdateButtonHighlights() {
            var s = _mainWindow.Settings; var acc = (WBrush)this.FindResource("AccentBrush"); var surf = (WBrush)this.FindResource("CardBrush"); var bord = (WBrush)this.FindResource("BorderBrush");
            Highlight(BtnStylePeaks, s.VisualStyle == "PeaksOnly", acc, surf, bord); Highlight(BtnStyleStardust, s.VisualStyle == "Stardust", acc, surf, bord);
            Highlight(BtnStyleLasers, s.VisualStyle == "Lasers", acc, surf, bord); Highlight(BtnStyleLaserDouble, s.VisualStyle == "LaserDouble", acc, surf, bord); Highlight(BtnStyleLaserPulse, s.VisualStyle == "LaserPulse", acc, surf, bord); Highlight(BtnStyleLaserScan, s.VisualStyle == "LaserScan", acc, surf, bord);
            Highlight(BtnStyleNebula, s.VisualStyle == "Nebula", acc, surf, bord); 
            Highlight(BtnStylePeakMeter, s.VisualStyle == "PeakMeter", acc, surf, bord); Highlight(BtnStyleNeonSpectrum, s.VisualStyle == "NeonSpectrum", acc, surf, bord); Highlight(BtnStyleRibbonVU, s.VisualStyle == "RibbonVU", acc, surf, bord); Highlight(BtnStyleRibbonFire, s.VisualStyle == "RibbonFire", acc, surf, bord); Highlight(BtnStyleRibbonIce, s.VisualStyle == "RibbonIce", acc, surf, bord); Highlight(BtnStyleGhostRibbon, s.VisualStyle == "GhostRibbon", acc, surf, bord); Highlight(BtnStyleLaserOsc, s.VisualStyle == "LaserOsc", acc, surf, bord); Highlight(BtnStyleLaserGrid, s.VisualStyle == "LaserGrid", acc, surf, bord);
        }

        private void Highlight(WButton b, bool act, WBrush a, WBrush s, WBrush bord) { 
            if (b == null) return; var highlightBrush = act ? new SolidColorBrush(WColor.FromArgb(60, ((SolidColorBrush)a).Color.R, ((SolidColorBrush)a).Color.G, ((SolidColorBrush)a).Color.B)) : s;
            b.BorderBrush = act ? a : bord; b.Background = highlightBrush;
            if (act) b.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 15, Color = ((SolidColorBrush)a).Color, ShadowDepth = 0, Opacity = 0.4 }; else b.Effect = null;
        }

        private void SmoothnessSlider_Changed(object sender, MouseButtonEventArgs e) { if (_mainWindow == null || _isUpdating) return; _mainWindow.Settings.Smoothness = (float)SmoothnessSlider.Value; DebounceSave(); }
        private void ResetDefaults_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ModernDialog(this, "Reset all settings to default?");
            dialog.ShowDialog();
            if (dialog.Result)
            {
                _mainWindow.Settings.ResetToDefaults();
                LoadSettingsIntoUI();
                _mainWindow.ApplyWindowLock();
                _mainWindow.ApplyGpuSettings();
                _mainWindow.UpdatePositionAndBars();
                _mainWindow.UpdateGradientCache();
                _mainWindow.StartAudioCapture(null);
                PopulateHardwareLists();
                DebounceSave();
            }
        }
        private void ExitApp_Click(object s, RoutedEventArgs e) => WApplication.Current.Shutdown();

        private void TitleBarClose_Click(object s, RoutedEventArgs e)
        {
            var dialog = new ModernDialog(this, "Want to Fully Exit the App?");
            dialog.ShowDialog();
            if (dialog.Result)
            {
                WApplication.Current.Shutdown();
            }
        }

        private void Hyperlink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
                e.Handled = true;
            }
            catch (Exception ex) { Logger.LogError("Social Link Navigation Error", ex); }
        }

        private void Facebook_MouseDown(object sender, MouseButtonEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("https://www.facebook.com/MobileGeniusjls") { UseShellExecute = true }); }
            catch (Exception ex) { Logger.LogError("Facebook Navigation Error", ex); }
        }

        private void Telegram_MouseDown(object sender, MouseButtonEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo("https://t.me/Genius_07") { UseShellExecute = true }); }
            catch (Exception ex) { Logger.LogError("Telegram Navigation Error", ex); }
        }

        private void Close_Click(object s, RoutedEventArgs e) => Hide();
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Hide(); }
        private void TitleBar_MouseLeftButtonDown(object s, MouseButtonEventArgs e) { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); }

        private async void PopulateHardwareLists() {
            var s = _mainWindow.Settings; var monitor = _mainWindow.ResourceWidget?.Monitor; bool disposeTemp = false;
            if (monitor == null) { monitor = new ResourceMonitorService(1.0, s); disposeTemp = true; }
            try {
                GpuSelectionComboBox.Items.Clear(); GpuSelectionComboBox.Items.Add("Automatic (All Active Engines)");
                NetworkSelectionComboBox.Items.Clear(); NetworkSelectionComboBox.Items.Add("Automatic (All Interfaces)");

                // Offload WMI and counter queries to background thread
                var gpus = await Task.Run(() => monitor.GetDetailedGpuInfo());
                var networks = await Task.Run(() => monitor.GetNetworkInstances());

                foreach (var gpu in gpus) GpuSelectionComboBox.Items.Add(new ComboBoxItem { Content = gpu.Name, Tag = gpu.Luid });
                foreach (var net in networks) NetworkSelectionComboBox.Items.Add(net);

                if (s.GpuSelectionMode == "Automatic") GpuSelectionComboBox.SelectedIndex = 0;
                else { int found = -1; for (int i = 0; i < GpuSelectionComboBox.Items.Count; i++) if (GpuSelectionComboBox.Items[i] is ComboBoxItem cbi && cbi.Tag?.ToString() == s.SelectedGpuInstance) found = i; GpuSelectionComboBox.SelectedIndex = found != -1 ? found : 0; }
                if (s.NetworkSelectionMode == "Automatic") NetworkSelectionComboBox.SelectedIndex = 0;
                else { int found = -1; for (int i = 0; i < NetworkSelectionComboBox.Items.Count; i++) if (NetworkSelectionComboBox.Items[i]?.ToString() == s.SelectedNetworkInstance) found = i; NetworkSelectionComboBox.SelectedIndex = found != -1 ? found : 0; }
            } finally { if (disposeTemp) monitor.Stop(); }
        }

        private void HardwareSelectionChanged(object sender, SelectionChangedEventArgs e) {
            if (_isUpdating) return; var s = _mainWindow.Settings;
            if (sender == GpuSelectionComboBox) { if (GpuSelectionComboBox.SelectedIndex <= 0) { s.GpuSelectionMode = "Automatic"; s.SelectedGpuInstance = null; } else if (GpuSelectionComboBox.SelectedItem is ComboBoxItem cbi) { s.GpuSelectionMode = "Custom"; s.SelectedGpuInstance = cbi.Tag?.ToString(); } }
            else if (sender == NetworkSelectionComboBox) { if (NetworkSelectionComboBox.SelectedIndex <= 0) { s.NetworkSelectionMode = "Automatic"; s.SelectedNetworkInstance = null; } else { s.NetworkSelectionMode = "Custom"; s.SelectedNetworkInstance = NetworkSelectionComboBox.SelectedItem?.ToString(); } }
            _mainWindow.ResourceWidget?.RefreshHardware(); DebounceSave();
        }

        private void ResourceWidgetToggle_Click(object sender, RoutedEventArgs e) { if (_mainWindow == null || _isUpdating) return; _mainWindow.Settings.ShowSystemResources = ShowSystemResourcesCheckBox.IsChecked ?? false; _mainWindow.UpdateResourceWidgetState(); DebounceSave(); }
        private void WidgetSettingsChanged(object sender, RoutedEventArgs e) { 
            if (_mainWindow == null || _isUpdating) return; 
            var s = _mainWindow.Settings; 
            s.WidgetRefreshInterval = WidgetIntervalSlider.Value; 
            
            if (sender == LockCheckBox)
            {
                s.WidgetIsLocked = LockCheckBox.IsChecked ?? false;
                s.IsLocked = s.WidgetIsLocked; // Global Lock Logic
                _mainWindow.ApplyWindowLock();
            }
            else
            {
                s.WidgetIsLocked = (LockCheckBox?.IsChecked ?? s.WidgetIsLocked);
            }

            s.WidgetOpacity = WidgetOpacitySlider.Value; 
            _mainWindow.UpdateResourceWidgetState(); 
            if (_mainWindow.ResourceWidget != null) _mainWindow.ResourceWidget.ApplyWindowLock();
            DebounceSave(); 
        }
        private void MetricNameChanged(object sender, RoutedEventArgs e) { if (_isUpdating || _mainWindow == null) return; var s = _mainWindow.Settings; s.CpuDisplayName = CpuNameBox.Text; s.GpuDisplayName = GpuNameBox.Text; s.RamDisplayName = RamNameBox.Text; s.DiskDisplayName = DiskNameBox.Text; _mainWindow.ResourceWidget?.UpdateSettings(); DebounceSave(); }
        private void MetricNameBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e) { if (e.Key == Key.Enter) { Keyboard.ClearFocus(); MetricNameChanged(sender, e); } }

        private void WidgetUiSettingsChanged(object sender, RoutedEventArgs e) {
            if (_mainWindow == null || _isUpdating) return; var s = _mainWindow.Settings;
            s.WidgetFontFamily = WidgetFontComboBox.SelectedItem?.ToString() ?? "Consolas";
            s.WidgetLabelFontSize = WidgetLabelSizeSlider.Value; s.WidgetLabelIsBold = LabelBoldCheckBox.IsChecked ?? false; s.WidgetLabelIsItalic = LabelItalicCheckBox.IsChecked ?? false;
            s.WidgetValueFontSize = WidgetValueSizeSlider.Value; s.WidgetValueIsBold = ValueBoldCheckBox.IsChecked ?? false; s.WidgetValueIsItalic = ValueItalicCheckBox.IsChecked ?? false;
            s.ShowCpu = ShowCpuCheckBox.IsChecked ?? false; s.ShowGpu = ShowGpuCheckBox.IsChecked ?? false; s.ShowRam = ShowRamCheckBox.IsChecked ?? false; s.ShowDisk = ShowDiskCheckBox.IsChecked ?? false; s.ShowUp = ShowUpCheckBox.IsChecked ?? false; s.ShowDl = ShowDlCheckBox.IsChecked ?? false;
            s.EnableSparklines = EnableSparklinesCheckBox.IsChecked ?? false; 
            s.EnableAdaptiveSparklines = EnableAdaptiveSparklinesCheckBox.IsChecked ?? false;
            s.EnableSmoothValueInterpolation = EnableSmoothInterpolationCheckBox.IsChecked ?? false; 
            s.EnableCriticalColorGrading = EnableCriticalColorCheckBox.IsChecked ?? false; s.CriticalThreshold = (float)CriticalThresholdSlider.Value;
            if (WidgetBgColorBox.Background is SolidColorBrush bscb) s.WidgetBackgroundColor = $"#{bscb.Color.R:X2}{bscb.Color.G:X2}{bscb.Color.B:X2}";
            if (WidgetBgColorAltBox.Background is SolidColorBrush bascb) s.WidgetBackgroundColorAlt = $"#{bascb.Color.R:X2}{bascb.Color.G:X2}{bascb.Color.B:X2}";
            s.WidgetBackgroundOpacity = (float)WidgetBackgroundOpacitySlider.Value;
            if (WidgetGlowColorBox.Background is SolidColorBrush scb) s.WidgetGlowColor = $"#{scb.Color.R:X2}{scb.Color.G:X2}{scb.Color.B:X2}";
            s.WidgetGlowOpacity = (float)WidgetGlowIntensitySlider.Value; s.WidgetGlowBlur = (float)WidgetGlowBlurSlider.Value; s.WidgetSparklineOpacity = (float)SparklineIntensitySlider.Value;
            _mainWindow.UpdateResourceWidgetState(); DebounceSave();
        }

        private void WidgetColorBox_MouseDown(object sender, MouseButtonEventArgs e) {
            if (sender is Border border) { using (var dialog = new System.Windows.Forms.ColorDialog()) { if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) {
                string hex = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}"; UpdateWidgetColorBox(border, hex); var s = _mainWindow.Settings;
                if (border == WidgetBgColorBox) s.WidgetBackgroundColor = hex;
                else if (border == WidgetBgColorAltBox) s.WidgetBackgroundColorAlt = hex;
                else if (border == WidgetGlowColorBox) s.WidgetGlowColor = hex; 
                else if (border == CpuLabelColorBox) s.CpuLabelColor = hex; 
                else if (border == CpuValueColorBox) s.CpuValueColor = hex; 
                else if (border == GpuLabelColorBox) s.GpuLabelColor = hex; 
                else if (border == GpuValueColorBox) s.GpuValueColor = hex; 
                else if (border == RamLabelColorBox) s.RamLabelColor = hex; 
                else if (border == RamValueColorBox) s.RamValueColor = hex; 
                else if (border == DiskLabelColorBox) s.DiskLabelColor = hex; 
                else if (border == DiskValueColorBox) s.DiskValueColor = hex; 
                else if (border == UpLabelColorBox) s.UpLabelColor = hex; 
                else if (border == UpValueColorBox) s.UpValueColor = hex; 
                else if (border == DlLabelColorBox) s.DlLabelColor = hex; 
                else if (border == DlValueColorBox) s.DlValueColor = hex; 
                else if (border == SparklineColorBox) s.WidgetSparklineColor = hex;
                _mainWindow.UpdateResourceWidgetState(); DebounceSave();
            } } }
        }

        private void UpdateWidgetColorBox(Border border, string hex) { try { border.Background = new SolidColorBrush((WColor)WColorConverter.ConvertFromString(hex)); } catch { border.Background = WBrushes.Transparent; } }
    }
}
