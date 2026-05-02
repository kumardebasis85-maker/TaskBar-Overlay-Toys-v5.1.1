using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace TaskBarOverlayToys
{
    public class PeakState
    {
        public double Current { get; set; }
        public float HoldCounter { get; set; }
        public float Velocity { get; set; }
        public float FlashOpacity { get; set; }
    }

    public struct RenderParameters
    {
        public DrawingContext Dc;
        public AppSettings Settings;
        public double[] CurrentHeights;
        public double[] PeakHeights;
        public double SmoothedEnergy;
        public double ActualWidth;
        public double ActualHeight;
        public double NormVolL;
        public double NormVolR;
        public PeakState HorizPeakStateL;
        public PeakState HorizPeakStateR;
        public PeakState[] PeakStates;
    }

    public interface IRendererHelper
    {
        Brush GetBrush(int index, int total);
        void DrawPeak(DrawingContext dc, int index, double x, double w, double h, Brush brush, bool isAbyss);
        void DrawRoundedRect(StreamGeometryContext ctx, Rect rect, double radius);
        void EnsureObsBrush(out Brush? obs, out Brush? obsFlipped);
        void DrawPolygon(DrawingContext dc, Brush brush, double cx, double cy, double r, int sides);
        void DrawStar(DrawingContext dc, Brush brush, double cx, double cy, double r);
    }

    public interface IVisualizerRenderer
    {
        void Render(RenderParameters p, IRendererHelper helper);
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class VisualizerStyleAttribute : Attribute
    {
        public string Name { get; }
        public VisualizerStyleAttribute(string name) => Name = name;
    }

    public abstract class BaseRenderer : IVisualizerRenderer
    {
        public abstract void Render(RenderParameters p, IRendererHelper helper);

        protected void DrawBarsInternal(RenderParameters p, IRendererHelper helper, bool isAbyss, double batchOpacity)
        {
            var s = p.Settings;
            int count = s.ChannelBarCount * 2;
            double w = s.BarWidth;
            double g = s.BarGap;
            double h = p.ActualHeight;

            var barsGeometry = new StreamGeometry();
            var lasersGeometry = new StreamGeometry();
            int safeCount = Math.Min(count, p.CurrentHeights.Length);

            using (var barsCtx = barsGeometry.Open())
            using (var lasersCtx = lasersGeometry.Open())
            {
                for (int i = 0; i < safeCount; i++)
                {
                    double barH = p.CurrentHeights[i];
                    double x = i * (w + g);
                    double drawY = h - barH;
                    double drawH = barH;

                    bool isRightChannel = i >= s.ChannelBarCount;
                    if (s.SplitStereo && !isAbyss)
                    {
                        drawH = barH / 2.0;
                        if (isRightChannel) drawY = h / 2.0;
                        else drawY = (h / 2.0) - drawH;
                    }

                    if (s.VisualStyle == "Bars" || s.VisualStyle == "Glitch" || s.VisualStyle == "Wireframe")
                    {
                        Rect rect = new Rect(x, drawY, w, drawH);
                        helper.DrawRoundedRect(barsCtx, rect, s.CornerRadius);
                    }
                    else if (s.VisualStyle == "Lasers" || s.VisualStyle == "LaserDouble" || s.VisualStyle == "LaserScan" || s.VisualStyle == "LaserPulse")
                    {
                        if (s.VisualStyle == "LaserDouble")
                        {
                            double cy = h / 2.0;
                            double halfH = barH / 2.0;
                            lasersCtx.BeginFigure(new Point(x + w / 2, cy - halfH), false, false);
                            lasersCtx.LineTo(new Point(x + w / 2, cy + halfH), true, true);
                        }
                        else if (s.VisualStyle == "LaserScan")
                        {
                            double angle = ((double)i / count - 0.5) * 0.8;
                            double endX = (x + w / 2) + Math.Sin(angle) * barH;
                            double endY = h - Math.Cos(angle) * barH;
                            lasersCtx.BeginFigure(new Point(x + w / 2, h), false, false);
                            lasersCtx.LineTo(new Point(endX, endY), true, true);
                        }
                        else if (s.VisualStyle == "LaserPulse")
                        {
                            lasersCtx.BeginFigure(new Point(x + w / 2, h), false, false);
                            lasersCtx.LineTo(new Point(x + w / 2, h - barH), true, true);
                        }
                        else
                        {
                            lasersCtx.BeginFigure(new Point(x + w / 2, drawY + drawH), false, false);
                            lasersCtx.LineTo(new Point(x + w / 2, drawY), true, true);
                        }
                    }
                    else if (s.VisualStyle == "Dots")
                    {
                        double radius = w / 2.0;
                        barsCtx.BeginFigure(new Point(x + w / 2 - radius, drawY), true, true);
                        barsCtx.ArcTo(new Point(x + w / 2 + radius, drawY), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
                        barsCtx.ArcTo(new Point(x + w / 2 - radius, drawY), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
                    }
                }
            }

            barsGeometry.Freeze();
            lasersGeometry.Freeze();

            var mainBrush = helper.GetBrush(count / 2, count);
            
            p.Dc.PushOpacity(batchOpacity);
            if (s.VisualStyle == "Bars" || s.VisualStyle == "Glitch" || s.VisualStyle == "Dots")
            {
                p.Dc.DrawGeometry(mainBrush, null, barsGeometry);
            }
            else if (s.VisualStyle == "Wireframe")
            {
                var wirePen = new Pen(mainBrush, 1); wirePen.Freeze();
                p.Dc.DrawGeometry(null, wirePen, barsGeometry);
            }
            else if (lasersGeometry.Bounds.Width > 0)
            {
                var laserPen = new Pen(mainBrush, s.LineThickness);
                if (s.VisualStyle == "LaserPulse")
                {
                    laserPen.DashStyle = new DashStyle(new double[] { 4, 2 }, 0);
                    laserPen.DashCap = PenLineCap.Round;
                }
                laserPen.Freeze();
                p.Dc.DrawGeometry(null, laserPen, lasersGeometry);

                if (s.VisualStyle == "LaserPulse" || s.VisualStyle == "LaserScan")
                {
                    var tipBrush = new SolidColorBrush(Colors.White);
                    tipBrush.Opacity = 0.8;
                    tipBrush.Freeze();
                    for (int i = 0; i < safeCount; i++)
                    {
                        double barH = p.CurrentHeights[i];
                        if (barH < 5) continue;
                        double x = i * (w + g) + w / 2.0;
                        double drawY = h - barH;
                        if (s.SplitStereo)
                        {
                            bool isRightChannel = i >= s.ChannelBarCount;
                            double halfH = barH / 2.0;
                            drawY = isRightChannel ? (h / 2.0 + halfH) : (h / 2.0 - halfH);
                        }
                        p.Dc.DrawEllipse(tipBrush, null, new Point(x, drawY), 1.5, 1.5);
                    }
                }
            }
            p.Dc.Pop();

            if (s.ShowPeaks || s.VisualStyle == "PeaksOnly")
            {
                int peakSafeCount = Math.Min(count, p.PeakStates.Length);
                for (int i = 0; i < peakSafeCount; i++)
                {
                    double x = i * (w + g);
                    helper.DrawPeak(p.Dc, i, x, w, h, helper.GetBrush(i, count), false);
                }
            }
        }
    }
}
