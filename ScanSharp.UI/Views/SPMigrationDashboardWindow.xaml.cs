using ScanSharp.Core.Report;
using ScanSharp.Core.Services;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ScanSharp.UI.Views
{
    public partial class SPMigrationDashboardWindow : Window
    {
        private readonly SPMigrationAnalysisResult _result;
        private readonly SPMigrationReportAdapter _reportAdapter;

        public SPMigrationDashboardWindow(SPMigrationAnalysisResult result)
        {
            InitializeComponent();

            _result = result ?? throw new ArgumentNullException(nameof(result));
            _reportAdapter = new SPMigrationReportAdapter();

            PopulateData();
        }

        private void PopulateData()
        {
            txtScore.Text = $"{_result.ScorePercentage}%";
            txtGradeBadge.Text = _result.Grade;
            txtGradeDescription.Text = _result.GradeDescription;

            if (_result.Grade == "A+")
            {
                txtGradeBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22C55E"));
            }
            else if (_result.Grade == "B")
            {
                txtGradeBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38BDF8"));
            }
            else if (_result.Grade == "C-D")
            {
                txtGradeBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FACC15"));
            }
            else
            {
                txtGradeBadge.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EF4444"));
            }

            txtAffectedFilesRatio.Text = $"{_result.AffectedFilesCount} / {_result.TotalFilesScanned} ({_result.AffectedFilesPercentage:F1}%)";
            txtCriticalCount.Text = _result.CriticalCount.ToString();
            txtHighCount.Text = _result.HighCount.ToString();
            txtMediumCount.Text = _result.MediumCount.ToString();
            txtScannedMetrics.Text = $"{_result.TotalFilesScanned} Files / {_result.TotalLOCScanned:N0} LOC";

            dgIssues.ItemsSource = _result.Issues;
        }

        private static readonly (string Category, string Text)[] ExportQuotesAndFacts = new[]
        {
            ("💡 ScanSharp Pro Tip", "ScanSharp analyzes 50+ SharePoint SE migration rules locally on your machine — zero code leaves your environment."),
            ("🏛️ SharePoint Migration Wisdom", "\"Always verify deterministic disposal on SPSite and SPWeb COM wrappers before migrating to SE.\" — SPM030 Best Practice"),
            ("✨ Engineering Philosophy", "\"Simplicity is prerequisite for reliability.\" — Edsger W. Dijkstra"),
            ("🛡️ Security & Compatibility", "SPM018 verifies target .NET Framework 4.8 compatibility — the fundamental baseline for SharePoint SE."),
            ("🚀 Clean Architecture", "\"Clean code always looks like it was written by someone who cares.\" — Robert C. Martin"),
            ("⚡ Performance Insight", "SPM032 checks CAML queries against List View Thresholds (5,000 items) to prevent runtime SPQueryThrottledException errors."),
            ("🧠 Developer Wisdom", "\"Any fool can write code that a computer can understand. Good programmers write code that humans can understand.\" — Martin Fowler"),
            ("🔒 Taint Analysis", "SPM012 traces user-controlled variables directly to CAML query sinks to prevent injection hazards."),
            ("☕ Code Craftsmanship", "\"First, solve the problem. Then, write the code.\" — John Johnson"),
            ("📊 Reporting Power", "Your exported report contains verbatim 11-line source code windows with exact highlighted offending expressions!")
        };

        private System.Windows.Threading.DispatcherTimer _quoteTimer;
        private System.Windows.Threading.DispatcherTimer _elapsedTimer;
        private System.Diagnostics.Stopwatch _elapsedStopwatch;
        private System.Threading.CancellationTokenSource _exportCts;
        private int _currentQuoteIndex = 0;
        private System.Windows.Media.Animation.DoubleAnimation _spinnerAnimation;

        private void ShowExportProgress(string title, string icon)
        {
            txtExportTitle.Text = title;
            txtExportIcon.Text = icon;
            txtExportPercent.Text = "0%";
            pbExport.Value = 0;
            txtExportStatus.Text = "Initializing export engine...";
            txtExportElapsed.Text = "⏱️ Elapsed: 00:00:00";

            _currentQuoteIndex = new Random().Next(0, ExportQuotesAndFacts.Length);
            txtQuoteCategory.Text = ExportQuotesAndFacts[_currentQuoteIndex].Category;
            txtQuoteContent.Text = ExportQuotesAndFacts[_currentQuoteIndex].Text;

            _exportCts = new System.Threading.CancellationTokenSource();
            _elapsedStopwatch = System.Diagnostics.Stopwatch.StartNew();

            pnlExportOverlay.Visibility = Visibility.Visible;

            // Start hardware-accelerated continuous spinner rotation
            _spinnerAnimation = new System.Windows.Media.Animation.DoubleAnimation
            {
                From = 0,
                To = 360,
                Duration = TimeSpan.FromSeconds(1.2),
                RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever
            };
            spinnerRotate.BeginAnimation(RotateTransform.AngleProperty, _spinnerAnimation);

            // Quotes & Tips rotation timer (every 3.5 seconds)
            if (_quoteTimer == null)
            {
                _quoteTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(3.5)
                };
                _quoteTimer.Tick += (s, ev) =>
                {
                    _currentQuoteIndex = (_currentQuoteIndex + 1) % ExportQuotesAndFacts.Length;
                    txtQuoteCategory.Text = ExportQuotesAndFacts[_currentQuoteIndex].Category;
                    txtQuoteContent.Text = ExportQuotesAndFacts[_currentQuoteIndex].Text;
                };
            }
            _quoteTimer.Start();

            // Elapsed time timer (every 1 second)
            if (_elapsedTimer == null)
            {
                _elapsedTimer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1.0)
                };
                _elapsedTimer.Tick += (s, ev) =>
                {
                    if (_elapsedStopwatch != null && _elapsedStopwatch.IsRunning)
                    {
                        var ts = _elapsedStopwatch.Elapsed;
                        txtExportElapsed.Text = string.Format("⏱️ Elapsed: {0:D2}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
                    }
                };
            }
            _elapsedTimer.Start();
        }

        private void UpdateExportProgress(int percentage)
        {
            // Non-blocking async dispatch so long running background tasks never stall
            Dispatcher.InvokeAsync(() =>
            {
                pbExport.Value = percentage;
                txtExportPercent.Text = $"{percentage}%";

                if (percentage < 15)
                    txtExportStatus.Text = "Compiling migration findings & severity models...";
                else if (percentage < 35)
                    txtExportStatus.Text = "Consolidating technical root causes & grouping subtypes...";
                else if (percentage < 60)
                    txtExportStatus.Text = "Extracting uninvented source code windows from disk...";
                else if (percentage < 85)
                    txtExportStatus.Text = "Generating project & file remediation breakdowns...";
                else if (percentage < 98)
                    txtExportStatus.Text = "Rendering document structure, styling & checklists...";
                else
                    txtExportStatus.Text = "Finalizing report file on disk...";
            }, System.Windows.Threading.DispatcherPriority.Background);
        }

        private void HideExportProgress()
        {
            _quoteTimer?.Stop();
            _elapsedTimer?.Stop();
            _elapsedStopwatch?.Stop();
            spinnerRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            pnlExportOverlay.Visibility = Visibility.Collapsed;
        }

        private void OnCancelExportClick(object sender, RoutedEventArgs e)
        {
            if (_exportCts != null && !_exportCts.IsCancellationRequested)
            {
                txtExportStatus.Text = "Canceling export operation...";
                _exportCts.Cancel();
            }
        }

        private void ShowErrorDialog(string title, Exception ex)
        {
            txtErrorHeader.Text = title;

            // Intelligent user-friendly translation of technical errors
            string userMessage;
            if (ex is OperationCanceledException)
            {
                userMessage = "The report export operation was canceled by the user. Partial files have been safely cleaned up.";
            }
            else if (ex is UnauthorizedAccessException)
            {
                userMessage = "Access to the target file or directory was denied. Please verify folder permissions or save the file to a different directory (such as Documents or Desktop).";
            }
            else if (ex is System.IO.IOException ioEx && (ioEx.Message.IndexOf("being used by another process", StringComparison.OrdinalIgnoreCase) >= 0 || ioEx.HResult == -2147024864))
            {
                userMessage = "The export file is currently open and locked by another application (e.g. Adobe Acrobat Reader or Microsoft Excel). Please close the open document and try exporting again.";
            }
            else if (ex is OutOfMemoryException)
            {
                userMessage = "The system encountered low memory while formatting this massive report. Close other resource-intensive applications and retry.";
            }
            else
            {
                userMessage = $"Export could not complete: {ex.Message}";
            }

            txtErrorUserSummary.Text = userMessage;

            string technicalDetails = $"Exception Type: {ex.GetType().FullName}\nMessage: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
            if (ex.InnerException != null)
            {
                technicalDetails += $"\n\nInner Exception: {ex.InnerException.GetType().FullName}\nMessage: {ex.InnerException.Message}\nStack Trace:\n{ex.InnerException.StackTrace}";
            }

            txtErrorTechnicalDetails.Text = technicalDetails;
            pnlErrorOverlay.Visibility = Visibility.Visible;
        }

        private void OnCopyErrorClick(object sender, RoutedEventArgs e)
        {
            try
            {
                string textToCopy = $"--- ScanSharp Export Error Report ---\nDate: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\nSummary: {txtErrorUserSummary.Text}\n\n{txtErrorTechnicalDetails.Text}";
                Clipboard.SetText(textToCopy);
                if (sender is Button btn)
                {
                    string orig = btn.Content.ToString();
                    btn.Content = "✓ Copied to Clipboard!";
                    Task.Delay(2000).ContinueWith(_ => Dispatcher.InvokeAsync(() => btn.Content = orig));
                }
            }
            catch { }
        }

        private void OnCloseErrorClick(object sender, RoutedEventArgs e)
        {
            pnlErrorOverlay.Visibility = Visibility.Collapsed;
        }

        private async void OnExportExcelClick(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"SharePoint_SE_Migration_Report_{DateTime.Now:yyyyMMdd}.xlsx",
                Title = "Export SharePoint SE Migration Report to Excel"
            };

            if (dialog.ShowDialog() == true)
            {
                ShowExportProgress("Exporting Excel Migration Report...", "📈");
                var progress = new Progress<int>(p => UpdateExportProgress(p));

                try
                {
                    await Task.Run(() =>
                    {
                        _reportAdapter.ExportExcelReport(_result, dialog.FileName, progress);
                    }, _exportCts.Token);

                    HideExportProgress();

                    var res = MessageBox.Show($"Excel Migration Report successfully saved to:\n{dialog.FileName}\n\nWould you like to open it now?", "Export Success", MessageBoxButton.YesNo, MessageBoxImage.Information);
                    if (res == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    HideExportProgress();
                    ShowErrorDialog("Excel Export Failed", ex);
                }
            }
        }

        private async void OnExportPdfClick(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PDF Document (*.pdf)|*.pdf",
                FileName = $"SharePoint_SE_Migration_Report_{DateTime.Now:yyyyMMdd}.pdf",
                Title = "Export SharePoint SE Migration Report to PDF"
            };

            if (dialog.ShowDialog() == true)
            {
                ShowExportProgress("Exporting PDF Migration Report...", "📄");
                var progress = new Progress<int>(p => UpdateExportProgress(p));

                try
                {
                    await Task.Run(() =>
                    {
                        _reportAdapter.ExportPdfReport(_result, dialog.FileName, progress);
                    }, _exportCts.Token);

                    HideExportProgress();

                    var res = MessageBox.Show($"PDF Migration Report successfully saved to:\n{dialog.FileName}\n\nWould you like to open it now?", "Export Success", MessageBoxButton.YesNo, MessageBoxImage.Information);
                    if (res == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    HideExportProgress();
                    ShowErrorDialog("PDF Export Failed", ex);
                }
            }
        }

        private void OnRuleSettingsClick(object sender, RoutedEventArgs e)
        {
            var dlg = new SPMigrationRuleSettingsWindow();
            dlg.Owner = this;
            dlg.ShowDialog();
        }
    }
}
