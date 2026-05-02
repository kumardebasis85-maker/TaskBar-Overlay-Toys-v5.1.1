using System.Windows;
using System.Windows.Input;

namespace TaskBarOverlayToys
{
    public partial class ModernDialog : Window
    {
        public bool Result { get; private set; } = false;

        public ModernDialog(Window owner, string message)
        {
            InitializeComponent();
            this.Owner = owner;
            MessageText.Text = message;
            this.MouseLeftButtonDown += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            Result = true;
            this.Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            Result = false;
            this.Close();
        }
    }
}
