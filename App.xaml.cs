using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Controls;

namespace TaskBarOverlayToys
{
    public partial class App : System.Windows.Application
    {
        private static Mutex? _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            string appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskBarOverlayToys");
            if (!Directory.Exists(appDataPath)) Directory.CreateDirectory(appDataPath);

            // Global Exception Handlers
            AppDomain.CurrentDomain.UnhandledException += (s, ex) => {
                try { System.IO.File.WriteAllText(Path.Combine(appDataPath, "crash_log.txt"), ex.ExceptionObject.ToString()); } catch { }
                System.Windows.MessageBox.Show("A critical error occurred. See crash_log.txt in AppData for details.\n\n" + ex.ExceptionObject.ToString(), "Critical Error");
            };

            this.DispatcherUnhandledException += (s, ex) => {
                try { System.IO.File.WriteAllText(Path.Combine(appDataPath, "ui_crash_log.txt"), ex.Exception.ToString()); } catch { }
                System.Windows.MessageBox.Show("A UI error occurred. See ui_crash_log.txt in AppData for details.\n\n" + ex.Exception.Message, "UI Error");
                ex.Handled = true;
            };

            Logger.LogInfo("Application v5.1.1 Starting...");

            // Force the app to use Hardware Acceleration Tier
            RenderOptions.ProcessRenderMode = RenderMode.Default;

            bool createdNew;
            _mutex = new Mutex(true, "TaskBarOverlayToys-SingleInstance-Mutex", out createdNew);

            if (!createdNew)
            {
                ShowAlreadyRunningMessage();
                Shutdown();
                return;
            }

            base.OnStartup(e);
        }

        private void ShowAlreadyRunningMessage()
        {
            Window win = new Window
            {
                Title = "Already Running",
                Width = 400,
                Height = 200,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = System.Windows.Media.Brushes.Transparent,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Topmost = true,
                ShowInTaskbar = true
            };

            Border border = new Border
            {
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x0F, 0x0F, 0x0F)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x2A, 0x2A)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(30)
            };

            StackPanel stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };

            TextBlock header = new TextBlock
            {
                Text = "ALREADY RUNNING",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x00, 0xE5, 0xFF)),
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15)
            };

            TextBlock msg = new TextBlock
            {
                Text = "The application is already running.\nPlease check your system tray or taskbar.",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 25)
            };

            System.Windows.Controls.Button btn = new System.Windows.Controls.Button
            {
                Content = "OK",
                Width = 120,
                Height = 40,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1A, 0x1A, 0x1A)),
                Foreground = System.Windows.Media.Brushes.White,
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x2A, 0x2A, 0x2A)),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontWeight = FontWeights.SemiBold
            };

            // Modern Button Template
            ControlTemplate template = new ControlTemplate(typeof(System.Windows.Controls.Button));
            FrameworkElementFactory borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "border";
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BorderBrushProperty));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, System.Windows.HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(presenter);
            template.VisualTree = borderFactory;

            Trigger mouseOver = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            mouseOver.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x25, 0x25, 0x25)), "border"));
            mouseOver.Setters.Add(new Setter(Border.BorderBrushProperty, new SolidColorBrush(System.Windows.Media.Color.FromRgb(0x44, 0x44, 0x44)), "border"));
            template.Triggers.Add(mouseOver);

            btn.Template = template;
            btn.Click += (s, ev) => win.Close();

            // Allow dragging the window
            border.MouseLeftButtonDown += (s, ev) => { try { win.DragMove(); } catch { } };

            stack.Children.Add(header);
            stack.Children.Add(msg);
            stack.Children.Add(btn);
            border.Child = stack;
            win.Content = border;

            win.ShowDialog();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_mutex != null)
            {
                try { _mutex.ReleaseMutex(); } catch { }
                _mutex.Dispose();
            }
            base.OnExit(e);
        }
    }
}
