namespace TaskBarOverlayToys
{
    public class SecondaryWindowManager
    {
        private readonly MainWindow _primary;
        private readonly List<SecondaryOverlayWindow> _secondaryWindows = new();

        public SecondaryWindowManager(MainWindow primary)
        {
            _primary = primary;
        }

        public void SynchronizeTaskbars(WindowManagementService windowManager)
        {
            var allTaskbars = windowManager.GetAllTaskbars();
            IntPtr primaryTaskbar = Win32Helper.FindWindow("Shell_TrayWnd", null);
            var secondaryTaskbars = allTaskbars.Where(h => h != primaryTaskbar).ToList();

            // Track which handles we've processed this time
            var activeHandles = new HashSet<IntPtr>();

            foreach (var hTray in secondaryTaskbars)
            {
                activeHandles.Add(hTray);
                // If we don't have a window for this taskbar, create one
                if (!_secondaryWindows.Any(sw => sw.TargetTaskbar == hTray))
                {
                    var sw = new SecondaryOverlayWindow(_primary, hTray);
                    sw.Show();
                    _secondaryWindows.Add(sw);
                }
                else
                {
                    // Update existing window position
                    var existing = _secondaryWindows.First(sw => sw.TargetTaskbar == hTray);
                    existing.UpdatePosition();
                }
            }

            // Remove windows for taskbars that no longer exist
            for (int i = _secondaryWindows.Count - 1; i >= 0; i--)
            {
                if (!activeHandles.Contains(_secondaryWindows[i].TargetTaskbar))
                {
                    _secondaryWindows[i].Close();
                    _secondaryWindows.RemoveAt(i);
                }
            }
        }

        public void UpdatePositions()
        {
            foreach (var sw in _secondaryWindows) sw.UpdatePosition();
        }

        public void ApplyWindowLock()
        {
            foreach (var sw in _secondaryWindows) sw.ApplyWindowLock();
        }

        public void UpdateVisuals()
        {
            foreach (var sw in _secondaryWindows) sw.UpdateVisuals();
        }

        public void CloseAll()
        {
            foreach (var sw in _secondaryWindows) sw.Close();
            _secondaryWindows.Clear();
        }
    }
}
