using System.Windows;
using ScanSharp.UI.ViewModels;

namespace ScanSharp.UI.Views
{
    public partial class ScanResultsWindow : Window
    {
        public ScanResultsWindow(ScanResultsViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void NewScan_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = new MainWindow();
            mainWindow.Show();
            this.Close();
        }
    }
}
