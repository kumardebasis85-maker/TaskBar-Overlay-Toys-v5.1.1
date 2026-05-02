# TaskBar Overlay Toys v5.1.1 🚀

A high-performance, visually stunning suite of desktop "toys" that live directly on your Windows taskbar. Built with .NET 9.0 and WPF, featuring real-time audio visualization and system resource monitoring with a modern Windows 11 aesthetic.

---

## ✨ Features

### 🎵 High-Fidelity Audio Visualizer
- **Zero-Allocation Engine**: Optimized for 60-120FPS rendering with minimal CPU impact.
- **Advanced DSP**: FFT analysis with Blackman-Harris windowing and psychoacoustic weighting.
- **Beat Detection**: Real-time spectral flux analysis for rhythmic pulsing effects.
- **GPU Accelerated**: Uses `StreamGeometry` and custom Bezier algorithms for silky-smooth visuals.
- **Multiple Styles**: Bars, Lasers, Ribbons, EKG, Nebula, and more.
- **Smart Positioning**: Snaps to Center, Left, or Right of the taskbar; supports manual dragging.

### 📊 System Resource Widget
- **Live Metrics**: Monitor CPU, GPU, RAM, Disk, and Network usage.
- **Organic Sparklines**: Smooth, animated history graphs for every metric.
- **Circuit Breaker Logic**: Robust hardware monitoring that won't crash your system if counters fail.
- **Fully Customizable**: Control fonts, colors, opacity, and refresh intervals.

### 🪟 Shell Integration
- **Deep Windows Integration**: Hooks into the taskbar using Win32 API for perfect anchoring.
- **Mica & Acrylic**: Full support for modern Windows 11 transparency effects.
- **Multi-Monitor Support**: Synchronized overlays across all connected displays.
- **Fullscreen Detection**: Automatically hides when you're gaming or presenting.

---

## 🛠️ Technology Stack
- **Framework**: .NET 9.0 (WPF)
- **Audio**: NAudio (WASAPI Loopback)
- **Math**: MathNet.Numerics (FFT)
- **Aesthetics**: Custom Windows 11 Styling (Mica/Acrylic/Segoe UI Variable)
- **Language**: C# 13

---

## 🚀 Getting Started

### Prerequisites
- Windows 10 (19041+) or Windows 11
- (Optional) .NET 9.0 Runtime (The portable version includes everything needed!)

### Installation
1. Download the latest **Single Portable EXE** (`TaskBarOverlayToys.exe`) from the [Releases](https://github.com/) page.
2. Run the application. No installation is required.
3. All settings and logs are saved to your `%LocalAppData%\TaskBarOverlayToys` folder, keeping your application directory clean.
4. Right-click the **Tray Icon** (Taskbar Toy) to open Settings.

---

## 📸 Screenshots
*(Add your screenshots here to show off the beautiful visuals!)*

---

## 📜 License
This project is licensed under the **MIT License** - see the [LICENSE](LICENSE) file for details.

## 🤝 Contributing
Contributions are welcome! Feel free to open an issue or submit a pull request.

---
*Created with ❤️ for the Windows enthusiast community.*
