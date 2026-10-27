using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using ScanSharp.UI.ViewModels;
using System.Windows;

namespace ScanSharp.UI.Views
{
    public partial class SharePointMigrationWindow : Window
    {
        public SharePointMigrationWindow()
        {
            InitializeComponent();

            if (DataContext is SharePointMigrationViewModel vm)
            {
                vm.AnalysisCompleted += OnAnalysisCompleted;
            }
        }

        private void OnAnalysisCompleted(SPMigrationAnalysisResult result)
        {
            Dispatcher.Invoke(() =>
            {
                var dashboard = new SPMigrationDashboardWindow(result);
                dashboard.Owner = this;
                dashboard.ShowDialog();
            });
        }

        private void OnRuleSettingsClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SPMigrationRuleSettingsWindow();
            dlg.Owner = this;
            dlg.ShowDialog();
        }
    }
}
