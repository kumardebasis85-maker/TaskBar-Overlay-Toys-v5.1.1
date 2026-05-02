using System.Diagnostics;
using System.IO;
using Application = System.Windows.Application;

namespace TaskBarOverlayToys
{
    public class TrayIconManager : IDisposable
    {
        private NotifyIcon? _notifyIcon;
        private readonly MainWindow _parent;
        private bool _disposed = false;

        public TrayIconManager(MainWindow parent)
        {
            _parent = parent;
            SetupTrayIcon();
        }

        private void SetupTrayIcon()
        {
            System.Drawing.Icon? icon = null;
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule?.FileName ?? "";
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
                }
            }
            catch { }

            if (icon == null) icon = System.Drawing.SystemIcons.Application;

            _notifyIcon = new NotifyIcon { Icon = icon, Visible = true, Text = "TaskBar Overlay Toys" };
            
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                BackColor = System.Drawing.Color.FromArgb(32, 32, 32),
                ForeColor = System.Drawing.Color.White,
                ShowImageMargin = false
            };

            var settingsItem = new ToolStripMenuItem("Settings", null, (s, e) => _parent.ShowSettings());
            var exitItem = new ToolStripMenuItem("Exit", null, (s, e) => Application.Current.Shutdown());
            settingsItem.Padding = exitItem.Padding = new Padding(10, 5, 10, 5);

            menu.Items.Add(settingsItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.DoubleClick += (s, e) => _parent.ShowSettings();
        }

        public void UpdateIcon(System.Drawing.Icon icon)
        {
            if (_notifyIcon != null) _notifyIcon.Icon = icon;
        }

        public void Dispose()
        {
            if (!_disposed)
            {
                _notifyIcon?.Dispose();
                _disposed = true;
            }
        }

        private class DarkMenuRenderer : ToolStripProfessionalRenderer
        {
            public DarkMenuRenderer() : base(new ModernColorTable()) { }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (e.Item.Selected)
                {
                    using var b = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(64, 64, 64));
                    e.Graphics.FillRectangle(b, new System.Drawing.Rectangle(0, 0, e.Item.Width, e.Item.Height));
                }
            }
        }

        private class ModernColorTable : ProfessionalColorTable
        {
            public override System.Drawing.Color MenuBorder => System.Drawing.Color.FromArgb(45, 45, 45);
            public override System.Drawing.Color ToolStripDropDownBackground => System.Drawing.Color.FromArgb(32, 32, 32);
            public override System.Drawing.Color SeparatorDark => System.Drawing.Color.FromArgb(60, 60, 60);
            public override System.Drawing.Color SeparatorLight => System.Drawing.Color.Transparent;
        }
    }
}
