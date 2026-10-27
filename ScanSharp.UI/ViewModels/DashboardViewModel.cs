using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;

namespace ScanSharp.UI.ViewModels
{
    public class DashboardViewModel : INotifyPropertyChanged
    {
        private readonly ScanResult _result;
        private readonly SolutionDesignModel _prefetchedDesignModel;
        private readonly CodebaseInsightsModel _prefetchedInsightsModel;
        private bool _isLoading;
        private string _loadError = string.Empty;
        private SolutionDesignModel _designModel;
        private CodebaseInsightsModel _insightsModel;
        private bool _isInitialized;
        private bool _isExporting;
        private double _exportProgress;
        private string _exportTitle = "Exporting Strategic Report";
        private string _exportStatus = "Preparing data models...";
        private string _exportElapsed = "⏱️ Elapsed: 00:00:00";
        private bool _hasExportError;
        private string _exportErrorSummary = string.Empty;
        private string _exportErrorDetails = string.Empty;
        private System.Windows.Threading.DispatcherTimer _elapsedTimer;
        private System.Diagnostics.Stopwatch _elapsedStopwatch;
        private System.Threading.CancellationTokenSource _exportCts;

        public DashboardViewModel(ScanResult result, SolutionDesignModel designModel = null, CodebaseInsightsModel insightsModel = null)
        {
            _result = result ?? throw new ArgumentNullException(nameof(result));
            _prefetchedDesignModel = designModel;
            _prefetchedInsightsModel = insightsModel;
            SeverityData = new ObservableCollection<ChartPoint>();
            CategoryData = new ObservableCollection<ChartPoint>();
            SummaryCards = new ObservableCollection<DashboardCardModel>();
            LayerBreakdown = new ObservableCollection<LayerBreakdownModel>();
            ProjectHealth = new List<ProjectHealthModel>();

            ExportPdfCommand = new RelayCommand(_ => ExportPdf());
            ExportExcelCommand = new RelayCommand(_ => ExportExcel());
            CancelExportCommand = new RelayCommand(_ => CancelExport());
            CloseExportErrorCommand = new RelayCommand(_ => HasExportError = false);
            CopyExportErrorCommand = new RelayCommand(_ => CopyExportError());
            OpenRatingExplanationCommand = new RelayCommand(_ => IsRatingExplanationOpen = true);
            CloseRatingExplanationCommand = new RelayCommand(_ => IsRatingExplanationOpen = false);

            InitializeStats();
            InitializeCards();
        }

        private bool _isRatingExplanationOpen;

        public bool IsRatingExplanationOpen
        {
            get => _isRatingExplanationOpen;
            set { _isRatingExplanationOpen = value; OnPropertyChanged(); }
        }

        public ICommand OpenRatingExplanationCommand { get; }
        public ICommand CloseRatingExplanationCommand { get; }

        public bool IsExporting
        {
            get => _isExporting;
            set { _isExporting = value; OnPropertyChanged(); }
        }

        public double ExportProgress
        {
            get => _exportProgress;
            set { _exportProgress = value; OnPropertyChanged(); }
        }

        public string ExportTitle
        {
            get => _exportTitle;
            set { _exportTitle = value; OnPropertyChanged(); }
        }

        public string ExportStatus
        {
            get => _exportStatus;
            set { _exportStatus = value; OnPropertyChanged(); }
        }

        public string ExportElapsed
        {
            get => _exportElapsed;
            set { _exportElapsed = value; OnPropertyChanged(); }
        }

        public bool HasExportError
        {
            get => _hasExportError;
            set { _hasExportError = value; OnPropertyChanged(); }
        }

        public string ExportErrorSummary
        {
            get => _exportErrorSummary;
            set { _exportErrorSummary = value; OnPropertyChanged(); }
        }

        public string ExportErrorDetails
        {
            get => _exportErrorDetails;
            set { _exportErrorDetails = value; OnPropertyChanged(); }
        }

        public ICommand ExportPdfCommand { get; }
        public ICommand ExportExcelCommand { get; }
        public ICommand CancelExportCommand { get; }
        public ICommand CloseExportErrorCommand { get; }
        public ICommand CopyExportErrorCommand { get; }

        public string SolutionName => _result.SolutionName;
        public string OverallGrade => _result.Summary.OverallGrade;
        public double OverallScore => _result.Summary.OverallScore;
        public int TotalIssues => _result.Summary.TotalIssuesFound;
        public int TotalFiles => _result.Summary.TotalFilesScanned;
        public string ArchitectureSummary => _insightsModel == null ? "Loading architecture model..." : _insightsModel.ArchitectureSummary;
        public string LargestProject => _insightsModel == null || string.IsNullOrWhiteSpace(_insightsModel.LargestProject)
            ? "Loading..."
            : _insightsModel.LargestProject + " (" + _insightsModel.LargestProjectClassCount + " classes)";
        public string AverageMethodsPerClass => _insightsModel == null ? "Loading..." : _insightsModel.AverageMethodsPerClass.ToString("F2");

        public bool IsLoading
        {
            get => _isLoading;
            private set { _isLoading = value; OnPropertyChanged(); }
        }

        public string LoadError
        {
            get => _loadError;
            private set
            {
                _loadError = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasLoadError));
            }
        }

        public bool HasLoadError => !string.IsNullOrWhiteSpace(LoadError);

        public ObservableCollection<ChartPoint> SeverityData { get; }
        public ObservableCollection<ChartPoint> CategoryData { get; }
        public ObservableCollection<DashboardCardModel> SummaryCards { get; }
        public ObservableCollection<LayerBreakdownModel> LayerBreakdown { get; }
        public List<ProjectHealthModel> ProjectHealth { get; private set; }

        public async Task InitializeAsync()
        {
            if (_isInitialized || IsLoading)
            {
                return;
            }

            IsLoading = true;
            LoadError = string.Empty;

            try
            {
                _designModel = _prefetchedDesignModel;
                _insightsModel = _prefetchedInsightsModel;

                if (_designModel == null || _insightsModel == null)
                {
                    var designExtractor = new DesignExtractorService();
                    var insightsService = new CodebaseInsightsService();
                    _designModel = await designExtractor.ExtractAsync(_result.Solution).ConfigureAwait(true);
                    _insightsModel = insightsService.Generate(_designModel);
                }

                InitializeCards();
                InitializeLayers();
                OnPropertyChanged(nameof(ArchitectureSummary));
                OnPropertyChanged(nameof(LargestProject));
                OnPropertyChanged(nameof(AverageMethodsPerClass));
                OnPropertyChanged(nameof(ProjectHealth));
                _isInitialized = true;
            }
            catch (Exception ex)
            {
                LoadError = "Dashboard insights failed to load: " + ex.Message;
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void InitializeCards()
        {
            SummaryCards.Clear();
            SummaryCards.Add(new DashboardCardModel("Score", OverallScore.ToString("F1") + "%", OverallGrade, "#E11D48"));
            SummaryCards.Add(new DashboardCardModel("Issues", TotalIssues.ToString(), "Detected across the scan", "#F97316"));
            SummaryCards.Add(new DashboardCardModel("Files", TotalFiles.ToString(), "Analyzed assets", "#38BDF8"));
            SummaryCards.Add(new DashboardCardModel("Classes", _insightsModel == null ? "Loading" : _insightsModel.TotalClasses.ToString(), _insightsModel == null ? "Extracting design model" : "Roslyn extracted types", "#22C55E"));
            SummaryCards.Add(new DashboardCardModel("Interfaces", _insightsModel == null ? "Loading" : _insightsModel.TotalInterfaces.ToString(), _insightsModel == null ? "Extracting design model" : "Contracts discovered", "#A78BFA"));
            SummaryCards.Add(new DashboardCardModel("Largest Project", _insightsModel == null ? "Loading" : _insightsModel.LargestProjectClassCount.ToString(), LargestProject, "#E11D48"));
        }

        private void InitializeLayers()
        {
            LayerBreakdown.Clear();
            if (_insightsModel == null)
            {
                return;
            }

            foreach (var item in _insightsModel.LayerClassifications
                .GroupBy(l => l.LayerName)
                .Select(g => new LayerBreakdownModel
                {
                    LayerName = g.Key,
                    ProjectCount = g.Count(),
                    Projects = string.Join(", ", g.Select(x => x.ProjectName))
                })
                .OrderBy(g => g.LayerName))
            {
                LayerBreakdown.Add(item);
            }
        }

        private void InitializeStats()
        {
            SeverityData.Clear();
            SeverityData.Add(new ChartPoint("Critical", _result.Issues.Count(i => i.Severity == Severity.Critical), "#ef4444"));
            SeverityData.Add(new ChartPoint("High", _result.Issues.Count(i => i.Severity == Severity.High), "#f97316"));
            SeverityData.Add(new ChartPoint("Medium", _result.Issues.Count(i => i.Severity == Severity.Medium), "#f59e0b"));
            SeverityData.Add(new ChartPoint("Low", _result.Issues.Count(i => i.Severity == Severity.Low), "#3b82f6"));

            CategoryData.Clear();
            foreach (var point in _result.Issues.GroupBy(i => i.IssueType)
                .Select(g => new ChartPoint(g.Key, g.Count(), "#E11D48"))
                .OrderByDescending(p => p.Value)
                .Take(8))
            {
                CategoryData.Add(point);
            }

            ProjectHealth = _result.Projects.Select(p =>
            {
                double score = 100.0;
                if (_result.Score != null && _result.Score.ProjectScores != null && _result.Score.ProjectScores.TryGetValue(p.Name, out double projScore))
                {
                    score = projScore;
                }
                else
                {
                    var criticalHighIssues = _result.Issues.Where(i => i.ProjectName == p.Name && !i.IsSuppressed && (i.Severity == Severity.Critical || i.Severity == Severity.High)).ToList();
                    var pFiles = Math.Max(p.Files.Count, 1);
                    var pPenalty = criticalHighIssues.Sum(i => i.Severity == Severity.Critical ? 5.0 : 2.5);
                    score = Math.Round(Math.Max(0, Math.Min(100, 100 - ((pPenalty / pFiles) * 10.0))), 1);
                }

                return new ProjectHealthModel
                {
                    ProjectName = p.Name,
                    IssueCount = _result.Issues.Count(i => i.ProjectName == p.Name),
                    HealthScore = score,
                    HealthColor = score >= 80 ? "#22c55e" : (score >= 60 ? "#f59e0b" : "#ef4444")
                };
            }).OrderByDescending(p => p.HealthScore).ToList();
        }

        private void StartExportTracking(string title, string initialStatus)
        {
            ExportTitle = title;
            ExportStatus = initialStatus;
            ExportProgress = 0;
            ExportElapsed = "⏱️ Elapsed: 00:00:00";
            HasExportError = false;
            IsExporting = true;

            _exportCts = new System.Threading.CancellationTokenSource();
            _elapsedStopwatch = System.Diagnostics.Stopwatch.StartNew();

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
                        ExportElapsed = string.Format("⏱️ Elapsed: {0:D2}:{1:D2}:{2:D2}", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
                    }
                };
            }
            _elapsedTimer.Start();
        }

        private void StopExportTracking()
        {
            _elapsedTimer?.Stop();
            _elapsedStopwatch?.Stop();
            IsExporting = false;
        }

        private void CancelExport()
        {
            if (_exportCts != null && !_exportCts.IsCancellationRequested)
            {
                ExportStatus = "Canceling export operation...";
                _exportCts.Cancel();
            }
        }

        private void HandleExportError(string title, Exception ex)
        {
            StopExportTracking();

            string userMessage;
            if (ex is OperationCanceledException)
            {
                userMessage = "The report export operation was canceled by the user. Partial files have been safely cleaned up.";
            }
            else if (ex is UnauthorizedAccessException)
            {
                userMessage = "Access to the target file or directory was denied. Please verify folder permissions or save to a different directory (such as Documents or Desktop).";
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

            ExportErrorSummary = userMessage;

            string technicalDetails = $"Exception Type: {ex.GetType().FullName}\nMessage: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
            if (ex.InnerException != null)
            {
                technicalDetails += $"\n\nInner Exception: {ex.InnerException.GetType().FullName}\nMessage: {ex.InnerException.Message}\nStack Trace:\n{ex.InnerException.StackTrace}";
            }

            ExportErrorDetails = technicalDetails;
            HasExportError = true;
        }

        private void CopyExportError()
        {
            try
            {
                string textToCopy = $"--- ScanSharp Export Error Report ---\nDate: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\nSummary: {ExportErrorSummary}\n\n{ExportErrorDetails}";
                System.Windows.Clipboard.SetText(textToCopy);
            }
            catch { }
        }

        private void ExportPdf()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"ScanReport_{SolutionName}_{DateTime.Now:yyyyMMdd}.pdf",
                Title = "Export Scan Report"
            };

            if (dialog.ShowDialog() == true)
            {
                StartExportTracking("⚡ Exporting Strategic PDF Report", "Formatting security violation tables & scorecards...");
                var progressReporter = new Progress<int>(p =>
                {
                    System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        ExportProgress = p;
                        if (p < 25) ExportStatus = "Preparing cover page and solution summary...";
                        else if (p < 55) ExportStatus = "Generating issue summary breakdown...";
                        else if (p < 85) ExportStatus = "Rendering detailed code review violations & snippets...";
                        else if (p < 98) ExportStatus = "Calculating quality scoring & final layout...";
                        else ExportStatus = "Finalizing PDF file on disk...";
                    });
                });

                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        var generator = new ScanSharp.Core.Report.PdfReportGenerator();
                        generator.Generate(_result, dialog.FileName, progressReporter);

                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            StopExportTracking();
                            var res = System.Windows.MessageBox.Show($"Report saved successfully to:\n{dialog.FileName}\n\nOpen file?", "Export Success", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Information);
                            if (res == System.Windows.MessageBoxResult.Yes)
                            {
                                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                            }
                        });
                    }
                    catch (Exception ex)
                    {
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            HandleExportError("PDF Export Failed", ex);
                        });
                    }
                }, _exportCts.Token);
            }
        }

        private void ExportExcel()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                FileName = $"ScanReport_{SolutionName}_{DateTime.Now:yyyyMMdd}.xlsx",
                Title = "Export Scan Report to Excel"
            };

            if (dialog.ShowDialog() == true)
            {
                StartExportTracking("📊 Exporting Strategic Excel Report", "Compiling workbook sheets...");
                var progressReporter = new Progress<int>(p =>
                {
                    System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        ExportProgress = p;
                        if (p < 25) ExportStatus = "Building summary matrix sheet...";
                        else if (p < 55) ExportStatus = "Exporting comprehensive issues inventory...";
                        else if (p < 80) ExportStatus = "Generating category & project breakdown sheets...";
                        else if (p < 95) ExportStatus = "Extracting duplicate code blocks & rule statistics...";
                        else ExportStatus = "Saving Excel package to disk...";
                    });
                });

                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        new ScanSharp.Core.Report.ExcelReportGenerator().ExportToExcel(_result, dialog.FileName, progressReporter);
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            StopExportTracking();
                            var res = System.Windows.MessageBox.Show($"Report exported successfully to:\n{dialog.FileName}\n\nOpen file?", "Export Success", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Information);
                            if (res == System.Windows.MessageBoxResult.Yes)
                            {
                                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                            }
                        });
                    }
                    catch (Exception ex)
                    {
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            HandleExportError("Excel Export Failed", ex);
                        });
                    }
                }, _exportCts.Token);
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class DashboardCardModel
    {
        public DashboardCardModel(string title, string value, string subtitle, string accent)
        {
            Title = title;
            Value = value;
            Subtitle = subtitle;
            Accent = accent;
        }

        public string Title { get; set; }
        public string Value { get; set; }
        public string Subtitle { get; set; }
        public string Accent { get; set; }
    }

    public class LayerBreakdownModel
    {
        public string LayerName { get; set; }
        public int ProjectCount { get; set; }
        public string Projects { get; set; }
    }

    public class ChartPoint
    {
        public string Label { get; set; }
        public double Value { get; set; }
        public string ColorHex { get; set; }

        public ChartPoint(string label, double value, string colorHex)
        {
            Label = label;
            Value = value;
            ColorHex = colorHex;
        }
    }

    public class ProjectHealthModel
    {
        public string ProjectName { get; set; }
        public int IssueCount { get; set; }
        public double HealthScore { get; set; }
        public string HealthColor { get; set; }
    }
}
