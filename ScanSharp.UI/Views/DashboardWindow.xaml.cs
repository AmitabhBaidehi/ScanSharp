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

        private void Card_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement elem && elem.DataContext is DashboardCardModel card)
            {
                if (card.Title == "Score" || card.Title == "Issues")
                {
                    var message = 
                        "ScanSharp Score & Grading Criteria\n" +
                        "=================================\n\n" +
                        "Grading Scale:\n" +
                        "  A (90.0% - 100.0%) : Excellent Quality\n" +
                        "  B (80.0% - 89.9%)  : Good Quality\n" +
                        "  C (70.0% - 79.9%)  : Acceptable Code\n" +
                        "  D (60.0% - 69.9%)  : Needs Refactoring\n" +
                        "  F (Below 60.0%)     : Critical Quality Issues\n\n" +
                        "How is the score calculated?\n" +
                        "  The score starts at 100.0% and is penalized based on active violations normalized by the total file count:\n" +
                        "  Score = 100 - (Weighted Penalty / Total Files * 10)\n\n" +
                        "Severity Penalty Weights:\n" +
                        "  • Critical (Security checks) = 10 points\n" +
                        "  • High (Performance, memory leaks) = 6 points\n" +
                        "  • Medium (SOLID principles) = 3 points\n" +
                        "  • Low (Naming, casing style) = 1 point\n\n" +
                        "How to improve your score / fix these issues?\n" +
                        "  1. Open the 'Scan Results' window (displays alongside this dashboard).\n" +
                        "  2. Review the list of issues and read the 'Suggested Fix' column.\n" +
                        "  3. Refactor your code following the suggestions.\n" +
                        "  4. If a violation is a false positive or intentional, you can suppress it:\n" +
                        "     - Add '// scansharp:disable RULE_ID' inline comment before the code.\n" +
                        "     - Create a '.scansharprc' JSON file in the project root to exclude files.";

                    MessageBox.Show(this, message, "Score & Resolution Help", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    var message =
                        $"{card.Title} Details & Guidance\n" +
                        "===========================\n\n" +
                        $"Metric: {card.Title}\n" +
                        $"Value: {card.Value}\n" +
                        $"Context: {card.Subtitle}\n\n" +
                        "Guidance:\n" +
                        "  This value represents code structures analyzed by the Roslyn compiler during the scan.\n" +
                        "  To clean up and optimize your codebase, locate unused types or redundant helper classes and refactor them.\n" +
                        "  You can view detailed insights, SOLID metrics, and class hierarchy diagrams in the reports.";

                    MessageBox.Show(this, message, $"{card.Title} Guidance", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }
    }
}
