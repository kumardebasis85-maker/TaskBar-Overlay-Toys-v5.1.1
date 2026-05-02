using System.Windows.Media;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace TaskBarOverlayToys
{
    [VisualizerStyle("LaserOsc")]
    public class LaserOscRenderer : IVisualizerRenderer
    {
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double multiplier = s.Sensitivity / 400.0;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            var brushL = helper.GetBrush(0, s.ChannelBarCount * 2);
            var brushR = helper.GetBrush(s.ChannelBarCount * 2 - 1, s.ChannelBarCount * 2);
            var penL = new Pen(brushL, 1); penL.Freeze();
            var penR = new Pen(brushR, 1); penR.Freeze();
            double y1 = h / 4.0; double y2 = 3 * h / 4.0;
            double startXL = (s.Alignment == "Right") ? p.ActualWidth : 0;
            double endXL = (s.Alignment == "Right") ? (p.ActualWidth - lW) : lW;
            double startXR = (s.Alignment == "Right") ? p.ActualWidth : 0;
            double endXR = (s.Alignment == "Right") ? (p.ActualWidth - rW) : rW;
            p.Dc.DrawLine(penL, new Point(startXL, y1), new Point(endXL, y1));
            p.Dc.DrawLine(penR, new Point(startXR, y2), new Point(endXR, y2));
            if (p.NormVolL > 0.3 || p.NormVolR > 0.3)
            {
                Random r = Random.Shared;
                for (int i = 0; i < 3; i++)
                {
                    double flickerY1 = y1 + r.Next(-5, 6); double flickerY2 = y2 + r.Next(-5, 6);
                    p.Dc.PushOpacity(0.3);
                    p.Dc.DrawLine(penL, new Point(startXL, flickerY1), new Point(endXL, flickerY1));
                    p.Dc.DrawLine(penR, new Point(startXR, flickerY2), new Point(endXR, flickerY2));
                    p.Dc.Pop();
                }
            }
        }
    }

    [VisualizerStyle("LaserGrid")]
    public class LaserGridRenderer : IVisualizerRenderer
    {
        public void Render(RenderParameters p, IRendererHelper helper)
        {
            var s = p.Settings;
            double h = p.ActualHeight;
            double multiplier = s.Sensitivity / 400.0;
            double lW = Math.Clamp(p.NormVolL * multiplier * p.ActualWidth, 0, p.ActualWidth);
            double rW = Math.Clamp(p.NormVolR * multiplier * p.ActualWidth, 0, p.ActualWidth);
            var brushL = helper.GetBrush(0, s.ChannelBarCount * 2);
            var brushR = helper.GetBrush(s.ChannelBarCount * 2 - 1, s.ChannelBarCount * 2);
            var penL = new Pen(brushL, 1); penL.Freeze();
            var penR = new Pen(brushR, 1); penR.Freeze();
            double y1 = h / 4.0; double y2 = 3 * h / 4.0;
            double spread = p.SmoothedEnergy * 15.0;
            for (int i = -1; i <= 1; i++)
            {
                double offset = i * (spread + 2);
                DrawSimpleBeam(p.Dc, penL, y1 + offset, lW, s.Alignment, p.ActualWidth);
                DrawSimpleBeam(p.Dc, penR, y2 + offset, rW, s.Alignment, p.ActualWidth);
            }
        }
        private void DrawSimpleBeam(DrawingContext dc, Pen pen, double y, double width, string alignment, double actualWidth)
        {
            double startX = (alignment == "Right") ? actualWidth : 0;
            double endX = (alignment == "Right") ? (actualWidth - width) : width;
            dc.DrawLine(pen, new Point(startX, y), new Point(endX, y));
        }
    }
}
