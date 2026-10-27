using ScanSharp.Core.Models;
using ScanSharp.UI.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace ScanSharp.UI.Views
{
    public partial class SPMigrationRuleSettingsWindow : Window
    {
        public SPMigrationRuleSettingsWindow()
        {
            InitializeComponent();

            if (DataContext is SPMigrationRuleSettingsViewModel vm)
            {
                vm.RequestClose += () => DialogResult = true;
                vm.RequestEditRule += OnRequestEditRule;
            }
        }

        private bool OnRequestEditRule(SPMigrationRuleModel model)
        {
            var dlg = new SPMigrationRuleEditWindow(model);
            dlg.Owner = this;
            return dlg.ShowDialog() == true;
        }

        private void OnEditRuleClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is SPMigrationRuleItemViewModel item)
            {
                if (DataContext is SPMigrationRuleSettingsViewModel vm)
                {
                    vm.SelectedRule = item;
                    vm.EditRuleCommand.Execute(null);
                }
            }
        }

        private void OnDeleteRuleClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.DataContext is SPMigrationRuleItemViewModel item)
            {
                if (DataContext is SPMigrationRuleSettingsViewModel vm)
                {
                    vm.SelectedRule = item;
                    vm.DeleteRuleCommand.Execute(null);
                }
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
