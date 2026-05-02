using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Brushes = System.Windows.Media.Brushes;

namespace TaskBarOverlayToys
{
    [VisualizerStyle("PeakMeter")]
    public class PeakMeterRenderer : IVisualizerRenderer
    {
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double barH = h / 2.0;
            double multiplier = s.Sensitivity / 400.0;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double segW = 2, segG = 2, cycle = segW + segG;
            var offBrush = new SolidColorBrush(Color.FromArgb(40, 40, 40, 40)); offBrush.Freeze();

            for (double x = 0; x < p.ActualWidth - segW; x += cycle)
            {
                double percent = x / p.ActualWidth;
                var brush = percent > 0.6 ? Brushes.Red : (percent > 0.2 ? Brushes.Yellow : Brushes.Lime);
                double drawX = (s.Alignment == "Right") ? (p.ActualWidth - x - segW) : x;
                bool isLitL = x <= lW;
                bool isLitR = x <= rW;
                p.Dc.DrawRectangle(isLitL ? brush : offBrush, null, new Rect(drawX, 2, segW, barH - 4));
                p.Dc.DrawRectangle(isLitR ? brush : offBrush, null, new Rect(drawX, barH + 2, segW, barH - 4));
            }
        }
    }

    [VisualizerStyle("NeonSpectrum")]
    public class NeonSpectrumRenderer : IVisualizerRenderer
    {
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double barH = h / 2.0;
            double multiplier = s.Sensitivity / 400.0;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double pL = Math.Clamp(p.HorizPeakStateL.Current * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double pR = Math.Clamp(p.HorizPeakStateR.Current * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double xL = (s.Alignment == "Right") ? (p.ActualWidth - lW) : 0;
            double xR = (s.Alignment == "Right") ? (p.ActualWidth - rW) : 0;
            double xpL = (s.Alignment == "Right") ? (p.ActualWidth - pL) : pL;
            double xpR = (s.Alignment == "Right") ? (p.ActualWidth - pR) : pR;
            Brush brushL = helper.GetBrush(0, s.ChannelBarCount * 2);
            Brush brushR = helper.GetBrush(s.ChannelBarCount * 2 - 1, s.ChannelBarCount * 2);
            p.Dc.DrawRectangle(brushL, null, new Rect(xL, 4, lW, barH - 8));
            p.Dc.DrawRectangle(brushR, null, new Rect(xR, barH + 4, rW, barH - 8));
            Pen pen = new Pen(Brushes.White, 2); pen.Freeze();
            double tipL = (s.Alignment == "Right") ? xL : (xL + lW);
            double tipR = (s.Alignment == "Right") ? xR : (xR + rW);
            p.Dc.DrawLine(pen, new Point(tipL, 4), new Point(tipL, barH - 4));
            p.Dc.DrawLine(pen, new Point(tipR, barH + 4), new Point(tipR, h - 4));
            p.Dc.DrawLine(pen, new Point(xpL, 4), new Point(xpL, barH - 4));
            p.Dc.DrawLine(pen, new Point(xpR, barH + 4), new Point(xpR, h - 4));
        }
    }
}
