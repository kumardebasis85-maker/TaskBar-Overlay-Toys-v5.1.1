using NAudio.CoreAudioApi;

namespace TaskBarOverlayToys
{
    /// <summary>
    /// Coordinates audio analysis, particle physics, and visual state updates.
    /// Decouples the core visualizer logic from the WPF Window.
    /// </summary>
    public class VisualizerEngine
    {
        private readonly AudioAnalyzer _audioAnalyzer = new AudioAnalyzer();
        private readonly AppSettings _settings;
        
        public AudioAnalyzer AudioAnalyzer => _audioAnalyzer;

        // Visual State
        public double[] CurrentHeights { get; private set; } = Array.Empty<double>();
        public double[] PeakHeights { get; private set; } = Array.Empty<double>();
        public PeakState[] PeakStates { get; private set; } = Array.Empty<PeakState>();
        public PeakState HorizPeakStateL { get; } = new PeakState();
        public PeakState HorizPeakStateR { get; } = new PeakState();

        public double SmoothedEnergy { get; private set; }
        public double NormVolL { get; private set; }
        public double NormVolR { get; private set; }

        private double _smoothedVolL = 0;
        private double _smoothedVolR = 0;
        private double _maxVolL = 0.01;
        private double _maxVolR = 0.01;
        private DateTime _lastUpdateTime = DateTime.Now;

        public event EventHandler? StateUpdated;

        public VisualizerEngine(AppSettings settings)
        {
            _settings = settings;
            InitializeBars();
        }

        private double[] _localMags = Array.Empty<double>();

        public void InitializeBars()
        {
            int count = Math.Max(1, _settings.ChannelBarCount) * 2;
            lock (_audioAnalyzer.MagLock)
            {
                _audioAnalyzer.InitializeMags(count);
                if (CurrentHeights.Length != count)
                {
                    CurrentHeights = new double[count];
                    PeakHeights = new double[count];
                    PeakStates = Enumerable.Range(0, count).Select(_ => new PeakState()).ToArray();
                    _localMags = new double[count];
                }
            }
            _audioAnalyzer.RecalculateFftBins(_settings);
        }

        public void Update(double canvasWidth, double canvasHeight)
        {
            DateTime now = DateTime.Now;
            double deltaTime = Math.Min(0.1, (now - _lastUpdateTime).TotalSeconds);
            _lastUpdateTime = now;

            // Update Volume & Energy
            SmoothedEnergy += (_audioAnalyzer.OnsetEnergy * 2.0 - SmoothedEnergy) * 20.0 * deltaTime;
            _smoothedVolL += (_audioAnalyzer.LeftVolume - _smoothedVolL) * 0.15;
            _smoothedVolR += (_audioAnalyzer.RightVolume - _smoothedVolR) * 0.15;

            double agcDecay = 1.0 - (0.5 * deltaTime);
            _maxVolL = Math.Max(_maxVolL * agcDecay, _audioAnalyzer.LeftVolume);
            _maxVolR = Math.Max(_maxVolR * agcDecay, _audioAnalyzer.RightVolume);
            NormVolL = _smoothedVolL / Math.Max(0.01, _maxVolL);
            NormVolR = _smoothedVolR / Math.Max(0.01, _maxVolR);

            UpdatePeakState(HorizPeakStateL, NormVolL, deltaTime);
            UpdatePeakState(HorizPeakStateR, NormVolR, deltaTime);

            int count = _settings.ChannelBarCount * 2;
            double pulseScale = 1.0 + Math.Min(0.15, SmoothedEnergy * 0.15);

            if (_localMags.Length != count) _localMags = new double[count];
            
            lock (_audioAnalyzer.MagLock) 
            { 
                if (_audioAnalyzer.TargetMags.Length >= count) 
                    Array.Copy(_audioAnalyzer.TargetMags, _localMags, count); 
            }

            for (int i = 0; i < count; i++) 
                UpdateBarHeight(i, _localMags[i] * (_settings.Sensitivity / 400.0) * canvasHeight * pulseScale, deltaTime, canvasHeight);

            StateUpdated?.Invoke(this, EventArgs.Empty);
        }

        private void UpdatePeakState(PeakState peak, double target, double deltaTime)
        {
            if (target > peak.Current) 
            { 
                peak.Current = target; 
                peak.HoldCounter = (float)_settings.PeakHoldTime; 
                peak.Velocity = 0; 
                peak.FlashOpacity = 1.0f; 
            }
            else
            {
                if (peak.HoldCounter > 0) peak.HoldCounter -= (float)deltaTime;
                else 
                { 
                    peak.Velocity += (float)(_settings.PeakFallSpeed * 20.0 * _settings.PeakGravity * deltaTime); 
                    peak.Current -= peak.Velocity * deltaTime * 60.0; 
                }
                if (peak.Current < 0) { peak.Current = 0; peak.Velocity = 0; }
                if (peak.FlashOpacity > 0) peak.FlashOpacity -= (float)(deltaTime * 4.0);
            }
        }

        private void UpdateBarHeight(int idx, double target, double deltaTime, double canvasHeight)
        {
            if (idx >= CurrentHeights.Length) return;

            target = Math.Clamp(target < 2.0 ? 1.0 : target, 1, canvasHeight);
            double oldH = CurrentHeights[idx];
            
            double smoothness = _settings.Smoothness;
            if (_settings.EnableFrequencySmoothing)
            {
                // Frequency-dependent smoothing: 
                // Lower bars (bass) get more inertia (higher smoothness)
                // Higher bars (treble) are snappier (lower smoothness)
                double idxFactor = (double)idx / Math.Max(1, CurrentHeights.Length - 1);
                // Curve from 1.2x smoothness at bass to 0.7x at treble, clamped
                double dspMultiplier = 1.1 - (idxFactor * 0.5); 
                smoothness = Math.Clamp(smoothness * dspMultiplier, 0.01, 0.99);
            }

            double interpolationFactor = (target > oldH) 
                ? 0.95 
                : (1.0 - Math.Pow(smoothness, deltaTime * 60.0));

            CurrentHeights[idx] += (target - oldH) * interpolationFactor;

            if (_settings.ShowPeaks || _settings.VisualStyle == "PeaksOnly") 
            { 
                UpdatePeakState(PeakStates[idx], CurrentHeights[idx], deltaTime); 
                PeakHeights[idx] = PeakStates[idx].Current; 
            }
        }

        public void StartCapture(MMDevice? device = null, Action? onStopped = null)
        {
            _ = _audioAnalyzer.StartAudioCapture(_settings, device, onStopped);
        }

        public void Stop()
        {
            _audioAnalyzer.Stop();
        }
    }
}
