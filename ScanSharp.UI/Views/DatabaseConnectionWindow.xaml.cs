using ScanSharp.UI.ViewModels;
using System;
using System.Windows;

namespace ScanSharp.UI.Views
{
    /// <summary>
    /// Interaction logic for DatabaseConnectionWindow.xaml
    /// </summary>
    public partial class DatabaseConnectionWindow : Window
    {
        /// <summary>
        /// Instantiates a new DatabaseConnectionWindow and hooks ViewModel profile updates.
        /// </summary>
        public string CurrentConnectionString
        {
            get
            {
                if (DataContext is DatabaseConnectionViewModel vm && vm.IsConnected && vm.LoadedSchema != null)
                {
                    var connBuilder = new System.Data.SqlClient.SqlConnectionStringBuilder(vm.GetSessionConnectionString())
                    {
                        InitialCatalog = vm.LoadedSchema.DatabaseName
                    };
                    return connBuilder.ConnectionString;
                }
                return null;
            }
        }

        public DatabaseConnectionWindow()
        {
            InitializeComponent();
            var vm = new DatabaseConnectionViewModel();
            DataContext = vm;

            // Sync PasswordBox from ViewModel only when profile selection changes
            vm.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(DatabaseConnectionViewModel.SelectedProfile))
                {
                    if (vm.SelectedProfile != null && !vm.SelectedProfile.UseWindowsAuth)
                    {
                        DbPasswordBox.Password = vm.GetDecryptedPasswordOfSelectedProfile() ?? string.Empty;
                    }
                    else
                    {
                        DbPasswordBox.Password = string.Empty;
                    }
                }
            };
        }

        private void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is DatabaseConnectionViewModel vm)
            {
                if (vm.ConnectCommand.CanExecute(DbPasswordBox.Password))
                {
                    vm.ConnectCommand.Execute(DbPasswordBox.Password);
                }
            }
        }
    }
}
