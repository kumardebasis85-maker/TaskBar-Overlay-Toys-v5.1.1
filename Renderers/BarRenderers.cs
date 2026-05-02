namespace TaskBarOverlayToys
{
    [VisualizerStyle("Bars")]
    [VisualizerStyle("Glitch")]
    [VisualizerStyle("Wireframe")]
    [VisualizerStyle("Dots")]
    [VisualizerStyle("Lasers")]
    [VisualizerStyle("LaserDouble")]
    [VisualizerStyle("LaserScan")]
    [VisualizerStyle("LaserPulse")]
    [VisualizerStyle("PeaksOnly")]
    public class BarsRenderer : BaseRenderer
    {
        public override void Render(RenderParameters p, IRendererHelper helper)
        {
            DrawBarsInternal(p, helper, false, 1.0);
        }
    }
}
