using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace TaskBarOverlayToys
{
    public partial class SecondaryOverlayWindow : Window
    {
        private readonly MainWindow _primary;
        private readonly VisualizerControl _visualizerControl;
        private readonly WindowManagementService _windowManager;
        public readonly IntPtr TargetTaskbar;

        public SecondaryOverlayWindow(MainWindow primary, IntPtr targetTaskbar)
        {
            InitializeComponent();
            _primary = primary;
            TargetTaskbar = targetTaskbar;
            _windowManager = new WindowManagementService(this);

            _visualizerControl = new VisualizerControl(primary);
            _visualizerControl.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                BlurRadius = 20, ShadowDepth = 0, Opacity = 0.6, Color = primary.GetAccentColor()
            };
            VisualizerContainer.Content = _visualizerControl;

            this.Loaded += (s, e) => {
                ApplyWindowLock();
                _windowManager.ApplyGpuSettings(primary.Settings.UseGpuAcceleration);
                UpdatePosition();
                CompositionTarget.Rendering += OnRendering;
            };

            this.MouseLeftButtonDown += (s, e) => { if (!primary.Settings.IsLocked) this.DragMove(); };
            this.Closing += (s, e) => {
                CompositionTarget.Rendering -= OnRendering;
            };
        }

        public void ApplyWindowLock()
        {
            _windowManager.ApplyWindowLock(_primary.Settings.IsLocked);
            if (_primary.Settings.IsLocked)
            {
                this.Background = new SolidColorBrush(Color.FromArgb(2, 0, 0, 0));
                UpdatePosition();
                EditModeOverlay.Visibility = Visibility.Collapsed;
            }
            else 
            {
                this.Background = new SolidColorBrush(Color.FromArgb(40, 0, 229, 255));
                EditModeOverlay.Visibility = Visibility.Visible;
            }
        }

        private bool _isShellVisible = true;
        private DateTime _lastShellCheckTime = DateTime.MinValue;

        private void OnRendering(object? sender, EventArgs e)
        {
            // Visibility Fail-safe Check
            if ((DateTime.Now - _lastShellCheckTime).TotalMilliseconds > 250)
            {
                _lastShellCheckTime = DateTime.Now;
                _isShellVisible = _windowManager.CheckShellVisibility(_primary.Settings);
            }

            if (!_isShellVisible || _primary.Settings.EnableVisualizer == false)
            {
                this.Opacity = 0;
            }
            else if (_primary.Opacity <= 0) 
            {
                this.Opacity = 0;
            }
            else 
            {
                this.Opacity = _primary.Opacity;
            }

            if (this.Opacity > 0)
            {
                _visualizerControl.InvalidateVisual();
                if (_visualizerControl.Effect is System.Windows.Media.Effects.DropShadowEffect glow &&
                    _primary.VisualizerContainerProxy.Content is VisualizerControl primaryControl &&
                    primaryControl.Effect is System.Windows.Media.Effects.DropShadowEffect primaryGlow)
                {
                    glow.Opacity = primaryGlow.Opacity;
                    glow.Color = _primary.GetAccentColor();
                }
            }
        }

        public void UpdatePosition()
        {
            _windowManager.PositionOnTaskbar(_primary.Settings, TargetTaskbar);
            _windowManager.EnsureTopmost();
        }

        public void UpdateVisuals()
        {
            _visualizerControl.UpdateVisuals();
            if (_visualizerControl.Effect is System.Windows.Media.Effects.DropShadowEffect glow) glow.Color = _primary.GetAccentColor();
        }
    }
}
