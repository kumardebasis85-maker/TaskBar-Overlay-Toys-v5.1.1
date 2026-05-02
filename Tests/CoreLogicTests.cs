using Xunit;
using TaskBarOverlayToys;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TaskBarOverlayToys
{
    public class CoreLogicTests
    {
        [Theory]
        [InlineData(5000f, 1000f)]    // Above max
        [InlineData(-100f, 10f)]      // Below min
        [InlineData(500f, 500f)]      // Within range
        public void AppSettings_ValidateAndSanitize_ShouldClampSensitivity(float input, float expected)
        {
            // Arrange
            var settings = new AppSettings { Sensitivity = input };
            
            // Act
            settings.ValidateAndSanitize();

            // Assert
            Assert.Equal(expected, settings.Sensitivity);
        }

        [Fact]
        public void AudioAnalyzer_RecalculateFftBins_ShouldHandleLargeBarCounts()
        {
            // Arrange
            var analyzer = new AudioAnalyzer();
            var settings = new AppSettings { ChannelBarCount = 256 }; // Max allowed
            
            // Act
            analyzer.RecalculateFftBins(settings);
            analyzer.InitializeMags(settings.ChannelBarCount * 2);

            // Assert
            Assert.Equal(512, analyzer.TargetMags.Length);
        }

        [Fact]
        public void AudioAnalyzer_FftBins_ShouldCoverFrequencyRange()
        {
            // Arrange
            var analyzer = new AudioAnalyzer();
            var settings = new AppSettings { ChannelBarCount = 10, MinFrequency = 100, MaxFrequency = 1000 };
            
            // Act
            analyzer.RecalculateFftBins(settings);
            
            var b1 = (int[]?)typeof(AudioAnalyzer).GetField("_fftB1", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(analyzer);
            var b2 = (int[]?)typeof(AudioAnalyzer).GetField("_fftB2", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(analyzer);

            // Assert
            Assert.NotNull(b1);
            Assert.NotNull(b2);
            // The last bin should end at a higher frequency index than the first bin starts
            Assert.True(b2.Last() > b1.First());
        }

        [Fact]
        public void VisualizerEngine_Update_ShouldInterpolateValues()
        {
            // Arrange
            var settings = new AppSettings { ChannelBarCount = 32, Smoothness = 0.5f };
            var engine = new VisualizerEngine(settings);
            
            // Initially all heights are 0
            Assert.All(engine.CurrentHeights, h => Assert.Equal(0, h));

            // Use reflection to set some mock magnitudes in the analyzer
            var analyzer = engine.AudioAnalyzer;
            double[] mockMags = new double[64];
            for (int i = 0; i < 64; i++) mockMags[i] = 0.5; // Set target to 50%
            
            typeof(AudioAnalyzer).GetProperty("TargetMags")?.SetValue(analyzer, mockMags);

            // Act: Run update multiple times
            // ActualHeight is passed to Update, let's say 100
            for (int i = 0; i < 5; i++)
            {
                engine.Update(1000, 100);
            }

            // Assert: Heights should have increased from 0 but not reached target immediately
            Assert.All(engine.CurrentHeights, h => Assert.True(h > 0 && h < 100));
        }

        [Fact]
        public void AppSettings_ValidateAndSanitize_ShouldInitializeGradientsIfEmpty()
        {
            // Arrange
            var settings = new AppSettings { CustomGradientStops = new List<CustomGradientStop>() };
            
            // Act
            settings.ValidateAndSanitize();

            // Assert
            Assert.NotEmpty(settings.CustomGradientStops);
            Assert.Equal(2, settings.CustomGradientStops.Count);
        }

        [Fact]
        public void Logger_LogInfo_ShouldNotThrow()
        {
            // Act & Assert
            var exception = Record.Exception(() => Logger.LogInfo("Unit Test Heartbeat"));
            Assert.Null(exception);
        }
    }
}
