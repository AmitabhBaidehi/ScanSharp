using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using ScanSharp.UI.ViewModels;
using System;
using System.Windows;

namespace ScanSharp.UI.Views
{
    public partial class DashboardWindow : Window
    {
        private readonly DashboardViewModel _viewModel;

        public DashboardWindow(ScanResult result, SolutionDesignModel designModel = null, CodebaseInsightsModel insightsModel = null)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));

            InitializeComponent();
            _viewModel = new DashboardViewModel(result, designModel, insightsModel);
            DataContext = _viewModel;
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            await _viewModel.InitializeAsync();
        }
    }
}
