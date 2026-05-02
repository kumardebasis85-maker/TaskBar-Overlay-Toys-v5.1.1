using System.Windows;
using System.Windows.Media;
using System.Reflection;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using ColorConverter = System.Windows.Media.ColorConverter;

namespace TaskBarOverlayToys
{
    public interface IVisualizerDataProvider
    {
        AppSettings Settings { get; }
        double[] CurrentHeights { get; }
        double[] PeakHeights { get; }
        double SmoothedEnergy { get; }
        double NormVolL { get; }
        double NormVolR { get; }
        PeakState HorizPeakStateL { get; }
        PeakState HorizPeakStateR { get; }
        PeakState[] PeakStates { get; }
        Color GetGlowColor();
        double ActualWidth { get; }
        double ActualHeight { get; }
    }

    public class VisualizerControl : FrameworkElement, IRendererHelper
    {
        private readonly IVisualizerDataProvider _parent;
        private LinearGradientBrush? _gradBrush;
        private LinearGradientBrush? _obsBrush;
        private LinearGradientBrush? _obsBrushFlipped;
        private readonly Dictionary<string, StreamGeometry> _geometryCache = new();
        private readonly Dictionary<string, IVisualizerRenderer> _renderers = new();
        private readonly Dictionary<string, SolidColorBrush> _accentBrushCache = new();
        
        private IVisualizerRenderer? _activeRenderer;
        private string? _currentStyle;

        public VisualizerControl(MainWindow parent) 
        { 
            _parent = parent; 
            InitializeRenderers(); 
            UpdateVisuals(); 
        }

        private void InitializeRenderers()
        {
            try
            {
                var types = Assembly.GetExecutingAssembly().GetTypes();
                foreach (var type in types)
                {
                    if (typeof(IVisualizerRenderer).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                    {
                        var attrs = type.GetCustomAttributes<VisualizerStyleAttribute>();
                        if (attrs != null && attrs.Any())
                        {
                            var renderer = (IVisualizerRenderer)Activator.CreateInstance(type)!;
                            foreach (var attr in attrs)
                            {
                                _renderers[attr.Name] = renderer;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.LogError("Failed to initialize renderers via reflection", ex);
                _renderers["PeakMeter"] = new PeakMeterRenderer();
                _renderers["Lasers"] = new BarsRenderer();
            }
        }

        public void UpdateVisuals() 
        { 
            this.Effect = null; _gradBrush = null; _obsBrush = null; _obsBrushFlipped = null; 
            _accentBrushCache.Clear(); 
            _currentStyle = _parent.Settings.VisualStyle;
            if (!_renderers.TryGetValue(_currentStyle, out _activeRenderer))
                _activeRenderer = _renderers["PeakMeter"];
            InvalidateVisual(); 
        }

        protected override void OnRender(DrawingContext dc)
        {
            var s = _parent.Settings;
            if (this.ActualHeight <= 0) return;

            int count = s.ChannelBarCount * 2;
            if (count <= 0) return;

            if (_parent.CurrentHeights.Length < count) return;

            var p = new RenderParameters {
                Dc = dc, Settings = s, CurrentHeights = _parent.CurrentHeights, PeakHeights = _parent.PeakHeights,
                SmoothedEnergy = _parent.SmoothedEnergy, ActualWidth = this.ActualWidth,
                ActualHeight = this.ActualHeight, NormVolL = _parent.NormVolL, NormVolR = _parent.NormVolR,
                HorizPeakStateL = _parent.HorizPeakStateL, HorizPeakStateR = _parent.HorizPeakStateR, PeakStates = _parent.PeakStates
            };

            _activeRenderer?.Render(p, this);
        }

        private LinearGradientBrush? _spectralBrush;
        private string? _lastSpectralStyle;
        private Color _lastC1, _lastC2;
        private float _lastSpectralOpacity;

        public Brush GetBrush(int index, int total)
        {
            var s = _parent.Settings;

            string[] spectralStyles = { "PeaksOnly", "Stardust", "Nebula", "Lasers", "LaserDouble", "LaserPulse", "LaserScan" };
            if (spectralStyles.Contains(s.VisualStyle))
            {
                try
                {
                    var c1 = (Color)ColorConverter.ConvertFromString(s.LaserPulseColorStart);
                    var c2 = (Color)ColorConverter.ConvertFromString(s.LaserPulseColorEnd);

                    if (_spectralBrush == null || _lastSpectralStyle != s.VisualStyle || _lastC1 != c1 || _lastC2 != c2 || _lastSpectralOpacity != s.LaserPulseOpacity)
                    {
                        _spectralBrush = new LinearGradientBrush { StartPoint = new Point(0, 1), EndPoint = new Point(0, 0) };
                        _spectralBrush.GradientStops.Add(new GradientStop(c1, 0));
                        _spectralBrush.GradientStops.Add(new GradientStop(c2, 1));
                        _spectralBrush.Opacity = s.LaserPulseOpacity;
                        _spectralBrush.Freeze();
                        _lastSpectralStyle = s.VisualStyle; _lastC1 = c1; _lastC2 = c2; _lastSpectralOpacity = s.LaserPulseOpacity;
                    }
                    return _spectralBrush;
                }
                catch 
                { 
                    return System.Windows.Media.Brushes.Cyan; // Fallback
                }
            }

            if (s.UseGradients)
            {
                if (_gradBrush == null)
                {
                    _gradBrush = new LinearGradientBrush { StartPoint = new Point(0, 1), EndPoint = new Point(0, 0) };
                    if (s.CustomGradientStops != null && s.CustomGradientStops.Count > 0)
                    {
                        foreach (var stop in s.CustomGradientStops.OrderBy(x => x.Offset))
                        {
                            try { _gradBrush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stop.Color), stop.Offset)); }
                            catch { _gradBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.White, stop.Offset)); }
                        }
                    }
                    else
                    {
                        _gradBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.Lime, 0));
                        _gradBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.Yellow, 0.6));
                        _gradBrush.GradientStops.Add(new GradientStop(System.Windows.Media.Colors.Red, 1));
                    }
                    _gradBrush.Freeze();
                }

                return _gradBrush;
            }

            Color accent = _parent.GetGlowColor();
            string key = accent.ToString();
            if (!_accentBrushCache.TryGetValue(key, out var tBrush))
            {
                tBrush = new SolidColorBrush(accent);
                tBrush.Freeze();
                _accentBrushCache[key] = tBrush;
            }
            return tBrush;
        }

        private readonly Dictionary<int, SolidColorBrush> _flashBrushCache = new();
        private readonly Dictionary<string, LinearGradientBrush> _tailBrushCache = new();

        public void DrawPeak(DrawingContext dc, int i, double x, double w, double h, Brush brush, bool isAbyss)
        {
            var s = _parent.Settings;
            if (i < 0 || i >= _parent.PeakStates.Length) return;
            var peak = _parent.PeakStates[i];
            double peakY = isAbyss ? (h / 2.0) - (peak.Current / 2.0) - 1 : h - peak.Current - 2;
            if (s.SplitStereo && !isAbyss) peakY = (i >= s.ChannelBarCount) ? (h / 2.0) + (peak.Current / 2.0) : (h / 2.0) - (peak.Current / 2.0) - 2;
            
            Brush peakBrush = brush;
            if (s.PeakImpactFlash && peak.FlashOpacity > 0)
            {
                byte alpha = (byte)(255 * peak.FlashOpacity);
                if (!_flashBrushCache.TryGetValue(alpha, out var fBrush))
                {
                    fBrush = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255));
                    fBrush.Freeze();
                    _flashBrushCache[alpha] = fBrush;
                }
                peakBrush = fBrush;
            }

            double size = (w / 2) * s.PeakShapeSize;
            double trailW = size * 2.0; double trailX = (x + w / 2) - (trailW / 2.0);

            if (s.PeakTailLength > 0 && peak.Velocity > 0.1)
            {
                double tailH = peak.Velocity * 8.0 * s.PeakTailLength; 
                Rect tailRect; 
                bool isUp = (s.SplitStereo && i < s.ChannelBarCount);
                if (isUp) tailRect = new Rect(trailX, peakY + size, trailW, tailH);
                else tailRect = new Rect(trailX, peakY - tailH, trailW, tailH);
                
                Color c = (brush is SolidColorBrush scb) ? scb.Color : (brush is GradientBrush gb && gb.GradientStops.Count > 0 ? gb.GradientStops[0].Color : System.Windows.Media.Colors.White);
                string tailKey = $"{c}_{s.PeakTailOpacity}_{isUp}";
                
                if (!_tailBrushCache.TryGetValue(tailKey, out var tailBrush))
                {
                    tailBrush = new LinearGradientBrush();
                    tailBrush.StartPoint = isUp ? new Point(0, 0) : new Point(0, 1);
                    tailBrush.EndPoint = isUp ? new Point(0, 1) : new Point(0, 0);
                    tailBrush.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * s.PeakTailOpacity), c.R, c.G, c.B), 0));
                    tailBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1.0));
                    tailBrush.Freeze();
                    _tailBrushCache[tailKey] = tailBrush;
                }
                dc.DrawRectangle(tailBrush, null, tailRect);
            }
            // ... (switch remains the same)

            switch (s.PeakShape)
            {
                case "Circle": dc.DrawEllipse(peakBrush, null, new Point(x + w / 2, peakY + 1), size, size); break;
                case "Triangle": DrawPolygon(dc, peakBrush, x + w / 2, peakY + 1, size, 3); break;
                case "Pentagon": DrawPolygon(dc, peakBrush, x + w / 2, peakY + 1, size, 5); break;
                case "Hexagon": DrawPolygon(dc, peakBrush, x + w / 2, peakY + 1, size, 6); break;
                case "Heptagon": DrawPolygon(dc, peakBrush, x + w / 2, peakY + 1, size, 7); break;
                case "Star": DrawStar(dc, peakBrush, x + w / 2, peakY + 1, size); break;
                default: dc.DrawRectangle(peakBrush, null, new Rect(trailX, peakY, trailW, Math.Max(1, 2.0 * s.PeakShapeSize))); break;
            }
        }

        public void DrawRoundedRect(StreamGeometryContext ctx, Rect rect, double radius)
        {
            if (radius <= 0) { ctx.BeginFigure(rect.TopLeft, true, true); ctx.LineTo(rect.TopRight, true, false); ctx.LineTo(rect.BottomRight, true, false); ctx.LineTo(rect.BottomLeft, true, false); }
            else
            {
                radius = Math.Min(radius, Math.Min(rect.Width / 2, rect.Height / 2));
                ctx.BeginFigure(new Point(rect.Left + radius, rect.Top), true, true); ctx.LineTo(new Point(rect.Right - radius, rect.Top), true, false);
                ctx.ArcTo(new Point(rect.Right, rect.Top + radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(rect.Right, rect.Bottom - radius), true, false); ctx.ArcTo(new Point(rect.Right - radius, rect.Bottom), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(rect.Left + radius, rect.Bottom), true, false); ctx.ArcTo(new Point(rect.Left, rect.Bottom - radius), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(rect.Left, rect.Top + radius), true, false); ctx.ArcTo(new Point(rect.Left + radius, rect.Top), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
        }

        public void EnsureObsBrush(out Brush? obs, out Brush? obsFlipped)
        {
            if (_obsBrush == null || _obsBrushFlipped == null)
            {
                var g = System.Windows.Media.Colors.Lime; var y = System.Windows.Media.Colors.Yellow; var r = Color.FromRgb(204, 51, 0);
                _obsBrush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; AddObsStops(_obsBrush, g, y, r); _obsBrush.Freeze();
                _obsBrushFlipped = new LinearGradientBrush { StartPoint = new Point(1, 0), EndPoint = new Point(0, 0) }; AddObsStops(_obsBrushFlipped, g, y, r); _obsBrushFlipped.Freeze();
            }
            obs = _obsBrush; obsFlipped = _obsBrushFlipped;
        }

        private void AddObsStops(LinearGradientBrush brush, Color g, Color y, Color r)
        {
            brush.GradientStops.Add(new GradientStop(g, 0.0)); brush.GradientStops.Add(new GradientStop(g, 0.199));
            brush.GradientStops.Add(new GradientStop(y, 0.20)); brush.GradientStops.Add(new GradientStop(y, 0.549));
            brush.GradientStops.Add(new GradientStop(r, 0.55)); brush.GradientStops.Add(new GradientStop(r, 1.0));
        }

        public void DrawPolygon(DrawingContext dc, Brush brush, double cx, double cy, double r, int sides)
        {
            string key = $"Poly_{sides}";
            if (!_geometryCache.TryGetValue(key, out var geom))
            {
                geom = new StreamGeometry();
                using (var ctx = geom.Open()) { ctx.BeginFigure(new Point(Math.Cos(0), Math.Sin(0)), true, true); for (int i = 1; i < sides; i++) { double angle = (i * 2.0 * Math.PI) / sides; ctx.LineTo(new Point(Math.Cos(angle), Math.Sin(angle)), true, false); } }
                geom.Freeze(); _geometryCache[key] = geom;
            }
            dc.PushTransform(new TranslateTransform(cx, cy)); dc.PushTransform(new ScaleTransform(r, r)); dc.DrawGeometry(brush, null, geom); dc.Pop(); dc.Pop();
        }

        public void DrawStar(DrawingContext dc, Brush brush, double cx, double cy, double r)
        {
            string key = "Star";
            if (!_geometryCache.TryGetValue(key, out var geom))
            {
                geom = new StreamGeometry();
                using (var ctx = geom.Open()) { double baseR = 1.0; double innerR = 0.4; ctx.BeginFigure(new Point(0, -baseR), true, true); for (int i = 1; i < 10; i++) { double angle = (i * Math.PI) / 5.0 - Math.PI / 2.0; double currR = (i % 2 == 0) ? baseR : innerR; ctx.LineTo(new Point(currR * Math.Cos(angle), currR * Math.Sin(angle)), true, false); } }
                geom.Freeze(); _geometryCache[key] = geom;
            }
            dc.PushTransform(new TranslateTransform(cx, cy)); dc.PushTransform(new ScaleTransform(r, r)); dc.DrawGeometry(brush, null, geom); dc.Pop(); dc.Pop();
        }
    }
}
