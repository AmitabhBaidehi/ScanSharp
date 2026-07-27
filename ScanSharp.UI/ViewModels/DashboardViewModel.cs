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

        public ICommand ExportPdfCommand { get; }
        public ICommand ExportExcelCommand { get; }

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
                IsExporting = true;
                ExportProgress = 0;
                var progressReporter = new Progress<int>(p => ExportProgress = p);

                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        var generator = new ScanSharp.Core.Report.PdfReportGenerator();
                        generator.Generate(_result, dialog.FileName, progressReporter);

                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            IsExporting = false;
                            var res = System.Windows.MessageBox.Show("Report saved successfully. Open file?", "Export Success", System.Windows.MessageBoxButton.YesNo);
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
                            IsExporting = false;
                            System.Windows.MessageBox.Show("Failed to generate PDF: " + ex.Message, "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                        });
                    }
                });
            }
        }

        private void ExportExcel()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel Files (*.xlsx)|*.xlsx",
                FileName = $"ScanReport_{SolutionName}_{DateTime.Now:yyyyMMdd}.xlsx"
            };

            if (dialog.ShowDialog() == true)
            {
                IsExporting = true;
                ExportProgress = 0;

                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        new ScanSharp.Core.Report.ExcelReportGenerator().ExportToExcel(_result, dialog.FileName);
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            IsExporting = false;
                            if (System.Windows.MessageBox.Show("Report exported successfully. Open file?", "Export Success", System.Windows.MessageBoxButton.YesNo) == System.Windows.MessageBoxResult.Yes)
                            {
                                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                            }
                        });
                    }
                    catch (Exception ex)
                    {
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            IsExporting = false;
                            System.Windows.MessageBox.Show("Failed to export Excel: " + ex.Message, "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                        });
                    }
                });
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
