using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Net.NetworkInformation;

namespace TaskBarOverlayToys
{
    public class ResourceMonitorService : IDisposable
    {
        private PeriodicTimer? _periodicTimer;
        private CancellationTokenSource _cts = new CancellationTokenSource();
        private PerformanceCounter? _diskReadCounter;
        private PerformanceCounter? _diskWriteCounter;
        private List<PerformanceCounter> _gpuCounters = new List<PerformanceCounter>();
        private NetworkInterface? _cachedInterface;
        
        // Network state tracking
        private long _lastNetSent = -1;
        private long _lastNetRecv = -1;
        private DateTime _lastNetTime = DateTime.MinValue;

        // Kernel-level CPU tracking fields
        private Win32Helper.FILETIME _prevIdleTime;
        private Win32Helper.FILETIME _prevKernelTime;
        private Win32Helper.FILETIME _prevUserTime;

        private bool _isInitialized = false;
        private long _totalMemoryBytes = 0;
        private AppSettings? _settings;
        private bool _disposed = false;
        private readonly object _historyLock = new object();
        
        // Circuit Breaker State
        private int _gpuErrorCount = 0;
        private int _diskErrorCount = 0;
        private bool _isGpuFaulted = false;
        private bool _isDiskFaulted = false;
        private DateTime _nextGpuRetry = DateTime.MinValue;
        private DateTime _nextDiskRetry = DateTime.MinValue;
        private int _gpuRetryBackoffSec = 5;
        private int _diskRetryBackoffSec = 5;

        public float CpuUsage { get; private set; }
        public float RamUsage { get; private set; } // GB used
        public float RamPercent { get; private set; } // % used
        public float GpuUsage { get; private set; }
        public float DiskUsage { get; private set; }
        public float UploadSpeed { get; private set; } // Bytes/sec
        public float DownloadSpeed { get; private set; } // Bytes/sec

        // History for Sparklines (normalized 0-1)
        public Queue<float> CpuHistory { get; } = new Queue<float>(Enumerable.Repeat(0f, 30));
        public Queue<float> GpuHistory { get; } = new Queue<float>(Enumerable.Repeat(0f, 30));
        public Queue<float> RamHistory { get; } = new Queue<float>(Enumerable.Repeat(0f, 30));
        public Queue<float> DiskHistory { get; } = new Queue<float>(Enumerable.Repeat(0f, 30));
        public Queue<float> NetUpHistory { get; } = new Queue<float>(Enumerable.Repeat(0f, 30));
        public Queue<float> NetDlHistory { get; } = new Queue<float>(Enumerable.Repeat(0f, 30));

        private float _maxNetUp = 1024 * 1024; // Start with 1MB/s as reference
        private float _maxNetDl = 1024 * 1024;
        private float _maxDisk = 1024 * 1024;

        public event Action? ValuesUpdated;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX() { this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        public ResourceMonitorService(double intervalSeconds, AppSettings settings, bool delayStartup = false)
        {
            _settings = settings;
            double intervalMs = Math.Clamp(intervalSeconds * 1000, 100, 5000);
            _periodicTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs));
            
            Task.Run(async () => {
                if (delayStartup) await Task.Delay(5000);
                InitializeCounters();
                UpdateValues(); // Initial immediate sample
                await RunMonitoringLoop();
            });
        }

        private async Task RunMonitoringLoop()
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    var currentTimer = _periodicTimer;
                    if (currentTimer == null)
                    {
                        await Task.Delay(100, _cts.Token);
                        continue;
                    }

                    try
                    {
                        if (await currentTimer.WaitForNextTickAsync(_cts.Token))
                        {
                            if (!_isInitialized || _disposed) continue;
                            UpdateValues();
                        }
                    }
                    catch (OperationCanceledException) { break; }
                }
            }
            catch (Exception ex) { Logger.LogError("ResourceMonitor Loop Fatal Error", ex); }
        }

        public async void RefreshHardware()
        {
            _isInitialized = false;
            await Task.Run(() => InitializeCounters());
        }

        private void InitializeCounters(bool gpuOnly = false, bool diskOnly = false)
        {
            if (_disposed) return;
            try
            {
                bool initAll = !gpuOnly && !diskOnly;

                if (initAll || gpuOnly)
                {
                    lock (_gpuCounters)
                    {
                        var counters = _gpuCounters.ToArray();
                        _gpuCounters.Clear();
                        foreach (var c in counters)
                        {
                            try { c.Dispose(); } catch { }
                        }
                    }
                    _isGpuFaulted = false;
                    _gpuErrorCount = 0;
                }

                if (initAll || diskOnly)
                {
                    _diskReadCounter?.Dispose();
                    _diskWriteCounter?.Dispose();
                    _isDiskFaulted = false;
                    _diskErrorCount = 0;
                }

                if (initAll)
                {
                    Win32Helper.GetSystemTimes(out _prevIdleTime, out _prevKernelTime, out _prevUserTime);
                    var memStatus = new MEMORYSTATUSEX();
                    if (GlobalMemoryStatusEx(memStatus)) _totalMemoryBytes = (long)memStatus.ullTotalPhys;
                }

                if (initAll || diskOnly)
                {
                    try 
                    { 
                        _diskReadCounter = new PerformanceCounter("LogicalDisk", "Disk Read Bytes/sec", "C:"); 
                        _diskWriteCounter = new PerformanceCounter("LogicalDisk", "Disk Write Bytes/sec", "C:"); 
                    }
                    catch 
                    { 
                        try
                        {
                            _diskReadCounter = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "0 C:"); 
                            _diskWriteCounter = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "0 C:"); 
                        }
                        catch
                        {
                            _diskReadCounter = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total"); 
                            _diskWriteCounter = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total"); 
                        }
                    }
                }

                if (initAll || gpuOnly)
                {
                    try
                    {
                        if (PerformanceCounterCategory.Exists("GPU Engine"))
                        {
                            var category = new PerformanceCounterCategory("GPU Engine");
                            var instances = category.GetInstanceNames();
                            var engines3D = instances.Where(i => i.EndsWith("engtype_3D")).ToList();
                            lock (_gpuCounters)
                            {
                                foreach (var instance in engines3D)
                                {
                                    _gpuCounters.Add(new PerformanceCounter("GPU Engine", "Utilization Percentage", instance));
                                }
                            }
                        }
                        else
                        {
                            Logger.LogWarning("GPU Engine performance counters not found.");
                            _isGpuFaulted = true;
                        }
                    } catch (Exception ex) { Logger.LogError("ResourceMonitor GPU Init Error", ex); _isGpuFaulted = true; }
                }

                if (initAll)
                {
                    UpdateNetworkUsage();
                    _isInitialized = true;
                }
            }
            catch (Exception ex) { Logger.LogError("ResourceMonitor: Initialization error", ex); _isInitialized = true; }
        }

        private void UpdateNetworkUsage()
        {
            try
            {
                long totalSent = 0;
                long totalRecv = 0;
                var now = DateTime.Now;

                if (_cachedInterface == null || _cachedInterface.OperationalStatus != OperationalStatus.Up)
                {
                    var allInterfaces = NetworkInterface.GetAllNetworkInterfaces()
                        .Where(i => i.OperationalStatus == OperationalStatus.Up && i.NetworkInterfaceType != NetworkInterfaceType.Loopback);

                    if (_settings?.NetworkSelectionMode == "Custom" && !string.IsNullOrEmpty(_settings.SelectedNetworkInstance))
                    {
                        _cachedInterface = allInterfaces.FirstOrDefault(i => 
                            i.Description.Equals(_settings.SelectedNetworkInstance, StringComparison.OrdinalIgnoreCase) ||
                            i.Name.Equals(_settings.SelectedNetworkInstance, StringComparison.OrdinalIgnoreCase));
                    }
                    else
                    {
                        _cachedInterface = allInterfaces
                            .Where(ni => ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                            .Where(ni => {
                                string desc = ni.Description.ToLower();
                                return !desc.Contains("hyper-v") && !desc.Contains("virtualbox") && 
                                       !desc.Contains("vmware") && !desc.Contains("pseudo") &&
                                       !desc.Contains("virtual adapter") && !desc.Contains("filter");
                            })
                            .OrderByDescending(ni => ni.GetIPProperties().GatewayAddresses.Any())
                            .ThenByDescending(ni => ni.GetIPStatistics().BytesReceived + ni.GetIPStatistics().BytesSent)
                            .FirstOrDefault();
                    }
                }

                if (_cachedInterface != null)
                {
                    var stats = _cachedInterface.GetIPStatistics();
                    totalSent = stats.BytesSent;
                    totalRecv = stats.BytesReceived;
                }

                if (_lastNetTime != DateTime.MinValue)
                {
                    double elapsed = (now - _lastNetTime).TotalSeconds;
                    if (elapsed > 0)
                    {
                        long sentDelta = totalSent - _lastNetSent;
                        long recvDelta = totalRecv - _lastNetRecv;
                        if (sentDelta >= 0) UploadSpeed = (float)(sentDelta / elapsed);
                        if (recvDelta >= 0) DownloadSpeed = (float)(recvDelta / elapsed);
                    }
                }

                _lastNetSent = totalSent;
                _lastNetRecv = totalRecv;
                _lastNetTime = now;
            }
            catch { _cachedInterface = null; }
        }

        private void UpdateValues()
        {
            try
            {
                UpdateCpuUsage();
                UpdateRamUsage();
                UpdateDiskAndGpuUsage();
                UpdateNetworkUsage();

                UpdateHistory(CpuHistory, CpuUsage / 100f);
                UpdateHistory(GpuHistory, GpuUsage / 100f);
                UpdateHistory(RamHistory, RamPercent / 100f);
                
                _maxDisk = Math.Max(_maxDisk, DiskUsage);
                UpdateHistory(DiskHistory, DiskUsage / Math.Max(1, _maxDisk));
                
                _maxNetUp = Math.Max(_maxNetUp, UploadSpeed); 
                _maxNetDl = Math.Max(_maxNetDl, DownloadSpeed);
                UpdateHistory(NetUpHistory, UploadSpeed / Math.Max(1, _maxNetUp));
                UpdateHistory(NetDlHistory, DownloadSpeed / Math.Max(1, _maxNetDl));

                ValuesUpdated?.Invoke();
            }
            catch (Exception ex) { Logger.LogError("ResourceMonitor Update Error", ex); }
        }

        private void UpdateCpuUsage()
        {
            if (Win32Helper.GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
            {
                ulong idleDiff = idleTime.ToTicks() - _prevIdleTime.ToTicks();
                ulong kernelDiff = kernelTime.ToTicks() - _prevKernelTime.ToTicks();
                ulong userDiff = userTime.ToTicks() - _prevUserTime.ToTicks();
                ulong totalDiff = kernelDiff + userDiff;
                if (totalDiff > 0) CpuUsage = (float)(100.0 - (idleDiff * 100.0 / totalDiff));
                _prevIdleTime = idleTime; _prevKernelTime = kernelTime; _prevUserTime = userTime;
            }
        }

        private void UpdateRamUsage()
        {
            var memStatus = new MEMORYSTATUSEX();
            if (GlobalMemoryStatusEx(memStatus))
            {
                RamPercent = memStatus.dwMemoryLoad;
                float totalGB = memStatus.ullTotalPhys / (1024f * 1024f * 1024f);
                RamUsage = totalGB * (RamPercent / 100f);
            }
        }

        private void UpdateDiskAndGpuUsage()
        {
            DateTime now = DateTime.Now;

            // Handle Disk Circuit Breaker
            if (_isDiskFaulted)
            {
                if (now > _nextDiskRetry) InitializeCounters(diskOnly: true);
                else DiskUsage = 0;
            }
            else
            {
                try
                {
                    float r = _diskReadCounter?.NextValue() ?? 0;
                    float w = _diskWriteCounter?.NextValue() ?? 0;
                    DiskUsage = r + w;
                    _diskErrorCount = 0;
                }
                catch
                {
                    _diskErrorCount++;
                    if (_diskErrorCount > 5)
                    {
                        _isDiskFaulted = true;
                        _nextDiskRetry = now.AddSeconds(_diskRetryBackoffSec);
                        _diskRetryBackoffSec = Math.Min(_diskRetryBackoffSec * 2, 300); // Max 5 min backoff
                        Logger.LogWarning($"Disk performance counters faulted. Retrying in {_diskRetryBackoffSec}s.");
                    }
                }
            }

            // Handle GPU Circuit Breaker
            if (_isGpuFaulted)
            {
                if (now > _nextGpuRetry) InitializeCounters(gpuOnly: true);
                else GpuUsage = 0;
            }
            else
            {
                try
                {
                    float maxGpu = 0;
                    lock (_gpuCounters)
                    {
                        if (_gpuCounters.Count > 0)
                        {
                            foreach (var c in _gpuCounters)
                            {
                                try { float val = c.NextValue(); if (val > maxGpu) maxGpu = val; } catch { }
                            }
                        }
                    }
                    GpuUsage = Math.Clamp(maxGpu, 0, 100f);
                    _gpuErrorCount = 0;
                }
                catch
                {
                    _gpuErrorCount++;
                    if (_gpuErrorCount > 5)
                    {
                        _isGpuFaulted = true;
                        _nextGpuRetry = now.AddSeconds(_gpuRetryBackoffSec);
                        _gpuRetryBackoffSec = Math.Min(_gpuRetryBackoffSec * 2, 300);
                        Logger.LogWarning($"GPU performance counters faulted. Retrying in {_gpuRetryBackoffSec}s.");
                    }
                }
            }
        }

        public class GpuInfo
        {
            public string Name { get; set; } = "Unknown GPU";
            public bool IsDedicated { get; set; }
            public long DedicatedMemoryBytes { get; set; }
            public string? Luid { get; set; }
        }

        public List<GpuInfo> GetDetailedGpuInfo()
        {
            var gpus = new List<GpuInfo>();
            try
            {
                Guid factoryGuid = Guid.Parse("7b7166ec-21c7-44ae-b21a-c9ae321ae369");
                if (Win32Helper.CreateDXGIFactory(ref factoryGuid, out IntPtr pFactory) == 0)
                {
                    var factory = (Win32Helper.IDXGIFactory)Marshal.GetObjectForIUnknown(pFactory);
                    uint i = 0;
                    while (factory.EnumAdapters(i++, out IntPtr pAdapter) == 0)
                    {
                        var adapter = (Win32Helper.IDXGIAdapter)Marshal.GetObjectForIUnknown(pAdapter);
                        if (adapter.GetDesc(out var desc) == 0)
                        {
                            gpus.Add(new GpuInfo
                            {
                                Name = desc.Description,
                                DedicatedMemoryBytes = (long)desc.DedicatedVideoMemory,
                                Luid = desc.AdapterLuid.ToString(),
                                IsDedicated = (long)desc.DedicatedVideoMemory > 512 * 1024 * 1024
                            });
                        }
                        Marshal.Release(pAdapter);
                    }
                    Marshal.Release(pFactory);
                }
            }
            catch (Exception ex) { Logger.LogError("ResourceMonitor DXGI GPU Info Error", ex); }
            if (gpus.Count == 0) gpus.Add(new GpuInfo { Name = "Display Adapter" });
            return gpus;
        }

        public List<string> GetGpuInstances()
        {
            try
            {
                if (!PerformanceCounterCategory.Exists("GPU Engine")) return new List<string>();
                var category = new PerformanceCounterCategory("GPU Engine");
                return category.GetInstanceNames()
                    .Select(i => {
                        var parts = i.Split('_');
                        int luidIdx = Array.IndexOf(parts, "luid");
                        if (luidIdx != -1 && luidIdx + 2 < parts.Length)
                            return parts[luidIdx + 1] + "_" + parts[luidIdx + 2];
                        return i.Split('_')[0];
                    })
                    .Distinct()
                    .ToList();
            }
            catch (Exception ex) { Logger.LogError("ResourceMonitor GPU Instances Error", ex); return new List<string>(); }
        }

        public List<string> GetNetworkInstances()
        {
            try
            {
                var category = new PerformanceCounterCategory("Network Interface");
                return category.GetInstanceNames().ToList();
            }
            catch (Exception ex) { Logger.LogError("ResourceMonitor Network Instances Error", ex); return new List<string>(); }
        }

        private void UpdateHistory(Queue<float> queue, float value)
        {
            lock (_historyLock)
            {
                queue.Enqueue(Math.Clamp(value, 0, 1));
                if (queue.Count > 30) queue.Dequeue();
            }
        }

        public float[] GetHistory(Queue<float> queue)
        {
            lock (_historyLock) { return queue.ToArray(); }
        }

        public void UpdateInterval(double seconds)
        {
            double ms = Math.Max(100, seconds * 1000);
            var oldTimer = _periodicTimer;
            _periodicTimer = new PeriodicTimer(TimeSpan.FromMilliseconds(ms));
            oldTimer?.Dispose();
        }

        public void Stop() => Dispose();

        public void Dispose()
        {
            if (!_disposed)
            {
                _disposed = true;
                _cts.Cancel();
                _periodicTimer?.Dispose();
                _cts.Dispose();
                _diskReadCounter?.Dispose();
                _diskWriteCounter?.Dispose();
                
                lock (_gpuCounters)
                {
                    var counters = _gpuCounters.ToArray();
                    _gpuCounters.Clear();
                    foreach (var c in counters)
                    {
                        try { c.Dispose(); } catch { }
                    }
                }
            }
        }
    }
}
