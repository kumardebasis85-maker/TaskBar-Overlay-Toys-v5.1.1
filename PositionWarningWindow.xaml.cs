using System.Windows;
using System.Windows.Input;

namespace TaskBarOverlayToys
{
    public partial class PositionWarningWindow : Window
    {
        public PositionWarningWindow()
        {
            InitializeComponent();
            this.MouseLeftButtonDown += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        }

        private void Close_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
        }
    }
}
