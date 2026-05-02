using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace TaskBarOverlayToys
{
    [VisualizerStyle("RibbonVU")]
    public class RibbonVURenderer : IVisualizerRenderer
    {
        private LinearGradientBrush? _lGrad;
        private LinearGradientBrush? _rGrad;
        private Color _lastCl, _lastCr;
        private string? _lastAlignment;

        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double barH = h / 2.0;
            double multiplier = s.Sensitivity / 400.0;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double xL = (s.Alignment == "Right") ? (p.ActualWidth - lW) : 0;
            double xR = (s.Alignment == "Right") ? (p.ActualWidth - rW) : 0;
            
            Brush lb = helper.GetBrush(0, s.ChannelBarCount * 2);
            Brush rb = helper.GetBrush(s.ChannelBarCount * 2 - 1, s.ChannelBarCount * 2);
            Color cl = lb is SolidColorBrush scbl ? scbl.Color : Colors.Cyan;
            Color cr = rb is SolidColorBrush scbr ? scbr.Color : Colors.Magenta;

            if (_lGrad == null || _rGrad == null || cl != _lastCl || cr != _lastCr || s.Alignment != _lastAlignment)
            {
                _lastCl = cl; _lastCr = cr; _lastAlignment = s.Alignment;
                bool isRight = s.Alignment == "Right";
                
                _lGrad = new LinearGradientBrush { StartPoint = new Point(isRight ? 1 : 0, 0.5), EndPoint = new Point(isRight ? 0 : 1, 0.5) };
                _lGrad.GradientStops.Add(new GradientStop(cl, 0.0));
                _lGrad.GradientStops.Add(new GradientStop(Color.FromArgb(180, cl.R, cl.G, cl.B), 0.5));
                _lGrad.GradientStops.Add(new GradientStop(Color.FromArgb(0, cl.R, cl.G, cl.B), 1.0));
                _lGrad.Freeze();

                _rGrad = new LinearGradientBrush { StartPoint = new Point(isRight ? 1 : 0, 0.5), EndPoint = new Point(isRight ? 0 : 1, 0.5) };
                _rGrad.GradientStops.Add(new GradientStop(cr, 0.0));
                _rGrad.GradientStops.Add(new GradientStop(Color.FromArgb(180, cr.R, cr.G, cr.B), 0.5));
                _rGrad.GradientStops.Add(new GradientStop(Color.FromArgb(0, cr.R, cr.G, cr.B), 1.0));
                _rGrad.Freeze();
            }

            p.Dc.DrawRectangle(_lGrad, null, new Rect(xL, 2, lW, barH - 4));
            p.Dc.DrawRectangle(_rGrad, null, new Rect(xR, barH + 2, rW, barH - 4));
        }
    }

    [VisualizerStyle("RibbonFire")]
    public class RibbonFireRenderer : IVisualizerRenderer
    {
        private LinearGradientBrush? _fireBrush;
        private string? _lastAlignment;

        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double barH = h / 2.0;
            double multiplier = s.Sensitivity / 400.0;
            double energy = p.SmoothedEnergy;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double xL = (s.Alignment == "Right") ? (p.ActualWidth - lW) : 0;
            double xR = (s.Alignment == "Right") ? (p.ActualWidth - rW) : 0;

            if (_fireBrush == null || s.Alignment != _lastAlignment)
            {
                _lastAlignment = s.Alignment;
                bool isRight = s.Alignment == "Right";
                _fireBrush = new LinearGradientBrush { StartPoint = new Point(isRight ? 1 : 0, 0.5), EndPoint = new Point(isRight ? 0 : 1, 0.5) };
                _fireBrush.GradientStops.Add(new GradientStop(Color.FromRgb(120, 0, 0), 0.0));
                _fireBrush.GradientStops.Add(new GradientStop(Color.FromRgb(255, 69, 0), 0.7));
                _fireBrush.GradientStops.Add(new GradientStop(Colors.Yellow, 1.0));
                _fireBrush.Freeze();
            }

            p.Dc.DrawRectangle(_fireBrush, null, new Rect(xL, 4, lW, barH - 8));
            p.Dc.DrawRectangle(_fireBrush, null, new Rect(xR, barH + 4, rW, barH - 8));
            
            if (energy > 0.3)
            {
                var flareBrush = new SolidColorBrush(Colors.White);
                flareBrush.Opacity = energy * 0.4; flareBrush.Freeze();
                double flareL = lW * 0.2; double flareR = rW * 0.2;
                double fxL = (s.Alignment == "Right") ? (p.ActualWidth - lW) : (lW - flareL);
                double fxR = (s.Alignment == "Right") ? (p.ActualWidth - rW) : (rW - flareR);
                p.Dc.DrawRectangle(flareBrush, null, new Rect(fxL, 4, flareL, barH - 8));
                p.Dc.DrawRectangle(flareBrush, null, new Rect(fxR, barH + 4, flareR, barH - 8));
            }
        }
    }

    [VisualizerStyle("RibbonIce")]
    public class RibbonIceRenderer : IVisualizerRenderer
    {
        private LinearGradientBrush? _iceBrush;
        private string? _lastAlignment;

        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double barH = h / 2.0;
            double multiplier = s.Sensitivity / 400.0;
            double energy = p.SmoothedEnergy;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double xL = (s.Alignment == "Right") ? (p.ActualWidth - lW) : 0;
            double xR = (s.Alignment == "Right") ? (p.ActualWidth - rW) : 0;

            if (_iceBrush == null || s.Alignment != _lastAlignment)
            {
                _lastAlignment = s.Alignment;
                bool isRight = s.Alignment == "Right";
                _iceBrush = new LinearGradientBrush { StartPoint = new Point(isRight ? 1 : 0, 0.5), EndPoint = new Point(isRight ? 0 : 1, 0.5) };
                _iceBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 40, 150), 0.0));
                _iceBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 200, 255), 0.6));
                _iceBrush.GradientStops.Add(new GradientStop(Colors.White, 1.0));
                _iceBrush.Freeze();
            }

            p.Dc.DrawRectangle(_iceBrush, null, new Rect(xL, 4, lW, barH - 8));
            p.Dc.DrawRectangle(_iceBrush, null, new Rect(xR, barH + 4, rW, barH - 8));
            
            if (energy > 0.4)
            {
                var glimmer = new SolidColorBrush(Colors.AliceBlue);
                glimmer.Opacity = 0.5; glimmer.Freeze();
                Random rnd = Random.Shared;
                for(int i=0; i<5; i++) {
                    double gx = xL + rnd.NextDouble() * lW;
                    p.Dc.DrawRectangle(glimmer, null, new Rect(gx, 4 + rnd.Next(0, (int)barH-12), 2, 2));
                }
            }
        }
    }

    [VisualizerStyle("GhostRibbon")]
    public class GhostRibbonRenderer : IVisualizerRenderer
    {
        private double _auraLW, _auraRW, _bodyLW, _bodyRW;
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double barH = h / 2.0;
            double multiplier = s.Sensitivity / 400.0;
            double targetLW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double targetRW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            _bodyLW += (targetLW - _bodyLW) * 0.2;
            _bodyRW += (targetRW - _bodyRW) * 0.2;
            _auraLW += (_bodyLW - _auraLW) * 0.1;
            _auraRW += (_bodyRW - _auraRW) * 0.1;
            Brush brushL = helper.GetBrush(0, s.ChannelBarCount * 2);
            Brush brushR = helper.GetBrush(s.ChannelBarCount * 2 - 1, s.ChannelBarCount * 2);
            double baseHeight = barH - 10;
            double centerY1 = 2 + (barH - 4) / 2.0;
            double centerY2 = barH + 2 + (barH - 4) / 2.0;
            DrawRibbonLayer(p.Dc, _auraLW, centerY1, baseHeight * 1.5, 0.2, brushL, s.Alignment, p.ActualWidth);
            DrawRibbonLayer(p.Dc, _auraRW, centerY2, baseHeight * 1.5, 0.2, brushR, s.Alignment, p.ActualWidth);
            DrawRibbonLayer(p.Dc, _bodyLW, centerY1, baseHeight * 1.0, 0.5, brushL, s.Alignment, p.ActualWidth);
            DrawRibbonLayer(p.Dc, _bodyRW, centerY2, baseHeight * 1.0, 0.5, brushR, s.Alignment, p.ActualWidth);
            DrawRibbonLayer(p.Dc, targetLW, centerY1, baseHeight * 0.3, 1.0, brushL, s.Alignment, p.ActualWidth);
            DrawRibbonLayer(p.Dc, targetRW, centerY2, baseHeight * 0.3, 1.0, brushR, s.Alignment, p.ActualWidth);
        }
        private void DrawRibbonLayer(DrawingContext dc, double width, double centerY, double height, double opacity, Brush brush, string alignment, double actualWidth)
        {
            double x = (alignment == "Right") ? (actualWidth - width) : 0;
            dc.PushOpacity(opacity);
            dc.DrawRectangle(brush, null, new Rect(x, centerY - height / 2.0, width, height));
            dc.Pop();
        }
    }
}
