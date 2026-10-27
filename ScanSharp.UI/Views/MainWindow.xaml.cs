using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ScanSharp.Core.Services;

namespace ScanSharp.UI.Views
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly ITutorialSettingsService _settingsService = new TutorialSettingsService();
        private readonly string _appDataPath = @"C:\Users\abaid\.gemini\antigravity";

        private class TourStep
        {
            public string TargetName { get; set; }
            public string Title { get; set; }
            public string Text { get; set; }
        }

        private readonly List<TourStep> _tourSteps = new List<TourStep>
        {
            new TourStep 
            { 
                TargetName = "BrowseFolderPanel", 
                Title = "Step 1: Select Workspace", 
                Text = "Start here by selecting a project folder, or simply drag and drop your project directory directly into the window." 
            },
            new TourStep 
            { 
                TargetName = "StartScanBtn", 
                Title = "Step 2: Start Scan", 
                Text = "Click here to run static analysis on the loaded C#, JS, or HTML source files to identify quality violations." 
            },
            new TourStep 
            { 
                TargetName = "DbAnalyzerBtn", 
                Title = "Step 3: Database Analyzer", 
                Text = "Or click here to connect to a SQL Server database to browse schemas, relationships, and scan routines for T-SQL quality patterns." 
            },
            new TourStep 
            { 
                TargetName = "RuleSettingsBtn", 
                Title = "Step 4: Rule Settings", 
                Text = "Manage active scan rules, check descriptions, or customize your analysis profiles here." 
            },
            new TourStep 
            { 
                TargetName = "HelpBtn", 
                Title = "Step 5: Help & Docs", 
                Text = "Access detailed user guides, offline capability documentation, and FAQs whenever you need support." 
            }
        };

        private int _currentStepIndex = -1;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            // Auto-offer the tour on the first application startup
            if (!_settingsService.HasSeenTour(_appDataPath))
            {
                var result = MessageBox.Show(
                    this, 
                    "Welcome to ScanSharp! Would you like to take a quick 2-minute tour of the main features?", 
                    "Welcome Tour", 
                    MessageBoxButton.YesNo, 
                    MessageBoxImage.Information
                );

                if (result == MessageBoxResult.Yes)
                {
                    StartTour();
                }
                else
                {
                    _settingsService.MarkTourAsSeen(_appDataPath);
                }
            }

            // Check for command line arguments to auto-load folder on startup
            string[] args = Environment.GetCommandLineArgs();
            try
            {
                System.IO.File.WriteAllText("CommandLineArgs.log", "Args length: " + args.Length + "\r\n" + string.Join("\r\n", args));
                if (args.Length > 1)
                {
                    string targetDir = args[1];
                    bool exists = System.IO.Directory.Exists(targetDir);
                    System.IO.File.AppendAllText("CommandLineArgs.log", "\r\nTarget dir: " + targetDir + " Exists: " + exists);
                    if (exists)
                    {
                        if (DataContext is ViewModels.MainViewModel vm)
                        {
                            vm.DroppedFolderCommand.Execute(targetDir);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.IO.File.AppendAllText("CommandLineArgs.log", "\r\nError: " + ex);
            }
        }

        private void StartTour()
        {
            _currentStepIndex = 0;
            TutorialOverlayGrid.Visibility = Visibility.Visible;
            ShowStep(_currentStepIndex);
            _settingsService.MarkTourAsSeen(_appDataPath);
        }

        private void ShowStep(int index)
        {
            if (index < 0 || index >= _tourSteps.Count)
            {
                EndTour();
                return;
            }

            var step = _tourSteps[index];
            TourStepTitle.Text = $"{step.Title} ({index + 1} of {_tourSteps.Count})";
            TourStepText.Text = step.Text;

            // Find target element by name in the XAML tree
            var target = FindName(step.TargetName) as FrameworkElement;
            if (target == null || !target.IsVisible)
            {
                // Fallback to center-screen positioning if the element isn't visible or available
                SpotlightRect.Rect = new Rect(0, 0, 0, 0);
                Canvas.SetLeft(CalloutBorder, (TutorialOverlayGrid.ActualWidth - CalloutBorder.Width) / 2);
                Canvas.SetTop(CalloutBorder, (TutorialOverlayGrid.ActualHeight - CalloutBorder.Height) / 2);
                return;
            }

            try
            {
                // Calculate position relative to the tutorial overlay grid
                var transform = target.TransformToVisual(TutorialOverlayGrid);
                var pos = transform.Transform(new Point(0, 0));
                var width = target.ActualWidth;
                var height = target.ActualHeight;

                // Adjust spotlight boundaries with 6px padding
                var padding = 6.0;
                SpotlightRect.Rect = new Rect(pos.X - padding, pos.Y - padding, width + (padding * 2), height + (padding * 2));

                // Position the callout border card below or above the target element
                double cardLeft = pos.X + (width / 2) - (CalloutBorder.Width / 2);
                double cardTop = pos.Y + height + 12;

                // Bind inside window boundaries
                if (cardLeft < 10) cardLeft = 10;
                if (cardLeft + CalloutBorder.Width > TutorialOverlayGrid.ActualWidth - 10)
                {
                    cardLeft = TutorialOverlayGrid.ActualWidth - CalloutBorder.Width - 10;
                }

                // If card would clip off the bottom edge, place it above the target spotlight
                if (cardTop + 180 > TutorialOverlayGrid.ActualHeight)
                {
                    cardTop = pos.Y - 180 - 12;
                    if (cardTop < 10) cardTop = 10;
                }

                Canvas.SetLeft(CalloutBorder, cardLeft);
                Canvas.SetTop(CalloutBorder, cardTop);
            }
            catch (Exception)
            {
                // Fallback position
                SpotlightRect.Rect = new Rect(0, 0, 0, 0);
                Canvas.SetLeft(CalloutBorder, (TutorialOverlayGrid.ActualWidth - CalloutBorder.Width) / 2);
                Canvas.SetTop(CalloutBorder, (TutorialOverlayGrid.ActualHeight - CalloutBorder.Height) / 2);
            }

            // Adjust navigation control buttons
            TourBackBtn.Visibility = index > 0 ? Visibility.Visible : Visibility.Collapsed;
            TourNextBtn.Content = index == _tourSteps.Count - 1 ? "Finish" : "Next";
        }

        private void EndTour()
        {
            TutorialOverlayGrid.Visibility = Visibility.Collapsed;
            _currentStepIndex = -1;
        }

        private void TourSkip_Click(object sender, RoutedEventArgs e)
        {
            EndTour();
        }

        private void TourBack_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStepIndex > 0)
            {
                _currentStepIndex--;
                ShowStep(_currentStepIndex);
            }
        }

        private void TourNext_Click(object sender, RoutedEventArgs e)
        {
            if (_currentStepIndex < _tourSteps.Count - 1)
            {
                _currentStepIndex++;
                ShowStep(_currentStepIndex);
            }
            else
            {
                EndTour();
            }
        }

        private void SpMigrationButton_Click(object sender, RoutedEventArgs e)
        {
            var win = new SharePointMigrationWindow();
            win.Owner = this;
            win.ShowDialog();
        }

        private void TakeTourButton_Click(object sender, RoutedEventArgs e)
        {
            StartTour();
        }

        private void TutorialOverlayGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            OverlayFullRect.Rect = new Rect(0, 0, TutorialOverlayGrid.ActualWidth, TutorialOverlayGrid.ActualHeight);

            if (_currentStepIndex >= 0 && _currentStepIndex < _tourSteps.Count)
            {
                ShowStep(_currentStepIndex);
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Application.Current.Shutdown();
        }

        private void Window_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
                this.DragMove();
        }

        private void Window_DragEnter(object sender, System.Windows.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
                e.Effects = System.Windows.DragDropEffects.Copy;
        }

        private void Window_Drop(object sender, System.Windows.DragEventArgs e)
        {
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                if (files.Length > 0 && System.IO.Directory.Exists(files[0]))
                {
                    if (DataContext is ViewModels.MainViewModel vm)
                    {
                        vm.DroppedFolderCommand.Execute(files[0]);
                    }
                }
            }
        }
    }
}
