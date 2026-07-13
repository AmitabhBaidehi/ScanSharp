using System.Windows;

namespace ScanSharp.UI.Views
{
    public partial class RuleSettingsWindow : Window
    {
        public RuleSettingsWindow()
        {
            InitializeComponent();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            // The command already saves, just close after success
            this.Close();
        }

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            var helpWindow = new HelpWindow(3); // index 3 is Custom Rules
            helpWindow.ShowDialog();
        }
    }
}
