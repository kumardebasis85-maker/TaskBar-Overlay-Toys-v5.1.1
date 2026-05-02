using System.IO;
using System.Text.Json;

namespace TaskBarOverlayToys
{
    public class CustomGradientStop
    {
        public string Color { get; set; } = "#FFFFFF";
        public float Offset { get; set; } = 0f;
        public float Glow { get; set; } = 1.0f;
    }

    public class AppSettings
    {
        public float Sensitivity { get; set; } = 371.81818f;
        public float Smoothness { get; set; } = 0.49109092f;
        public double Opacity { get; set; } = 1.0;
        public int ChannelBarCount { get; set; } = 32;
        public float BarWidth { get; set; } = 4f;
        public float LineThickness { get; set; } = 2f;
        public float BarGap { get; set; } = 2f;
        public string VisualStyle { get; set; } = "PeakMeter"; // Bars, Glitch, Wireframe, Lasers, Dots, OBSMeter
        public string Alignment { get; set; } = "Center"; // Left, Center, Right, Custom
        public double VisualizerPositionX { get; set; } = -1;
        public bool EnableVisualizer { get; set; } = true;
        public bool ShowPeaks { get; set; } = true;
        public float PeakFallSpeed { get; set; } = 0.8f;
        public float PeakHoldTime { get; set; } = 0.1f; // Seconds to hold before falling
        public float PeakGravity { get; set; } = 0.25328112f;  // Acceleration multiplier
        public bool PeakImpactFlash { get; set; } = true;
        public float PeakGlowPower { get; set; } = 1.5625f;
        public string PeakShape { get; set; } = "Rectangle"; // Rectangle, Circle, Triangle, Hexagon, Heptagon, Star
        public float PeakTailLength { get; set; } = 1.6068965f;    // 0 to 1 scale for motion trail
        public float PeakTailOpacity { get; set; } = 0.9370629f;   // 0 to 1 scale
        public float PeakShapeSize { get; set; } = 0.53103447f;     // Scale multiplier
        public double CornerRadius { get; set; } = 2.0;

        // LaserPulse Custom Designer
        public string LaserPulseColorStart { get; set; } = "#00FFFF";
        public string LaserPulseColorEnd { get; set; } = "#7000FF";
        public float LaserPulseOpacity { get; set; } = 0.8f;
        public float LaserPulseGlow { get; set; } = 0.6f;
        public float LaserPulseSpeed { get; set; } = 1.0f;

        public bool MirrorMode { get; set; } = true;
        public bool UseGradients { get; set; } = true;
        public bool InterBarSmoothing { get; set; } = true;
        public bool EnableBeatDetection { get; set; } = true;
        public bool EnableFrequencySmoothing { get; set; } = true;
        public bool SplitStereo { get; set; } = false;
        public bool AutoHideWhenSilent { get; set; } = false;
        public bool HideWhenTaskbarHidden { get; set; } = true;

        // Widget Settings
        public bool ShowSystemResources { get; set; } = false;
        public bool EnableAdaptiveSparklines { get; set; } = true;
        public double WidgetPositionX { get; set; } = -1;
        public bool WidgetIsLocked { get; set; } = true;
        public double WidgetRefreshInterval { get; set; } = 1.0;
        public double WidgetOpacity { get; set; } = 0.8;

        // Widget UI Customization
        public string WidgetFontFamily { get; set; } = "Segoe UI Variable Display";
        public double WidgetLabelFontSize { get; set; } = 9.5;
        public bool WidgetLabelIsBold { get; set; } = true;
        public bool WidgetLabelIsItalic { get; set; } = false;
        public double WidgetValueFontSize { get; set; } = 11;
        public bool WidgetValueIsBold { get; set; } = true;
        public bool WidgetValueIsItalic { get; set; } = false;
        public string WidgetGlowColor { get; set; } = "#00FFFF"; // Cyan
        public float WidgetGlowOpacity { get; set; } = 0.6f;
        public float WidgetGlowBlur { get; set; } = 15f;
        public string WidgetBackgroundColor { get; set; } = "#000000";
        public string WidgetBackgroundColorAlt { get; set; } = "#000000";
        public string WidgetBorderColor { get; set; } = "#44FFFFFF";
        public double WidgetBorderThickness { get; set; } = 0.0;
        public float WidgetBackgroundOpacity { get; set; } = 0.4f;

        public bool ShowCpu { get; set; } = true;
        public bool ShowGpu { get; set; } = true;
        public bool ShowRam { get; set; } = true;
        public bool ShowDisk { get; set; } = true;
        public bool ShowUp { get; set; } = true;
        public bool ShowDl { get; set; } = true;

        // Hardware Selection
        public string GpuSelectionMode { get; set; } = "Automatic"; // Automatic, Integrated, Dedicated, Custom
        public string? SelectedGpuInstance { get; set; } = null;
        public string NetworkSelectionMode { get; set; } = "Automatic"; // Automatic, Custom
        public string? SelectedNetworkInstance { get; set; } = null;

        // Custom Metric Names
        public string CpuDisplayName { get; set; } = "CPU";
        public string GpuDisplayName { get; set; } = "GPU";
        public string RamDisplayName { get; set; } = "MEM";
        public string DiskDisplayName { get; set; } = "DISK";
        public string UpDisplayName { get; set; } = "UP";
        public string DlDisplayName { get; set; } = "DL";

        // Cached Hardware Info
        public string? CachedGpuName { get; set; }
        public string? CachedNetworkName { get; set; }

        public string CpuLabelColor { get; set; } = "#AAAAAA";
        public string CpuValueColor { get; set; } = "#FFFFFF";
        public string GpuLabelColor { get; set; } = "#AAAAAA";
        public string GpuValueColor { get; set; } = "#FFFFFF";
        public string RamLabelColor { get; set; } = "#AAAAAA";
        public string RamValueColor { get; set; } = "#FFFFFF";
        public string DiskLabelColor { get; set; } = "#AAAAAA";
        public string DiskValueColor { get; set; } = "#FFFFFF";
        public string UpLabelColor { get; set; } = "#AAAAAA";
        public string UpValueColor { get; set; } = "#FFFFFF";
        public string DlLabelColor { get; set; } = "#AAAAAA";
        public string DlValueColor { get; set; } = "#FFFFFF";

        // Advanced Widget Features
        public bool EnableSparklines { get; set; } = true;
        public bool EnableSmoothValueInterpolation { get; set; } = true;
        public bool EnableCriticalColorGrading { get; set; } = true;
        public float CriticalThreshold { get; set; } = 85.0f;
        public string CriticalColor { get; set; } = "#FF3333"; // Vibrant Red
        public string WidgetSparklineColor { get; set; } = "#FFFFFF";
        public float WidgetSparklineOpacity { get; set; } = 0.3f;

        public bool RunAtStartup { get; set; } = false;
        public bool UseGpuAcceleration { get; set; } = true;
        public string? SelectedDeviceId { get; set; } = null;
        public bool IsLocked { get; set; } = true;

        // Frequency Zoom & DSP
        public float MinFrequency { get; set; } = 50f;
        public float MaxFrequency { get; set; } = 17100f;
        public float TrebleGain { get; set; } = 4.703704f;
        public float AgcSpeed { get; set; } = 0.895f;

        // Custom Gradient
        public List<CustomGradientStop> CustomGradientStops { get; set; } = new List<CustomGradientStop>
        {
            new CustomGradientStop { Color = "#00E5FF", Offset = 0.0f },
            new CustomGradientStop { Color = "#7000FF", Offset = 1.0f }
        };

        private static readonly string SettingsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskBarOverlayToys");
        private static readonly string SettingsPath = Path.Combine(SettingsFolder, "settings.json");
        private static readonly string BackupPath = Path.Combine(SettingsFolder, "settings.json.bak");
        private static readonly string TempPath = Path.Combine(SettingsFolder, "settings.json.tmp");

        public static AppSettings Load()
        {
            AppSettings? settings = null;
            
            // Ensure directory exists
            try { if (!Directory.Exists(SettingsFolder)) Directory.CreateDirectory(SettingsFolder); } catch { }
            
            // 1. Try Primary
            settings = TryLoad(SettingsPath);
            
            // 2. Fallback to Backup
            if (settings == null && File.Exists(BackupPath))
            {
                Logger.LogWarning("Primary settings corrupted, attempting backup...");
                settings = TryLoad(BackupPath);
            }

            if (settings == null) settings = new AppSettings();

            settings.ValidateAndSanitize();
            
            return settings;
        }

        public void ValidateAndSanitize()
        {
            // Validation & Sanity Checks
            Sensitivity = Math.Clamp(Sensitivity, 10f, 1000f);
            Smoothness = Math.Clamp(Smoothness, 0.01f, 0.99f);
            Opacity = Math.Clamp(Opacity, 0.1, 1.0);
            ChannelBarCount = Math.Clamp(ChannelBarCount, 4, 256);
            BarWidth = Math.Clamp(BarWidth, 1f, 100f);
            BarGap = Math.Clamp(BarGap, 0f, 50f);
            LineThickness = Math.Clamp(LineThickness, 0.1f, 20f);
            CornerRadius = Math.Clamp(CornerRadius, 0.0, 50.0);
            
            MinFrequency = Math.Clamp(MinFrequency, 20f, 1000f);
            MaxFrequency = Math.Clamp(MaxFrequency, 2000f, 22000f);
            TrebleGain = Math.Clamp(TrebleGain, 0.1f, 10f);
            AgcSpeed = Math.Clamp(AgcSpeed, 0.5f, 0.999f);

            if (CustomGradientStops == null) CustomGradientStops = new List<CustomGradientStop>();
            if (CustomGradientStops.Count == 0)
            {
                CustomGradientStops.Add(new CustomGradientStop { Color = "#00E5FF", Offset = 0.0f });
                CustomGradientStops.Add(new CustomGradientStop { Color = "#7000FF", Offset = 1.0f });
            }
        }

        private static AppSettings? TryLoad(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    if (string.IsNullOrWhiteSpace(json)) return null;
                    return JsonSerializer.Deserialize<AppSettings>(json);
                }
            }
            catch (Exception ex) { Logger.LogError($"Failed to load settings from {path}", ex); }
            return null;
        }

        private static readonly object _saveLock = new object();

        public void Save()
        {
            Task.Run(() => {
                lock (_saveLock)
                {
                    try
                    {
                        string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                        
                        // Transactional Save: Write to .tmp first
                        File.WriteAllText(TempPath, json);
                        
                        // If we have an existing settings file, move it to .bak
                        if (File.Exists(SettingsPath))
                        {
                            if (File.Exists(BackupPath)) File.Delete(BackupPath);
                            File.Move(SettingsPath, BackupPath);
                        }
                        
                        // Swap .tmp to main
                        File.Move(TempPath, SettingsPath);
                    }
                    catch (Exception ex) { Logger.LogError("Settings Save Error", ex); }
                }
            });
        }

        public void ResetToDefaults()
        {
            Sensitivity = 371.81818f;
            Smoothness = 0.49109092f;
            Opacity = 1.0;
            ChannelBarCount = 32;
            BarWidth = 4f;
            LineThickness = 2f;
            BarGap = 2f;
            VisualStyle = "PeakMeter";
            Alignment = "Center";
            ShowPeaks = true;
            PeakFallSpeed = 0.8f;
            PeakHoldTime = 0.1f;
            PeakGravity = 0.25328112f;
            PeakGlowPower = 1.5625f;
            PeakTailLength = 1.6068965f;
            PeakTailOpacity = 0.9370629f;
            PeakShapeSize = 0.53103447f;
            CornerRadius = 2.0;

            MirrorMode = true;
            UseGradients = true;
            InterBarSmoothing = true;
            
            EnableBeatDetection = true;
            SplitStereo = false;
            AutoHideWhenSilent = false;
            HideWhenTaskbarHidden = true;

            RunAtStartup = false;
            UseGpuAcceleration = true;
            SelectedDeviceId = null;
            IsLocked = true;

            MinFrequency = 50f;
            MaxFrequency = 17100f;
            TrebleGain = 4.703704f;
            AgcSpeed = 0.895f;

            LaserPulseColorStart = "#00FFFF";
            LaserPulseColorEnd = "#7000FF";
            LaserPulseOpacity = 0.8f;
            LaserPulseGlow = 0.6f;
            LaserPulseSpeed = 1.0f;

            WidgetGlowOpacity = 0.6f;
            WidgetGlowBlur = 15f;
            WidgetGlowColor = "#00FFFF";
        }
    }
}
