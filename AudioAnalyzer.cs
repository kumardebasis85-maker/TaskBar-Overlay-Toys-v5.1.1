using NAudio.Wave;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using MathNet.Numerics.IntegralTransforms;
using System.Numerics;
using System.Runtime.InteropServices;

namespace TaskBarOverlayToys
{
    public class AudioAnalyzer : IMMNotificationClient, IDisposable
    {
        private WasapiLoopbackCapture? capture;
        private readonly float[] leftCircle = new float[2048];
        private readonly float[] rightCircle = new float[2048];
        private int circleIdx = 0;
        private readonly object bufferLock = new object();
        private const int FFT_SIZE = 2048;
        private readonly double[] window = new double[FFT_SIZE];
        
        private readonly Complex[] lC = new Complex[FFT_SIZE];
        private readonly Complex[] rC = new Complex[FFT_SIZE];
        private readonly float[] lS = new float[FFT_SIZE];
        private readonly float[] rS = new float[FFT_SIZE];
        
        // Consolidated Gain Control
        private double[] _prevMags = new double[FFT_SIZE / 2];
        private double _maxMagnitude = 0.01;
        private double[] _binWeights = Array.Empty<double>();
        private double[] _smoothingBuffer = Array.Empty<double>();
        
        public double[] TargetMags { get; private set; } = new double[512];
        public float CurrentVolume { get; private set; }
        public float LeftVolume { get; private set; }
        public float RightVolume { get; private set; }
        public double CurrentEnergy { get; private set; }
        public double OnsetEnergy { get; private set; } // Detected "Beat" energy
        public object MagLock { get; } = new object();

        private int[] _fftB1 = Array.Empty<int>();
        private int[] _fftB2 = Array.Empty<int>();
        private double _sampleRate = 48000;
        private bool _isStartingCapture = false;
        
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly AutoResetEvent _dataReady = new AutoResetEvent(false);
        private bool _isRunning = false;

        private AppSettings? _settings;
        private Action? _lastOnStopped;
        private MMDeviceEnumerator? _enumerator;
        private bool _disposed = false;

        public AudioAnalyzer()
        {
            try {
                _enumerator = new MMDeviceEnumerator();
                _enumerator.RegisterEndpointNotificationCallback(this);
            } catch (Exception ex) { Logger.LogError("AudioAnalyzer Init Error", ex); }
            
            // Upgrade to Blackman-Harris window for superior side-lobe suppression
            for (int i = 0; i < FFT_SIZE; i++)
            {
                double a0 = 0.35875, a1 = 0.48829, a2 = 0.14128, a3 = 0.01168;
                double t = (double)i / (FFT_SIZE - 1);
                window[i] = a0 
                    - a1 * Math.Cos(2 * Math.PI * t) 
                    + a2 * Math.Cos(4 * Math.PI * t) 
                    - a3 * Math.Cos(6 * Math.PI * t);
            }
            
            _isRunning = true;
            Task.Run(() => FftWorker(_cts.Token));
        }

        public void InitializeMags(int count)
        {
            lock (MagLock)
            {
                if (TargetMags.Length != count)
                {
                    TargetMags = new double[count];
                    _smoothingBuffer = new double[count];
                }
            }
        }

        public void RecalculateFftBins(AppSettings settings)
        {
            if (settings == null) return;
            _settings = settings;
            int count = settings.ChannelBarCount;
            if (count <= 0) count = 32;

            double sampleRate = _sampleRate > 0 ? _sampleRate : 48000;
            double minF = Math.Max(10, settings.MinFrequency);
            double maxF = Math.Max(minF + 1, settings.MaxFrequency);
            double minLog = Math.Log10(minF);
            double maxLog = Math.Log10(maxF);

            int[] b1 = new int[count];
            int[] b2 = new int[count];
            double[] weights = new double[count];

            for (int i = 0; i < count; i++)
            {
                double logStart = minLog + (double)i / count * (maxLog - minLog);
                double logEnd = minLog + (double)(i + 1) / count * (maxLog - minLog);
                
                b1[i] = (int)(Math.Pow(10, logStart) * FFT_SIZE / sampleRate);
                b2[i] = Math.Max((int)(Math.Pow(10, logEnd) * FFT_SIZE / sampleRate), b1[i] + 1);
                
                b1[i] = Math.Clamp(b1[i], 0, FFT_SIZE / 2 - 1);
                b2[i] = Math.Clamp(b2[i], b1[i] + 1, FFT_SIZE / 2);

                // Pre-calculate Treble Weighting (Psychoacoustic compensation)
                double freq = Math.Pow(10, logStart);
                weights[i] = 1.0 + (Math.Log10(freq / minF + 1) * settings.TrebleGain);
            }

            lock (MagLock)
            {
                _fftB1 = b1;
                _fftB2 = b2;
                _binWeights = weights;
                if (_smoothingBuffer.Length != count * 2) _smoothingBuffer = new double[count * 2];
            }
        }

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            var settings = _settings;
            // Only care about playback devices (Render) and Multimedia role
            if (flow == DataFlow.Render && role == Role.Multimedia && settings != null)
            {
                // If user is using "Default" (no SelectedDeviceId), we must restart
                // If user IS using a SelectedDeviceId, we don't switch unless that device was removed (handled in StateChanged)
                if (string.IsNullOrEmpty(settings.SelectedDeviceId))
                {
                    Logger.LogInfo("Default audio device changed, restarting capture...");
                    Task.Run(() => StartAudioCapture(settings, null, _lastOnStopped));
                }
            }
        }
        public void OnDeviceAdded(string pwstrDeviceId) { }
        public void OnDeviceRemoved(string deviceId) { }
        public void OnDeviceStateChanged(string deviceId, DeviceState newState) 
        {
            var settings = _settings;
            if (settings != null && deviceId == settings.SelectedDeviceId && newState != DeviceState.Active)
            {
                Logger.LogWarning("Selected audio device became inactive, falling back to default...");
                Task.Run(() => StartAudioCapture(settings, null, _lastOnStopped));
            }
        }
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

        private readonly SemaphoreSlim _captureSemaphore = new SemaphoreSlim(1, 1);

        public async Task StartAudioCapture(AppSettings settings, MMDevice? device = null, Action? onStopped = null)
        {
            if (_disposed) return;
            
            await _captureSemaphore.WaitAsync();
            try
            {
                if (_isStartingCapture) return;
                _isStartingCapture = true;
                _settings = settings;
                _lastOnStopped = onStopped;

                if (capture != null)
                {
                    try
                    {
                        // Temporarily remove the event handler to avoid auto-restart during intentional switch
                        capture.RecordingStopped -= OnRecordingStopped;
                        capture.StopRecording();
                        capture.Dispose();
                    }
                    catch (Exception ex) { Logger.LogError("AudioAnalyzer Capture Cleanup Error", ex); }
                    capture = null;
                }

                if (device == null) capture = new WasapiLoopbackCapture();
                else capture = new WasapiLoopbackCapture(device);

                _sampleRate = capture.WaveFormat?.SampleRate ?? 48000;
                RecalculateFftBins(settings);
                
                capture.DataAvailable += (s, args) =>
                {
                    if (_disposed || s is not WasapiLoopbackCapture cur || args.Buffer == null || args.BytesRecorded == 0) return;
                    int channels = cur.WaveFormat.Channels;
                    
                    var samples = MemoryMarshal.Cast<byte, float>(args.Buffer.AsSpan(0, args.BytesRecorded));
                    float sumL = 0, sumR = 0;
                    
                    lock (bufferLock)
                    {
                        for (int i = 0; i < samples.Length; i += channels)
                        {
                            float sampleL = samples[i];
                            float sampleR = channels > 1 ? samples[i + 1] : sampleL;
                            
                            if (float.IsNaN(sampleL)) sampleL = 0;
                            if (float.IsNaN(sampleR)) sampleR = 0;

                            leftCircle[circleIdx] = sampleL;
                            rightCircle[circleIdx] = sampleR;
                            
                            sumL += sampleL * sampleL;
                            sumR += sampleR * sampleR;
                            circleIdx = (circleIdx + 1) % FFT_SIZE;
                        }
                    }

                    int sampleCount = samples.Length / channels;
                    if (sampleCount > 0)
                    {
                        LeftVolume = (float)Math.Sqrt(sumL / sampleCount);
                        RightVolume = (float)Math.Sqrt(sumR / sampleCount);
                        CurrentVolume = Math.Max(LeftVolume, RightVolume);
                        if (CurrentVolume > 0.0001f) try { _dataReady.Set(); } catch { }
                    }
                };
                
                capture.RecordingStopped += OnRecordingStopped;
                capture.StartRecording();
            }
            catch (Exception ex) 
            { 
                Logger.LogError("AudioAnalyzer Start Error", ex);
            }
            finally
            {
                _isStartingCapture = false;
                _captureSemaphore.Release();
            }
        }

        private void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            if (!_disposed) _lastOnStopped?.Invoke();
        }

        private void FftWorker(CancellationToken token)
        {
            while (!token.IsCancellationRequested && _isRunning && !_disposed)
            {
                try
                {
                    bool set = false;
                    try { set = _dataReady.WaitOne(100); }
                    catch (ObjectDisposedException) { break; }

                    if (set)
                    {
                        lock (bufferLock)
                        {
                            for (int i = 0; i < FFT_SIZE; i++)
                            {
                                int idx = (circleIdx + i) % FFT_SIZE;
                                lS[i] = leftCircle[idx];
                                rS[i] = rightCircle[idx];
                            }
                        }
                        ProcessFFT(_settings);
                    }
                }
                catch (Exception ex) { Logger.LogError("AudioAnalyzer Worker Error", ex); }
            }
        }

        private void ProcessFFT(AppSettings? settings)
        {
            if (settings == null) return;
            
            for (int i = 0; i < FFT_SIZE; i++)
            {
                lC[i] = new Complex(lS[i] * window[i], 0);
                rC[i] = new Complex(rS[i] * window[i], 0);
            }
            Fourier.Forward(lC, FourierOptions.NoScaling);
            Fourier.Forward(rC, FourierOptions.NoScaling);

            double spectralFlux = 0;
            double instantEnergy = 0;

            lock (MagLock)
            {
                int count = _fftB1.Length;
                if (count <= 0) return;
                
                if (TargetMags.Length != count * 2) 
                {
                    TargetMags = new double[count * 2];
                    _smoothingBuffer = new double[count * 2];
                }

                // Consolidated AGC decay (Refined to respect Settings.AgcSpeed)
                double agcDecay = Math.Pow(settings.AgcSpeed, 1.0 / 60.0); 
                _maxMagnitude = Math.Max(_maxMagnitude * agcDecay, 0.01); 

                for (int i = 0; i < count; i++)
                {
                    int b1 = _fftB1[i];
                    int b2 = _fftB2[i];

                    double lMag = 0, rMag = 0;
                    for (int b = b1; b < b2 && b < FFT_SIZE / 2; b++)
                    {
                        double mL = lC[b].Magnitude;
                        double mR = rC[b].Magnitude;
                        lMag = Math.Max(lMag, mL);
                        rMag = Math.Max(rMag, mR);

                        // Spectral Flux for Onset Detection (Beat detection)
                        if (settings.EnableBeatDetection && b < _prevMags.Length)
                        {
                            double diff = mL - _prevMags[b];
                            if (diff > 0 && b < FFT_SIZE / 8) spectralFlux += diff;
                            _prevMags[b] = mL;
                        }
                    }

                    if (i < count / 4) instantEnergy += (lMag + rMag) * 0.5;

                    // Treble Weighting (Psychoacoustic compensation) - Using pre-calculated weights
                    double weight = (i < _binWeights.Length) ? _binWeights[i] : 1.0;
                    lMag *= weight; rMag *= weight;
                    
                    // Unified Normalization
                    _maxMagnitude = Math.Max(_maxMagnitude, Math.Max(lMag, rMag));
                    lMag /= _maxMagnitude;
                    rMag /= _maxMagnitude;

                    // Mirroring and stereo splitting
                    int lIdx = settings.MirrorMode ? (count - 1) - i : i;
                    int rIdx = i + count;
                    TargetMags[lIdx] = lMag;
                    TargetMags[rIdx] = rMag;
                }

                // Spectral Smoothing (Inter-bar blending) - Using persistent buffer
                if (settings.InterBarSmoothing)
                {
                    for (int i = 0; i < count * 2; i++)
                    {
                        double prev = i > 0 ? TargetMags[i - 1] : TargetMags[i];
                        double next = i < (count * 2 - 1) ? TargetMags[i + 1] : TargetMags[i];
                        _smoothingBuffer[i] = (prev * 0.25 + TargetMags[i] * 0.5 + next * 0.25);
                    }
                    Array.Copy(_smoothingBuffer, TargetMags, count * 2);
                }

                // Calculate RMS for Left and Right separately
                float sumL = 0, sumR = 0;
                for (int i = 0; i < FFT_SIZE; i++)
                {
                    sumL += lS[i] * lS[i];
                    sumR += rS[i] * rS[i];
                }
                LeftVolume = (float)Math.Sqrt(sumL / FFT_SIZE);
                RightVolume = (float)Math.Sqrt(sumR / FFT_SIZE);

                CurrentEnergy = instantEnergy;
                OnsetEnergy = Math.Max(0, spectralFlux - 0.05); 
            }
        }

        public void Stop()
        {
            Dispose();
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    _isRunning = false;
                    _cts.Cancel();
                    capture?.StopRecording();
                    capture?.Dispose();
                    _dataReady.Dispose();
                    _cts.Dispose();
                    
                    try
                    {
                        _enumerator?.UnregisterEndpointNotificationCallback(this);
                        _enumerator?.Dispose();
                    }
                    catch { }
                }
                _disposed = true;
            }
        }
    }
}
