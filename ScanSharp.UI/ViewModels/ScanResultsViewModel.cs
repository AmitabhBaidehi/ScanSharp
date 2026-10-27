using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace ScanSharp.UI.ViewModels
{
    public class CodeSnippetLineModel
    {
        public int LineNumber { get; set; }
        public string Content { get; set; } = string.Empty;
        public bool IsIssueLine { get; set; }
    }

    public class ScanResultsViewModel : INotifyPropertyChanged
    {
        private ScanResult _scanResult;
        private List<CodeIssue> _allIssues;
        private ObservableCollection<CodeIssue> _filteredIssues;
        private CodeIssue _selectedIssue;
        private ObservableCollection<CodeSnippetLineModel> _codeSnippetLines = new ObservableCollection<CodeSnippetLineModel>();
        
        private string _searchText = string.Empty;
        private string _selectedSeverity = "All";
        private string _selectedCategory = "All";
        private string _selectedProject = "All";
        private bool _showSuppressedIssues;
        private bool _compareToBaseline;
        private bool _hasBaseline;
        private string _baselineInfoText = string.Empty;
        private BaselineModel _baseline;
        
        private bool _isExporting;
        private double _exportProgress;
        private string _exportTitle = "Exporting Analysis Report";
        private string _exportStatus = "Preparing data models...";
        private string _exportElapsed = "⏱️ Elapsed: 00:00:00";
        private bool _hasExportError;
        private string _exportErrorSummary = string.Empty;
        private string _exportErrorDetails = string.Empty;
        private System.Windows.Threading.DispatcherTimer _elapsedTimer;
        private System.Diagnostics.Stopwatch _elapsedStopwatch;
        private System.Threading.CancellationTokenSource _exportCts;

        public ScanResult ScanResult => _scanResult;
        public string SolutionName => _scanResult.Solution.SolutionName;
        public string ScanDate => _scanResult.ScanDate.ToString("dd MMMM yyyy");
        public int TotalIssues => _scanResult.Issues.Count(i => !i.IsSuppressed);
        public int SuppressedCount => _scanResult.Summary.SuppressedCount;

        public bool ShowSuppressedIssues
        {
            get => _showSuppressedIssues;
            set { _showSuppressedIssues = value; OnPropertyChanged(); ApplyFilters(); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether to filter issues by comparing them to the saved baseline.
        /// This is a UI-bound toggle state representing the user's explicit choice to filter the results list.
        /// </summary>
        public bool CompareToBaseline
        {
            get => _compareToBaseline;
            set { _compareToBaseline = value; OnPropertyChanged(); ApplyFilters(); }
        }

        /// <summary>
        /// Gets or sets a value indicating whether a baseline exists on disk.
        /// This is a computed/tracked state checking whether a valid baseline file is currently available for comparison.
        /// </summary>
        public bool HasBaseline
        {
            get => _hasBaseline;
            set { _hasBaseline = value; OnPropertyChanged(); OnPropertyChanged(nameof(BaselineTooltip)); }
        }

        public string BaselineInfoText
        {
            get => _baselineInfoText;
            set { _baselineInfoText = value; OnPropertyChanged(); }
        }

        public string BaselineTooltip => HasBaseline ? "Filters out pre-existing issues found in baseline." : "No baseline saved yet";

        public ICommand SaveBaselineCommand { get; }

        public ObservableCollection<CodeIssue> FilteredIssues
        {
            get => _filteredIssues;
            set { _filteredIssues = value; OnPropertyChanged(); OnPropertyChanged(nameof(FilteredCount)); }
        }

        public string FilteredCount => $"Displaying {FilteredIssues.Count} of {(ShowSuppressedIssues ? _allIssues.Count : _allIssues.Count(i => !i.IsSuppressed))} results";

        public CodeIssue SelectedIssue
        {
            get => _selectedIssue;
            set { _selectedIssue = value; OnPropertyChanged(); UpdateSnippet(); }
        }

        public ObservableCollection<CodeSnippetLineModel> CodeSnippetLines
        {
            get => _codeSnippetLines;
            set { _codeSnippetLines = value; OnPropertyChanged(); }
        }

        private ObservableCollection<DuplicateBlockResult> _duplicateBlocks = new ObservableCollection<DuplicateBlockResult>();
        private DuplicateBlockResult _selectedDuplicateBlock;
        private ObservableCollection<string> _duplicateSnippetLines = new ObservableCollection<string>();

        public ObservableCollection<DuplicateBlockResult> DuplicateBlocks => _duplicateBlocks;

        public DuplicateBlockResult SelectedDuplicateBlock
        {
            get => _selectedDuplicateBlock;
            set
            {
                _selectedDuplicateBlock = value;
                OnPropertyChanged();
                UpdateDuplicateSnippet();
            }
        }

        public ObservableCollection<string> DuplicateSnippetLines => _duplicateSnippetLines;

        private void UpdateDuplicateSnippet()
        {
            _duplicateSnippetLines.Clear();
            if (_selectedDuplicateBlock != null && !string.IsNullOrEmpty(_selectedDuplicateBlock.Snippet))
            {
                var lines = _selectedDuplicateBlock.Snippet.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
                foreach (var line in lines)
                {
                    _duplicateSnippetLines.Add(line);
                }
            }
        }

        public string SearchText
        {
            get => _searchText;
            set { _searchText = value; OnPropertyChanged(); ApplyFilters(); }
        }

        public string SelectedSeverity
        {
            get => _selectedSeverity;
            set { _selectedSeverity = value; OnPropertyChanged(); ApplyFilters(); }
        }

        public string SelectedCategory
        {
            get => _selectedCategory;
            set { _selectedCategory = value; OnPropertyChanged(); ApplyFilters(); }
        }

        public string SelectedProject
        {
            get => _selectedProject;
            set { _selectedProject = value; OnPropertyChanged(); ApplyFilters(); }
        }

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

        public string[] Severities { get; }
        public string[] Categories { get; }
        public string[] Projects { get; }

        public ICommand ExportPdfCommand { get; }
        public ICommand ExportExcelCommand { get; }
        public ICommand CancelExportCommand { get; }
        public ICommand CloseExportErrorCommand { get; }
        public ICommand CopyExportErrorCommand { get; }
        public ICommand NewScanCommand { get; }
        public ICommand ClearFiltersCommand { get; }
        public ICommand ShowDashboardCommand { get; }

        public ScanResultsViewModel(ScanResult scanResult)
        {
            _scanResult = scanResult;
            _allIssues = scanResult.Issues.OrderByDescending(i => i.Severity).ToList();
            _filteredIssues = new ObservableCollection<CodeIssue>(_allIssues.Where(i => !i.IsSuppressed));

            if (scanResult.DuplicateBlocks != null)
            {
                foreach (var block in scanResult.DuplicateBlocks)
                {
                    _duplicateBlocks.Add(block);
                }
            }

            ExportPdfCommand = new RelayCommand(_ => ExportPdf());
            ExportExcelCommand = new RelayCommand(_ => ExportExcel());
            CancelExportCommand = new RelayCommand(_ => CancelExport());
            CloseExportErrorCommand = new RelayCommand(_ => HasExportError = false);
            CopyExportErrorCommand = new RelayCommand(_ => CopyExportError());
            NewScanCommand = new RelayCommand(_ => NewScan());
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
            ShowDashboardCommand = new RelayCommand(_ => new Views.DashboardWindow(_scanResult).Show());
            SaveBaselineCommand = new RelayCommand(_ => SaveBaseline());

            LoadBaseline();

            Severities = new[] { "All", "Critical", "High", "Medium", "Low" };
            Categories = new[] { "All" }.Concat(_allIssues.Where(i => !i.IsSuppressed).Select(i => i.IssueType).Distinct().OrderBy(c => c)).ToArray();
            Projects = new[] { "All" }.Concat(_allIssues.Where(i => !i.IsSuppressed).Select(i => i.ProjectName).Distinct().OrderBy(p => p)).ToArray();
        }

        private void ApplyFilters()
        {
            var filtered = _allIssues.AsEnumerable();

            if (!ShowSuppressedIssues)
                filtered = filtered.Where(i => !i.IsSuppressed);

            // Compare results to baseline when the user toggles baseline comparison:
            // 1. A stable primary key is constructed: (RelativePath + RuleId + MethodName) for C# files, 
            //    or (RelativePath + RuleId + LineNumber) for non-C# files.
            // 2. Line number shifts (e.g. inserting lines above an existing violation) are handled by ignoring 
            //    LineNumber on C# files and matching by method context instead.
            // 3. Duplicate issues within the same scope are tracked via occurrence counting (counting how many times
            //    a rule is violated in a method/file, so introducing a NEW copy of a duplicate issue shows as new).
            if (CompareToBaseline && _baseline != null)
            {
                var solutionPath = _scanResult.Solution.SolutionPath;
                var solutionDir = Path.GetDirectoryName(solutionPath) ?? solutionPath;

                var baselineCounts = new Dictionary<string, int>();
                foreach (var bIssue in _baseline.Issues)
                {
                    string key = $"{bIssue.FilePath}|{bIssue.RuleId}|{(bIssue.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(bIssue.MethodName) ? bIssue.MethodName : bIssue.LineNumber.ToString())}";
                    if (baselineCounts.ContainsKey(key))
                        baselineCounts[key]++;
                    else
                        baselineCounts[key] = 1;
                }

                var currentCounts = new Dictionary<string, int>();
                var newIssues = new List<CodeIssue>();

                foreach (var issue in filtered)
                {
                    string relativePath = GetRelativePath(issue.FilePath, solutionDir);
                    string matchKey = issue.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(issue.MethodName)
                        ? $"{relativePath}|{issue.RuleId}|{issue.MethodName}"
                        : $"{relativePath}|{issue.RuleId}|{issue.LineNumber}";

                    if (currentCounts.ContainsKey(matchKey))
                        currentCounts[matchKey]++;
                    else
                        currentCounts[matchKey] = 1;

                    bool isPreExisting = false;
                    if (baselineCounts.TryGetValue(matchKey, out var maxCount))
                    {
                        if (currentCounts[matchKey] <= maxCount)
                        {
                            isPreExisting = true;
                        }
                    }

                    if (!isPreExisting)
                    {
                        newIssues.Add(issue);
                    }
                }
                filtered = newIssues;
            }

            if (!string.IsNullOrWhiteSpace(SearchText))
                filtered = filtered.Where(i => 
                    (i.Description?.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                    (i.FileName?.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0 ||
                    (i.RuleId?.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0);

            if (SelectedSeverity != "All")
                filtered = filtered.Where(i => i.Severity.ToString() == SelectedSeverity);

            if (SelectedCategory != "All")
                filtered = filtered.Where(i => i.IssueType == SelectedCategory);

            if (SelectedProject != "All")
                filtered = filtered.Where(i => i.ProjectName == SelectedProject);

            FilteredIssues = new ObservableCollection<CodeIssue>(filtered);
        }

        private void ClearFilters()
        {
            SearchText = string.Empty;
            SelectedSeverity = "All";
            SelectedCategory = "All";
            SelectedProject = "All";
        }

        private void UpdateSnippet()
        {
            CodeSnippetLines.Clear();
            if (SelectedIssue == null || SelectedIssue.CodeSnippet == null) return;

            int startLine = SelectedIssue.LineNumber - SelectedIssue.SnippetHighlightLine;
            for (int i = 0; i < SelectedIssue.CodeSnippet.Length; i++)
            {
                CodeSnippetLines.Add(new CodeSnippetLineModel
                {
                    LineNumber = startLine + i,
                    Content = SelectedIssue.CodeSnippet[i],
                    IsIssueLine = i == SelectedIssue.SnippetHighlightLine
                });
            }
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
                StartExportTracking("⚡ Exporting Analysis PDF Report", "Formatting security violation tables & scorecards...");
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
                        generator.Generate(_scanResult, dialog.FileName, progressReporter);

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
                StartExportTracking("📊 Exporting Analysis Excel Report", "Compiling workbook sheets...");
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
                        new ExcelReportGenerator().ExportToExcel(_scanResult, dialog.FileName, progressReporter);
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

        private void NewScan()
        {
            var main = new Views.MainWindow();
            main.Show();
            System.Windows.Application.Current.Windows.OfType<Views.ScanResultsWindow>().FirstOrDefault()?.Close();
        }

        private void LoadBaseline()
        {
            try
            {
                var solutionPath = _scanResult.Solution.SolutionPath;
                var solutionDir = Path.GetDirectoryName(solutionPath) ?? solutionPath;
                var baselinePath = Path.Combine(solutionDir, ".scansharp-baseline.json");

                if (File.Exists(baselinePath))
                {
                    var json = File.ReadAllText(baselinePath);
                    _baseline = Newtonsoft.Json.JsonConvert.DeserializeObject<BaselineModel>(json);
                    HasBaseline = _baseline != null;
                    if (HasBaseline)
                    {
                        int newCount = CalculateNewIssuesCount();
                        BaselineInfoText = $"{newCount} new issues since baseline (baseline captured on {_baseline.CapturedDate:yyyy-MM-dd HH:mm})";
                    }
                    else
                    {
                        BaselineInfoText = string.Empty;
                    }
                }
                else
                {
                    HasBaseline = false;
                    BaselineInfoText = string.Empty;
                }
            }
            catch (Exception ex)
            {
                HasBaseline = false;
                BaselineInfoText = "Baseline file corrupted";
                System.Windows.MessageBox.Show("Failed to load baseline: " + ex.Message, "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private int CalculateNewIssuesCount()
        {
            if (_baseline == null) return _allIssues.Count;

            var solutionPath = _scanResult.Solution.SolutionPath;
            var solutionDir = Path.GetDirectoryName(solutionPath) ?? solutionPath;

            var baselineCounts = new Dictionary<string, int>();
            foreach (var bIssue in _baseline.Issues)
            {
                string key = $"{bIssue.FilePath}|{bIssue.RuleId}|{(bIssue.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(bIssue.MethodName) ? bIssue.MethodName : bIssue.LineNumber.ToString())}";
                if (baselineCounts.ContainsKey(key))
                    baselineCounts[key]++;
                else
                    baselineCounts[key] = 1;
            }

            var currentCounts = new Dictionary<string, int>();
            int newCount = 0;

            foreach (var issue in _allIssues)
            {
                string relativePath = GetRelativePath(issue.FilePath, solutionDir);
                string matchKey = issue.FilePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(issue.MethodName)
                    ? $"{relativePath}|{issue.RuleId}|{issue.MethodName}"
                    : $"{relativePath}|{issue.RuleId}|{issue.LineNumber}";

                if (currentCounts.ContainsKey(matchKey))
                    currentCounts[matchKey]++;
                else
                    currentCounts[matchKey] = 1;

                bool isPreExisting = false;
                if (baselineCounts.TryGetValue(matchKey, out var maxCount))
                {
                    if (currentCounts[matchKey] <= maxCount)
                    {
                        isPreExisting = true;
                    }
                }

                if (!isPreExisting)
                {
                    newCount++;
                }
            }

            return newCount;
        }

        private void SaveBaseline()
        {
            try
            {
                var solutionPath = _scanResult.Solution.SolutionPath;
                var solutionDir = Path.GetDirectoryName(solutionPath) ?? solutionPath;
                var baselinePath = Path.Combine(solutionDir, ".scansharp-baseline.json");

                var baseline = new BaselineModel
                {
                    CapturedDate = DateTime.Now,
                    SolutionPath = solutionPath,
                    Issues = _scanResult.Issues.Select(i => new BaselineIssue
                    {
                        FilePath = GetRelativePath(i.FilePath, solutionDir),
                        RuleId = i.RuleId,
                        MethodName = i.MethodName,
                        LineNumber = i.LineNumber
                    }).ToList()
                };

                var json = Newtonsoft.Json.JsonConvert.SerializeObject(baseline, Newtonsoft.Json.Formatting.Indented);
                File.WriteAllText(baselinePath, json);

                System.Windows.MessageBox.Show("Baseline saved successfully.", "Success", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                LoadBaseline();
                ApplyFilters();
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Failed to save baseline: " + ex.Message, "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        private string GetRelativePath(string absolutePath, string solutionDir)
        {
            if (string.IsNullOrEmpty(absolutePath) || string.IsNullOrEmpty(solutionDir))
                return absolutePath;

            string normAbs = Path.GetFullPath(absolutePath).Replace('\\', '/');
            string normSol = Path.GetFullPath(solutionDir).Replace('\\', '/');
            if (!normSol.EndsWith("/")) normSol += "/";

            if (normAbs.StartsWith(normSol, StringComparison.OrdinalIgnoreCase))
            {
                return normAbs.Substring(normSol.Length);
            }
            return absolutePath;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
