using System.IO;
using System.Diagnostics;
using System.Collections.Concurrent;

namespace TaskBarOverlayToys
{
    public static class Logger
    {
        private static readonly string LogFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskBarOverlayToys");
        private static readonly string LogFilePath = Path.Combine(LogFolder, "app_log.txt");
        private static readonly ConcurrentQueue<string> _logQueue = new ConcurrentQueue<string>();
        private static readonly AutoResetEvent _hasItems = new AutoResetEvent(false);
        private static bool _disposed = false;

        static Logger()
        {
            // Background task to process logs without blocking the UI/Render thread
            Task.Run(() => ProcessLogs());
        }

        private static void ProcessLogs()
        {
            while (!_disposed || !_logQueue.IsEmpty)
            {
                _hasItems.WaitOne(1000);
                if (_logQueue.IsEmpty && _disposed) break;
                if (_logQueue.IsEmpty) continue;

                try
                {
                    if (!Directory.Exists(LogFolder)) Directory.CreateDirectory(LogFolder);
                    using (StreamWriter sw = new StreamWriter(LogFilePath, true))
                    {
                        while (_logQueue.TryDequeue(out string? msg))
                        {
                            sw.WriteLine(msg);
                        }
                    }
                }
                catch { /* Ignore disk errors to prevent crashing the app */ }
            }
        }

        public static void LogInfo(string msg) => Enqueue("INFO", msg);
        public static void LogWarning(string msg) => Enqueue("WARN", msg);
        public static void LogError(string msg, Exception? ex = null) 
            => Enqueue("ERROR", ex != null ? $"{msg} | EX: {ex.Message}" : msg);

        private static void Enqueue(string level, string msg)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{level}] {msg}";
            Debug.WriteLine(line);
            _logQueue.Enqueue(line);
            _hasItems.Set();
        }

        public static void Shutdown()
        {
            _disposed = true;
            _hasItems.Set();
        }
    }
}
