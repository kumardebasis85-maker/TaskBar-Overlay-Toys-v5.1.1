using System.Windows.Media;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace TaskBarOverlayToys
{
    [VisualizerStyle("Nebula")]
    public class NebulaRenderer : IVisualizerRenderer
    {
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            int count = s.ChannelBarCount * 2;
            double w = s.BarWidth;
            double g = s.BarGap;
            double h = p.ActualHeight;
            if (h <= 0) return;
            double centerY = h / 2.0;
            int safeCount = Math.Min(count, p.CurrentHeights.Length);
            
            var auraGeometry = new StreamGeometry();
            var pulseGeometry = new StreamGeometry();
            var coreGeometry = new StreamGeometry();

            using (var auraCtx = auraGeometry.Open())
            using (var pulseCtx = pulseGeometry.Open())
            using (var coreCtx = coreGeometry.Open())
            {
                for (int i = 0; i < safeCount; i++)
                {
                    double x = i * (w + g) + w / 2.0;
                    double barH = p.CurrentHeights[i];
                    if (barH < 2) continue;

                    double radius = barH * 0.8;
                    double intensity = Math.Clamp(barH / h, 0, 1.0);

                    double auraR = radius * 1.2;
                    auraCtx.BeginFigure(new Point(x - auraR, centerY), true, true);
                    auraCtx.ArcTo(new Point(x + auraR, centerY), new Size(auraR, auraR), 0, false, SweepDirection.Clockwise, true, true);
                    auraCtx.ArcTo(new Point(x - auraR, centerY), new Size(auraR, auraR), 0, false, SweepDirection.Clockwise, true, true);

                    pulseCtx.BeginFigure(new Point(x - radius, centerY), true, true);
                    pulseCtx.ArcTo(new Point(x + radius, centerY), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);
                    pulseCtx.ArcTo(new Point(x - radius, centerY), new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, true);

                    if (intensity > 0.4)
                    {
                        double coreR = radius * 0.15 * intensity;
                        coreCtx.BeginFigure(new Point(x - coreR, centerY), true, true);
                        coreCtx.ArcTo(new Point(x + coreR, centerY), new Size(coreR, coreR), 0, false, SweepDirection.Clockwise, true, true);
                        coreCtx.ArcTo(new Point(x - coreR, centerY), new Size(coreR, coreR), 0, false, SweepDirection.Clockwise, true, true);
                    }
                }
            }
            auraGeometry.Freeze();
            pulseGeometry.Freeze();
            coreGeometry.Freeze();

            var baseBrush = helper.GetBrush(count / 2, count);
            var auraPen = new Pen(baseBrush, 1.0); auraPen.Freeze();
            p.Dc.PushOpacity(0.25);
            p.Dc.DrawGeometry(null, auraPen, auraGeometry);
            p.Dc.Pop();

            var pulsePen = new Pen(baseBrush, 0.5); pulsePen.Freeze();
            p.Dc.PushOpacity(0.8);
            p.Dc.DrawGeometry(null, pulsePen, pulseGeometry);
            p.Dc.Pop();

            var coreBrush = new SolidColorBrush(Colors.White);
            coreBrush.Opacity = 0.9; coreBrush.Freeze();
            p.Dc.DrawGeometry(coreBrush, null, coreGeometry);
        }
    }

    [VisualizerStyle("Stardust")]
    public class StardustRenderer : IVisualizerRenderer
    {
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            int count = s.ChannelBarCount * 2;
            double w = s.BarWidth;
            double g = s.BarGap;
            double h = p.ActualHeight;
            if (h <= 0) return;
            int safeCount = Math.Min(count, p.PeakHeights.Length);
            double beatEnergy = p.SmoothedEnergy;
            var trailGeom = new StreamGeometry();
            using (var ctx = trailGeom.Open())
            {
                for (int i = 0; i < safeCount; i++)
                {
                    double x = i * (w + g) + w / 2.0;
                    double peakH = p.PeakHeights[i];
                    double barH = p.CurrentHeights[i];
                    double y = h - peakH;
                    var pBrush = helper.GetBrush(i, count);
                    p.Dc.PushOpacity(0.5 + (beatEnergy * 0.5));
                    double pSize = 1.0 + (barH / h) * 3.0;
                    p.Dc.DrawEllipse(pBrush, null, new Point(x, y), pSize, pSize);
                    p.Dc.Pop();
                    if (peakH > barH + 2)
                    {
                        double velocity = p.PeakStates[i].Velocity;
                        double trailLen = Math.Min(30, velocity * 0.5);
                        ctx.BeginFigure(new Point(x, y), false, false);
                        ctx.LineTo(new Point(x, y - trailLen), true, true);
                    }
                    if (barH > h * 0.6 && i % 2 == 0)
                    {
                        var sparkBrush = new SolidColorBrush(Colors.White);
                        sparkBrush.Opacity = (float)beatEnergy; sparkBrush.Freeze();
                        p.Dc.DrawEllipse(sparkBrush, null, new Point(x + Random.Shared.Next(-5, 6), h - barH), 0.8, 0.8);
                    }
                }
            }
            trailGeom.Freeze();
            var trailPen = new Pen(helper.GetBrush(count / 2, count), 0.5); trailPen.Freeze();
            p.Dc.PushOpacity(0.3 * beatEnergy);
            p.Dc.DrawGeometry(null, trailPen, trailGeom);
            p.Dc.Pop();
        }
    }
}
