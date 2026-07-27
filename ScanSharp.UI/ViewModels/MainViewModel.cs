using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using ScanSharp.Core.Services;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace ScanSharp.UI.ViewModels
{
    /// <summary>
    /// Main shell view model that keeps the UI responsive while the scan pipeline runs in the background.
    /// </summary>
    public class MainViewModel : INotifyPropertyChanged
    {
        private const int PipelineTimeoutMinutes = 240; // 4 hours for large enterprise scans
        private static readonly object LogSync = new object();
        private static readonly string PipelineLogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ScanSharp_Pipeline.log");

        private string _targetPath = string.Empty;
        private bool _isScanning;
        private double _progressValue;
        private string _currentStatus = "Ready to Scan";
        private ObservableCollection<TreeNodeModel> _projectTree = new ObservableCollection<TreeNodeModel>();
        private bool _hasSolution;
        private bool _isScanReady;
        private int _totalProjects;
        private int _totalFiles;
        private int _csFilesCount;
        private int _aspxFilesCount;
        private int _jsFilesCount;
        private int _cssFilesCount;
        private int _configFilesCount;
        private int _xmlFilesCount;
        private string _estimatedScanTime = "0 minutes";
        private bool _enableDuplicateDetection = true;
        private SolutionModel _loadedSolution;
        private CancellationTokenSource _scanCancellationTokenSource;

        private int _scannedFiles;
        private int _totalScanFiles;
        private int _remainingFiles;
        private int _issuesDetectedCount;
        private string _elapsedTime = "00:00:00";
        private string _estimatedRemainingTime = "Calculating...";
        private string _currentScanningFile = string.Empty;
        private bool _isLoadingProject;
        private System.Windows.Threading.DispatcherTimer _uiTimer;
        private Stopwatch _scanStopwatch;

        public bool IsLoadingProject
        {
            get => _isLoadingProject;
            set { _isLoadingProject = value; OnPropertyChanged(); }
        }

        public int ScannedFiles
        {
            get => _scannedFiles;
            set { _scannedFiles = value; OnPropertyChanged(); }
        }

        public int TotalScanFiles
        {
            get => _totalScanFiles;
            set { _totalScanFiles = value; OnPropertyChanged(); }
        }

        public int RemainingFiles
        {
            get => _remainingFiles;
            set { _remainingFiles = value; OnPropertyChanged(); }
        }

        public int IssuesDetectedCount
        {
            get => _issuesDetectedCount;
            set { _issuesDetectedCount = value; OnPropertyChanged(); }
        }

        public string ElapsedTime
        {
            get => _elapsedTime;
            set { _elapsedTime = value; OnPropertyChanged(); }
        }

        public string EstimatedRemainingTime
        {
            get => _estimatedRemainingTime;
            set { _estimatedRemainingTime = value; OnPropertyChanged(); }
        }

        public string CurrentScanningFile
        {
            get => _currentScanningFile;
            set { _currentScanningFile = value; OnPropertyChanged(); }
        }

        public string TargetPath
        {
            get => _targetPath;
            set { _targetPath = value; OnPropertyChanged(); }
        }

        public bool IsScanning
        {
            get => _isScanning;
            set
            {
                _isScanning = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public double ProgressValue
        {
            get => _progressValue;
            set { _progressValue = value; OnPropertyChanged(); }
        }

        public string CurrentStatus
        {
            get => _currentStatus;
            set { _currentStatus = value; OnPropertyChanged(); }
        }

        public ObservableCollection<TreeNodeModel> ProjectTree
        {
            get => _projectTree;
            set { _projectTree = value; OnPropertyChanged(); }
        }

        public bool HasSolution
        {
            get => _hasSolution;
            set { _hasSolution = value; OnPropertyChanged(); }
        }

        public bool IsScanReady
        {
            get => _isScanReady;
            set
            {
                _isScanReady = value;
                OnPropertyChanged();
                CommandManager.InvalidateRequerySuggested();
            }
        }



        public int TotalProjects
        {
            get => _totalProjects;
            set { _totalProjects = value; OnPropertyChanged(); }
        }

        public int TotalFiles
        {
            get => _totalFiles;
            set { _totalFiles = value; OnPropertyChanged(); }
        }

        public int CsFilesCount
        {
            get => _csFilesCount;
            set { _csFilesCount = value; OnPropertyChanged(); }
        }

        public int AspxFilesCount
        {
            get => _aspxFilesCount;
            set { _aspxFilesCount = value; OnPropertyChanged(); }
        }

        public int JsFilesCount
        {
            get => _jsFilesCount;
            set { _jsFilesCount = value; OnPropertyChanged(); }
        }

        public int CssFilesCount
        {
            get => _cssFilesCount;
            set { _cssFilesCount = value; OnPropertyChanged(); }
        }

        public int ConfigFilesCount
        {
            get => _configFilesCount;
            set { _configFilesCount = value; OnPropertyChanged(); }
        }

        public int XmlFilesCount
        {
            get => _xmlFilesCount;
            set { _xmlFilesCount = value; OnPropertyChanged(); }
        }

        public string EstimatedScanTime
        {
            get => _estimatedScanTime;
            set { _estimatedScanTime = value; OnPropertyChanged(); }
        }

        public bool EnableDuplicateDetection
        {
            get => _enableDuplicateDetection;
            set { _enableDuplicateDetection = value; OnPropertyChanged(); }
        }

        public ObservableCollection<CategoryFilterItem> CodeCategoryFilters { get; } = new ObservableCollection<CategoryFilterItem>();

        public ICommand BrowseCommand { get; }
        public ICommand StartScanCommand { get; }
        public ICommand ConfirmStartScanCommand { get; }
        public ICommand CancelPreScanModalCommand { get; }
        public ICommand DroppedFolderCommand { get; }
        public ICommand CancelScanCommand { get; }
        public ICommand RuleSettingsCommand { get; }
        public ICommand DatabaseAnalyzerCommand { get; }
        public ICommand HelpCommand { get; }
        public ICommand ToggleThemeCommand { get; }
        public ICommand SelectAllCodeCategoriesCommand { get; }
        public ICommand DeselectAllCodeCategoriesCommand { get; }

        public MainViewModel()
        {
            BrowseCommand = new RelayCommand(_ => ExecuteBrowseFolderCommand());
            StartScanCommand = new RelayCommand(_ => OpenPreScanModal(), _ => IsScanReady && !IsScanning);
            ConfirmStartScanCommand = new RelayCommand(async _ => await ConfirmAndStartScanAsync(), _ => IsScanReady && !IsScanning);
            CancelPreScanModalCommand = new RelayCommand(_ => IsPreScanModalOpen = false);
            DroppedFolderCommand = new RelayCommand(folder => HandleFolderSelected(folder as string));
            CancelScanCommand = new RelayCommand(_ => CancelScan(), _ => IsScanning);
            RuleSettingsCommand = new RelayCommand(_ => OpenRuleSettings());
            DatabaseAnalyzerCommand = new RelayCommand(_ => OpenDatabaseAnalyzer());
            HelpCommand = new RelayCommand(_ => OpenHelp());
            ToggleThemeCommand = new RelayCommand(_ => ScanSharp.UI.Services.ThemeService.Instance.ToggleTheme());
            SelectAllCodeCategoriesCommand = new RelayCommand(_ => SetAllCodeCategories(true));
            DeselectAllCodeCategoriesCommand = new RelayCommand(_ => SetAllCodeCategories(false));

            LoadCodeCategoryFilters();
        }

        private bool _isPreScanModalOpen;

        public bool IsPreScanModalOpen
        {
            get => _isPreScanModalOpen;
            set { _isPreScanModalOpen = value; OnPropertyChanged(); }
        }

        private void OpenPreScanModal()
        {
            if (!IsScanReady) return;
            UpdateScanModeNotification();
            IsPreScanModalOpen = true;
        }

        private async Task ConfirmAndStartScanAsync()
        {
            if (CodeCategoryFilters.All(c => !c.IsSelected))
            {
                System.Windows.MessageBox.Show("Please select at least one rule category to scan.", "Category Selection Required", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            IsPreScanModalOpen = false;
            await StartScanAsync();
        }

        private string _activeScanModeTitle = "⚡ Full Enterprise Comprehensive Mode";
        private string _activeScanModeDescription = "Evaluating Security (50%), Performance (30%), & Standards (20%). All active rule categories enabled.";

        public string ActiveScanModeTitle
        {
            get => _activeScanModeTitle;
            set { _activeScanModeTitle = value; OnPropertyChanged(); }
        }

        public string ActiveScanModeDescription
        {
            get => _activeScanModeDescription;
            set { _activeScanModeDescription = value; OnPropertyChanged(); }
        }

        private void SetAllCodeCategories(bool isSelected)
        {
            foreach (var item in CodeCategoryFilters)
            {
                item.IsSelected = isSelected;
            }
            UpdateScanModeNotification();
        }

        private void UpdateScanModeNotification()
        {
            var selectedCats = CodeCategoryFilters.Where(c => c.IsSelected).Select(c => c.CategoryName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int total = CodeCategoryFilters.Count;
            int count = selectedCats.Count;

            if (count == 0)
            {
                ActiveScanModeTitle = "⚠️ No Categories Selected";
                ActiveScanModeDescription = "Please check at least one rule category to enable code analysis.";
                return;
            }

            var standardsCats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Naming", "Documentation", "Complexity", "Style", "Formatting", "CodeQuality" };
            var securityPerfCats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Security", "Performance", "DeadCode", "AspNet", "SharePoint", "Config", "JavaScript", "Css", "Reliability" };

            bool hasStandards = selectedCats.Any(c => standardsCats.Contains(c));
            bool hasSecurityPerf = selectedCats.Any(c => securityPerfCats.Contains(c));

            if (count == total || (hasStandards && hasSecurityPerf))
            {
                ActiveScanModeTitle = "⚡ Full Enterprise Comprehensive Mode";
                ActiveScanModeDescription = $"All {count} active categories selected. Rating rule: Security & Performance weighted on Critical/High, Standards weighted on Medium/Low.";
            }
            else if (hasStandards && !hasSecurityPerf)
            {
                ActiveScanModeTitle = "📏 Coding Standards & Style Mode";
                ActiveScanModeDescription = $"Selected {count} standards categories ({string.Join(", ", selectedCats)}). Rating rule: Evaluates Documentation, Naming Conventions, & Maintainability (Medium/Low active).";
            }
            else if (!hasStandards && hasSecurityPerf)
            {
                ActiveScanModeTitle = "🛡️ Security & Performance Optimization Mode";
                ActiveScanModeDescription = $"Selected {count} security/perf categories ({string.Join(", ", selectedCats)}). Rating rule: Documentation & Naming issues carry ZERO penalty. Rated purely on Critical & High risks.";
            }
            else
            {
                ActiveScanModeTitle = $"⚙️ Custom Category Filter Mode ({count} selected)";
                ActiveScanModeDescription = $"Active categories: {string.Join(", ", selectedCats)}. Rating rule dynamically scaled for active category type.";
            }
        }

        private void LoadCodeCategoryFilters()
        {
            CodeCategoryFilters.Clear();
            var categoryMap = new Dictionary<string, List<CategoryRuleSummary>>(StringComparer.OrdinalIgnoreCase);

            var defaultCategories = new[] { "Security", "Performance", "Complexity", "Naming", "DeadCode", "Documentation", "AspNet", "SharePoint", "JavaScript", "Css", "Config", "CodeQuality", "Reliability" };
            foreach (var cat in defaultCategories)
            {
                categoryMap[cat] = new List<CategoryRuleSummary>();
            }

            try
            {
                string csharpPath = ScannerFactory.GetRulesJsonPath();
                if (File.Exists(csharpPath))
                {
                    string json = File.ReadAllText(csharpPath);
                    var config = JsonConvert.DeserializeObject<RulesRootConfig>(json);
                    if (config?.Rules != null)
                    {
                        foreach (var item in config.Rules)
                        {
                            if (!string.IsNullOrWhiteSpace(item.Category))
                            {
                                if (!categoryMap.ContainsKey(item.Category))
                                {
                                    categoryMap[item.Category] = new List<CategoryRuleSummary>();
                                }
                                categoryMap[item.Category].Add(new CategoryRuleSummary
                                {
                                    RuleId = item.RuleId ?? string.Empty,
                                    Title = !string.IsNullOrWhiteSpace(item.Title) ? item.Title : (!string.IsNullOrWhiteSpace(item.Description) ? item.Description : item.RuleId ?? string.Empty),
                                    Severity = item.Severity ?? "Medium"
                                });
                            }
                        }
                    }
                }
            }
            catch { }

            foreach (var kvp in categoryMap.OrderBy(k => k.Key))
            {
                var filterItem = new CategoryFilterItem(kvp.Key, true)
                {
                    Rules = kvp.Value,
                    OnSelectionChanged = UpdateScanModeNotification
                };
                CodeCategoryFilters.Add(filterItem);
            }

            UpdateScanModeNotification();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OpenRuleSettings()
        {
            new Views.RuleSettingsWindow().ShowDialog();
            LoadCodeCategoryFilters(); // Reload categories after closing Rule Settings in case rules/categories were edited
        }

        private void OpenDatabaseAnalyzer()
        {
            var window = new Views.DatabaseConnectionWindow();
            window.Owner = System.Windows.Application.Current.MainWindow;
            window.ShowDialog();
        }

        private void OpenHelp()
        {
            new Views.HelpWindow().ShowDialog();
        }

        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ScanSharp");
        private static readonly string LastDirFilePath = Path.Combine(SettingsDir, "last_directory.txt");
        private static string _lastBrowseDirectory;

        private static string GetInitialBrowseDirectory(string currentTargetPath)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(currentTargetPath))
                {
                    string dir = File.Exists(currentTargetPath) ? Path.GetDirectoryName(currentTargetPath) : currentTargetPath;
                    if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                    {
                        return dir;
                    }
                }

                if (!string.IsNullOrWhiteSpace(_lastBrowseDirectory) && Directory.Exists(_lastBrowseDirectory))
                {
                    return _lastBrowseDirectory;
                }

                if (File.Exists(LastDirFilePath))
                {
                    string savedPath = File.ReadAllText(LastDirFilePath).Trim();
                    if (!string.IsNullOrWhiteSpace(savedPath) && Directory.Exists(savedPath))
                    {
                        _lastBrowseDirectory = savedPath;
                        return savedPath;
                    }
                }
            }
            catch
            {
            }

            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private static void SaveLastBrowseDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                string dir = File.Exists(path) ? Path.GetDirectoryName(path) : path;
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                {
                    return;
                }

                _lastBrowseDirectory = dir;
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }
                File.WriteAllText(LastDirFilePath, dir);
            }
            catch
            {
            }
        }

        private void ExecuteBrowseFolderCommand()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Select a solution or project folder to scan";
                string initialDir = GetInitialBrowseDirectory(TargetPath);
                if (!string.IsNullOrWhiteSpace(initialDir) && Directory.Exists(initialDir))
                {
                    dialog.SelectedPath = initialDir;
                }

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    SaveLastBrowseDirectory(dialog.SelectedPath);
                    HandleFolderSelected(dialog.SelectedPath);
                }
            }
        }

        private async void HandleFolderSelected(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            SaveLastBrowseDirectory(path);
            IsLoadingProject = true;
            TargetPath = path;
            ProjectTree.Clear();
            HasSolution = false;
            IsScanReady = false;
            CurrentStatus = "Indexing solution files...";

            try
            {
                LogPipeline("Folder load started for '" + path + "'.");
                var scanner = ScannerFactory.CreateDefault();
                _loadedSolution = await Task.Run(() => scanner.ScanFolderAsync(path));

                PopulateTree(_loadedSolution);
                CalculateSummary(_loadedSolution);

                HasSolution = true;
                IsScanReady = true;
                CurrentStatus = "Ready to Scan";
                LogPipeline("Folder load completed. Projects=" + TotalProjects + " Files=" + TotalFiles + ".");
            }
            catch (Exception ex)
            {
                CurrentStatus = "Error loading folder: " + ex.Message;
                LogPipeline("Folder load failed: " + ex);
                MessageBox.Show(
                    "Failed to load the selected folder.\n\n" + ex.Message,
                    "ScanSharp Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                IsLoadingProject = false;
            }
        }

        private void PopulateTree(SolutionModel solution)
        {
            var root = new TreeNodeModel
            {
                Name = solution.SolutionName,
                Type = NodeType.Solution,
                FullPath = solution.SolutionPath,
                IsExpanded = true
            };

            foreach (var project in solution.Projects)
            {
                var projectNode = new TreeNodeModel
                {
                    Name = project.ProjectName,
                    Type = NodeType.Project,
                    FullPath = project.ProjectPath,
                    IsExpanded = true
                };
                root.Children.Add(projectNode);

                foreach (var file in project.Files)
                {
                    AddFileToProjectNode(projectNode, file);
                }
            }

            ProjectTree.Add(root);
        }

        private void AddFileToProjectNode(TreeNodeModel projectNode, string filePath)
        {
            var projectDirectory = Path.GetDirectoryName(projectNode.FullPath) ?? string.Empty;
            var relativePath = GetRelativePath(projectDirectory, filePath);
            var parts = relativePath.Split(Path.DirectorySeparatorChar);

            var currentParent = projectNode;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                var folderName = parts[i];
                var folderNode = currentParent.Children
                    .FirstOrDefault(child => child.Name == folderName && child.Type == NodeType.Folder);

                if (folderNode == null)
                {
                    folderNode = new TreeNodeModel
                    {
                        Name = folderName,
                        Type = NodeType.Folder,
                        FullPath = Path.Combine(currentParent.FullPath, folderName)
                    };
                    currentParent.Children.Add(folderNode);
                }

                currentParent = folderNode;
            }

            currentParent.Children.Add(new TreeNodeModel
            {
                Name = Path.GetFileName(filePath),
                Type = NodeType.File,
                FullPath = filePath,
                IsChecked = true
            });
        }

        private static string GetRelativePath(string fromPath, string toPath)
        {
            if (string.IsNullOrEmpty(fromPath))
            {
                return toPath;
            }

            if (!fromPath.EndsWith(Path.DirectorySeparatorChar.ToString()))
            {
                fromPath += Path.DirectorySeparatorChar;
            }

            var fromUri = new Uri(fromPath);
            var toUri = new Uri(toPath);
            var relativeUri = fromUri.MakeRelativeUri(toUri);
            return Uri.UnescapeDataString(relativeUri.ToString()).Replace('/', Path.DirectorySeparatorChar);
        }

        private void CalculateSummary(SolutionModel solution)
        {
            TotalProjects = solution.Projects.Count;
            TotalFiles = solution.TotalFileCount;
            CsFilesCount = 0;
            AspxFilesCount = 0;
            JsFilesCount = 0;
            CssFilesCount = 0;
            ConfigFilesCount = 0;
            XmlFilesCount = 0;

            foreach (var project in solution.Projects)
            {
                foreach (var file in project.Files)
                {
                    var extension = Path.GetExtension(file).ToLowerInvariant();
                    if (extension == ".cs")
                    {
                        CsFilesCount++;
                    }
                    else if (extension == ".aspx" || extension == ".ascx" || extension == ".master")
                    {
                        AspxFilesCount++;
                    }
                    else if (extension == ".js")
                    {
                        JsFilesCount++;
                    }
                    else if (extension == ".css")
                    {
                        CssFilesCount++;
                    }
                    else if (extension == ".config")
                    {
                        ConfigFilesCount++;
                    }
                    else if (extension == ".xml" || extension == ".feature")
                    {
                        XmlFilesCount++;
                    }
                }
            }

            EstimatedScanTime = (int)Math.Ceiling(TotalFiles / 100.0) + " minutes";
        }

        private void StartScanTimer()
        {
            _scanStopwatch = Stopwatch.StartNew();
            ElapsedTime = "00:00:00";
            EstimatedRemainingTime = "Calculating...";
            ScannedFiles = 0;
            TotalScanFiles = TotalFiles;
            RemainingFiles = TotalFiles;
            IssuesDetectedCount = 0;
            CurrentScanningFile = string.Empty;

            _uiTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _uiTimer.Tick += (s, e) =>
            {
                if (_scanStopwatch == null) return;
                var elapsed = _scanStopwatch.Elapsed;
                ElapsedTime = string.Format("{0:D2}:{1:D2}:{2:D2}", (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);

                if (ScannedFiles > 0 && TotalScanFiles > 0 && RemainingFiles > 0)
                {
                    double avgMsPerFile = elapsed.TotalMilliseconds / ScannedFiles;
                    double remainingMs = avgMsPerFile * RemainingFiles;
                    var remainingTs = TimeSpan.FromMilliseconds(remainingMs);
                    EstimatedRemainingTime = string.Format("{0:D2}:{1:D2}:{2:D2}", (int)remainingTs.TotalHours, remainingTs.Minutes, remainingTs.Seconds);
                }
                else if (RemainingFiles == 0 && ScannedFiles > 0)
                {
                    EstimatedRemainingTime = "00:00:00";
                }
            };
            _uiTimer.Start();
        }

        private void StopScanTimer()
        {
            _uiTimer?.Stop();
            _uiTimer = null;
            _scanStopwatch?.Stop();
            _scanStopwatch = null;
        }

        private async Task StartScanAsync()
        {
            if (_loadedSolution == null || IsScanning)
            {
                return;
            }

            // Configure active profile based on selected Code Categories
            var selectedCategories = CodeCategoryFilters
                .Where(c => c.IsSelected)
                .Select(c => c.CategoryName)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            string csharpPath = ScannerFactory.GetRulesJsonPath();
            if (File.Exists(csharpPath))
            {
                try
                {
                    string json = File.ReadAllText(csharpPath);
                    var config = JsonConvert.DeserializeObject<RulesRootConfig>(json);
                    if (config?.Rules != null)
                    {
                        var activeRuleIds = new HashSet<string>(
                            config.Rules
                                .Where(r => r.Enabled && selectedCategories.Contains(r.Category))
                                .Select(r => r.RuleId),
                            StringComparer.OrdinalIgnoreCase
                        );

                        ScannerFactory.ActiveProfile = new Core.Models.ProfileModel
                        {
                            ProfileName = "Selected Categories",
                            EnabledRuleIds = activeRuleIds
                        };
                    }
                }
                catch { }
            }

            IsScanning = true;
            ProgressValue = 0;
            CurrentStatus = "Preparing scan pipeline...";
            StartScanTimer();

            using (var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(PipelineTimeoutMinutes)))
            using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(timeoutCts.Token))
            {
                _scanCancellationTokenSource = linkedCts;
                var pipelineStopwatch = Stopwatch.StartNew();

                try
                {
                    LogPipeline("Pipeline started. Target='" + (_loadedSolution.SolutionPath ?? TargetPath) + "'.");
                    var progress = new Progress<PipelineProgressUpdate>(report =>
                    {
                        ProgressValue = Math.Max(0, Math.Min(100, report.ProgressPercentage));
                        CurrentStatus = report.StatusMessage;
                    });

                    var pipelineResult = await Task.Run(
                        () => RunFullPipelineAsync(_loadedSolution, progress, linkedCts.Token),
                        linkedCts.Token);

                    ProgressValue = 100;
                    CurrentStatus = "Scan complete. Opening dashboard...";
                    LogPipeline("Pipeline completed in " + pipelineStopwatch.Elapsed + ". Issues=" + pipelineResult.ScanResult.Issues.Count + ".");

                    await Application.Current.Dispatcher.InvokeAsync(() => OpenPostScanWindows(pipelineResult));
                }
                catch (OperationCanceledException)
                {
                    var timedOut = timeoutCts.IsCancellationRequested;
                    var timeoutText = PipelineTimeoutMinutes >= 60
                        ? (PipelineTimeoutMinutes / 60) + " hour"
                        : PipelineTimeoutMinutes + " minute";

                    CurrentStatus = timedOut
                        ? "Scan canceled after exceeding the " + timeoutText + " safety limit."
                        : "Scan canceled.";
                    LogPipeline("Pipeline canceled. TimedOut=" + timedOut + ".");

                    MessageBox.Show(
                        timedOut
                            ? "The scan exceeded the " + timeoutText + " safety limit and was canceled."
                            : "The scan was canceled before completion.",
                        "ScanSharp",
                        MessageBoxButton.OK,
                        timedOut ? MessageBoxImage.Warning : MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    CurrentStatus = "Error: " + ex.Message;
                    LogPipeline("Pipeline failed: " + ex);
                    MessageBox.Show(
                        "ScanSharp could not complete the scan pipeline.\n\n" + ex.Message,
                        "ScanSharp Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    pipelineStopwatch.Stop();
                    StopScanTimer();
                    IsScanning = false;
                    _scanCancellationTokenSource = null;
                }
            }
        }

        private async Task<ScanPipelineResult> RunFullPipelineAsync(
            SolutionModel solution,
            IProgress<PipelineProgressUpdate> progress,
            CancellationToken cancellationToken)
        {
            var scanner = ScannerFactory.CreateDefault();
            var designExtractor = new DesignExtractorService();
            var insightsService = new CodebaseInsightsService();

            ReportPipeline(progress, 2, "Loading solution...");
            LogPipeline("Step 1 started: load solution context.");
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            LogPipeline("Step 1 completed: solution context ready.");

            ReportPipeline(progress, 6, "Scanning...");
            LogPipeline("Step 2 started: scanning codebase.");
            var scanProgress = new Progress<ScanProgressReport>(report =>
            {
                var fileProgress = report.TotalFiles > 0 ? (double)report.FilesScanned / report.TotalFiles : 0d;
                var stageProgress = 6d + (fileProgress * 54d);

                ScannedFiles = report.FilesScanned;
                TotalScanFiles = report.TotalFiles;
                RemainingFiles = Math.Max(0, report.TotalFiles - report.FilesScanned);
                IssuesDetectedCount = report.IssuesDetected;
                CurrentScanningFile = report.CurrentFile;

                ReportPipeline(
                    progress,
                    stageProgress,
                    string.Format(
                        "Scanning {0} ({1}/{2})...",
                        string.IsNullOrWhiteSpace(report.CurrentFile) ? "files" : report.CurrentFile,
                        report.FilesScanned,
                        Math.Max(report.TotalFiles, 1)));
            });
            var scanResult = await scanner.ScanAsync(solution, scanProgress, cancellationToken, EnableDuplicateDetection);
            LogPipeline("Step 2 completed: issues=" + scanResult.Issues.Count + " errors=" + scanResult.Errors.Count + ".");

            ReportPipeline(progress, 64, "Extracting design...");
            LogPipeline("Step 3 started: extracting design model.");
            var designModel = await designExtractor.ExtractAsync(scanResult.Solution, cancellationToken);
            LogPipeline("Step 3 completed: projects=" + designModel.Projects.Count + ".");

            ReportPipeline(progress, 78, "Generating insights...");
            LogPipeline("Step 4 started: generating architecture insights.");
            var insightsModel = insightsService.Generate(designModel);
            LogPipeline("Step 4 completed: classes=" + insightsModel.TotalClasses + " interfaces=" + insightsModel.TotalInterfaces + ".");

            LogPipeline("Step 5 skipped: diagram generation removed.");

            ReportPipeline(progress, 96, "Preparing dashboard...");
            LogPipeline("Step 6 started: preparing dashboard handoff.");
            cancellationToken.ThrowIfCancellationRequested();
            LogPipeline("Step 6 completed: dashboard handoff ready.");

            return new ScanPipelineResult
            {
                ScanResult = scanResult,
                DesignModel = designModel,
                InsightsModel = insightsModel
            };
        }

        private void OpenPostScanWindows(ScanPipelineResult result)
        {
            var resultsVm = new ScanResultsViewModel(result.ScanResult);
            var resultsWindow = new Views.ScanResultsWindow(resultsVm);
            resultsWindow.Show();

            var dashboardWindow = new Views.DashboardWindow(result.ScanResult, result.DesignModel, result.InsightsModel)
            {
                Owner = resultsWindow
            };
            dashboardWindow.Show();

            var mainWindow = Application.Current.Windows.OfType<Views.MainWindow>().FirstOrDefault(window => window.IsActive)
                             ?? Application.Current.Windows.OfType<Views.MainWindow>().FirstOrDefault();
            mainWindow?.Close();
        }

        private void CancelScan()
        {
            _scanCancellationTokenSource?.Cancel();
            CurrentStatus = "Canceling scan...";
            LogPipeline("Cancellation requested by user.");
        }

        private static void ReportPipeline(IProgress<PipelineProgressUpdate> progress, double progressValue, string statusMessage)
        {
            progress?.Report(new PipelineProgressUpdate
            {
                ProgressPercentage = progressValue,
                StatusMessage = statusMessage
            });
        }

        private static void LogPipeline(string message)
        {
            try
            {
                lock (LogSync)
                {
                    File.AppendAllText(
                        PipelineLogPath,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine);
                }
            }
            catch
            {
            }
        }

        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    internal sealed class PipelineProgressUpdate
    {
        public double ProgressPercentage { get; set; }
        public string StatusMessage { get; set; }
    }

    internal sealed class ScanPipelineResult
    {
        public ScanResult ScanResult { get; set; }
        public SolutionDesignModel DesignModel { get; set; }
        public CodebaseInsightsModel InsightsModel { get; set; }
    }

    internal class RulesRootConfig
    {
        public System.Collections.Generic.List<RuleConfigItem> Rules { get; set; } = new System.Collections.Generic.List<RuleConfigItem>();
    }

    internal class RuleConfigItem
    {
        public string RuleId { get; set; }
        public string Category { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public string Severity { get; set; }
        public bool Enabled { get; set; }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Predicate<object> _canExecute;

        public RelayCommand(Action<object> execute, Predicate<object> canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public bool CanExecute(object parameter)
        {
            return _canExecute == null || _canExecute(parameter);
        }

        public void Execute(object parameter)
        {
            _execute(parameter);
        }

        public event EventHandler CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
    }
}
