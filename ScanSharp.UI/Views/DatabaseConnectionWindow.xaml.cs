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
        /// Instantiates a new DatabaseConnectionWindow and hooks ViewModel password updates.
        /// </summary>
        public DatabaseConnectionWindow()
        {
            InitializeComponent();
            var vm = new DatabaseConnectionViewModel();
            DataContext = vm;

            // Sync PasswordBox from ViewModel (e.g. when connection profile is loaded)
            vm.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(DatabaseConnectionViewModel.Password))
                {
                    // Avoid triggering events back and forth
                    if (DbPasswordBox.Password != vm.Password)
                    {
                        DbPasswordBox.Password = vm.Password ?? string.Empty;
                    }
                }
            };
        }

        private void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is DatabaseConnectionViewModel vm)
            {
                vm.Password = DbPasswordBox.Password;
                if (vm.ConnectCommand.CanExecute(null))
                {
                    vm.ConnectCommand.Execute(null);
                }
            }
        }
    }
}
