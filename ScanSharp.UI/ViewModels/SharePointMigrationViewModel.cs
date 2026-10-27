using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using ScanSharp.Core.Services;
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace ScanSharp.UI.ViewModels
{
    public class CategorySelectionItem : INotifyPropertyChanged
    {
        private string _categoryName;
        private string _description;
        private string _tooltipTitle;
        private string _tooltipChecks;
        private string _tooltipBenefit;
        private string _impactBadge = "HIGH IMPACT";
        private bool _isSelected = true;

        public event PropertyChangedEventHandler PropertyChanged;

        public string CategoryName
        {
            get => _categoryName;
            set { _categoryName = value; OnPropertyChanged(); }
        }

        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        public string TooltipTitle
        {
            get => _tooltipTitle;
            set { _tooltipTitle = value; OnPropertyChanged(); }
        }

        public string TooltipChecks
        {
            get => _tooltipChecks;
            set { _tooltipChecks = value; OnPropertyChanged(); }
        }

        public string TooltipBenefit
        {
            get => _tooltipBenefit;
            set { _tooltipBenefit = value; OnPropertyChanged(); }
        }

        public string ImpactBadge
        {
            get => _impactBadge;
            set { _impactBadge = value; OnPropertyChanged(); }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        protected void OnPropertyChanged([CallerMemberName] string propName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }
    }

    public class SharePointMigrationViewModel : INotifyPropertyChanged
    {
        private string _targetPath;
        private bool _isScanning;
        private string _statusMessage = "Select a SharePoint 2016 .wsp package or solution folder to analyze.";
        private double _progressPercentage;
        private CancellationTokenSource _cts;
        private string _lastBrowsedDirectory;

        public event PropertyChangedEventHandler PropertyChanged;

        public string TargetPath
        {
            get => _targetPath;
            set
            {
                if (_targetPath != value)
                {
                    _targetPath = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanStartScan));
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        SaveLastDirectory(value);
                    }
                }
            }
        }

        public bool IsScanning
        {
            get => _isScanning;
            set
            {
                if (_isScanning != value)
                {
                    _isScanning = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(CanStartScan));
                }
            }
        }

        public bool CanStartScan => !string.IsNullOrWhiteSpace(TargetPath) && !IsScanning;

        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; OnPropertyChanged(); }
        }

        public double ProgressPercentage
        {
            get => _progressPercentage;
            set { _progressPercentage = value; OnPropertyChanged(); }
        }

        public ObservableCollection<CategorySelectionItem> Categories { get; } = new ObservableCollection<CategorySelectionItem>();

        public ICommand BrowseFolderCommand { get; }
        public ICommand BrowseWspCommand { get; }
        public ICommand StartMigrationScanCommand { get; }
        public ICommand CancelScanCommand { get; }

        public event Action<SPMigrationAnalysisResult> AnalysisCompleted;

        public SharePointMigrationViewModel()
        {
            _lastBrowsedDirectory = LoadLastDirectory();
            if (!string.IsNullOrWhiteSpace(_lastBrowsedDirectory) && Directory.Exists(_lastBrowsedDirectory))
            {
                TargetPath = _lastBrowsedDirectory;
            }

            BrowseFolderCommand = new RelayCommand(_ => BrowseFolder());
            BrowseWspCommand = new RelayCommand(_ => BrowseWspFile());
            StartMigrationScanCommand = new RelayCommand(async _ => await ExecuteScanAsync(), _ => CanStartScan);
            CancelScanCommand = new RelayCommand(_ => CancelScan(), _ => IsScanning);

            InitializeCategories();
        }

        private void InitializeCategories()
        {
            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "API Deprecation",
                Description = "SharePoint 2010 Workflows, InfoPath, Excel Services, SOAP Web Services",
                TooltipTitle = "API & Service Deprecations",
                ImpactBadge = "CRITICAL / HIGH",
                TooltipChecks = "Checks for legacy SharePoint 2010 Workflow engines, InfoPath Forms Services, Excel Services assembly references, and /_vti_bin/*.asmx SOAP web services.",
                TooltipBenefit = "These engines are completely retired in SharePoint SE. Early detection lets you migrate to Power Automate, Power Apps, and modern REST/CSOM endpoints before cutover."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Security",
                Description = "ACS OAuth Retirement, RunWithElevatedPrivileges, Direct SQL Queries, ViewState",
                TooltipTitle = "Security & Elevation Vulnerabilities",
                ImpactBadge = "CRITICAL VULNERABILITIES",
                TooltipChecks = "Checks for Azure Access Control Service (ACS) token flows, RunWithElevatedPrivileges System Account abuse, direct SQL Content DB queries, and XML XXE injection hazards.",
                TooltipBenefit = "Ensures full compliance with SharePoint SE modern Claims/OAuth token requirements and eliminates severe privilege escalation and data tampering vulnerabilities."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Client-Side",
                Description = "Legacy jQuery (1.x/2.x), SPServices, Deprecated JSOM, Export Plugins, Moment.js",
                TooltipTitle = "Client-Side & Frontend Scripts",
                ImpactBadge = "HIGH IMPACT",
                TooltipChecks = "Checks for vulnerable jQuery 1.x/2.x, unmaintained SPServices SOAP calls, legacy SP.SOD/ModalDialog JSOM, DOM table export plugins (table2excel, FileSaver, jszip), and deprecated Moment.js.",
                TooltipBenefit = "Guarantees front-end web parts render and execute cleanly in modern browsers (Edge/Chrome) and Fluent UI without DOM script collisions or runtime JS exceptions."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Full-Trust",
                Description = "Unmanaged SPSite memory leaks, GAC redirects, ISAPI/14|15, CAML > 5000",
                TooltipTitle = "Full-Trust Server-Side Code",
                ImpactBadge = "HIGH SEVERITY",
                TooltipChecks = "Checks for undisposed SPSite/SPWeb objects causing memory leaks, hardcoded /_layouts/15/ subsite path breaks, unindexed CAML queries breaching 5,000 items threshold, and synchronous timer jobs.",
                TooltipBenefit = "Prevents w3wp worker process crashes, excessive server memory consumption, and database throttling in high-load SharePoint SE farm deployments."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Branding",
                Description = "Legacy master pages (seattle/oslo), corev15.css, Composed Looks",
                TooltipTitle = "Branding, UI & Master Pages",
                ImpactBadge = "MEDIUM SEVERITY",
                TooltipChecks = "Checks for custom seattle/oslo master pages, direct CSS references to corev15.css, legacy .spcolor palette files, and deprecated ASP.NET navigation controls.",
                TooltipBenefit = "Avoids broken CSS stylesheet layouts, missing Ribbon actions, and responsive layout distortion across SharePoint SE modern page experiences."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Workflow",
                Description = "Designer 2013 .xaml workflows, Nintex, K2 blackpearl custom actions",
                TooltipTitle = "Workflows & Custom Actions",
                ImpactBadge = "HIGH IMPACT",
                TooltipChecks = "Checks for SharePoint Designer 2013 .xaml workflow files, Nintex Workflow binary assemblies, and K2 blackpearl workflow actions.",
                TooltipBenefit = "Identifies non-portable workflow definitions that must be modernized using Power Automate cloud flows or Azure Logic Apps integrations."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Authentication",
                Description = "Classic NTLM auth, unreviewed Anonymous access, custom login STS",
                TooltipTitle = "Authentication & Identity Management",
                ImpactBadge = "MEDIUM SEVERITY",
                TooltipChecks = "Checks for Windows NTLM-only authentication modes, unreviewed AllowAnonymous web flags, and legacy TLS 1.0/1.1 protocols in web.config.",
                TooltipBenefit = "Aligns your web applications with SharePoint SE mandatory TLS 1.2+ protocols and modern OpenID Connect (OIDC) / SAML 2.0 federation."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Infrastructure",
                Description = "STSADM.exe removal, target .NET < 4.8, SQL DB compat level < 150, PowerShell",
                TooltipTitle = "Infrastructure & Prerequisites",
                ImpactBadge = "CRITICAL PREREQUISITES",
                TooltipChecks = "Checks for removed STSADM.exe CLI tools, project files targeting .NET < 4.8, SQL Server DB compatibility levels < 150, and legacy PowerShell snap-ins.",
                TooltipBenefit = "Ensures solutions compile against .NET Framework 4.8 and satisfy all OS (Windows Server 2022) and Database (SQL Server 2019+) prerequisite baselines."
            });

            Categories.Add(new CategorySelectionItem
            {
                CategoryName = "Third-Party",
                Description = "EOL unsupported third-party add-ins and controls",
                TooltipTitle = "Third-Party & Vendor Add-Ins",
                ImpactBadge = "INFORMATIONAL",
                TooltipChecks = "Checks for legacy third-party vendor assemblies (e.g. Duet Enterprise SAP integrations, old PDF viewers) that lack SE support.",
                TooltipBenefit = "Provides visibility into external dependencies so vendor upgrades or custom SPFx replacements can be scheduled proactively."
            });
        }

        private void BrowseFolder()
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Select SharePoint 2016 Solution Directory";
                
                string initialDir = !string.IsNullOrWhiteSpace(TargetPath) && Directory.Exists(TargetPath)
                    ? TargetPath
                    : (!string.IsNullOrWhiteSpace(_lastBrowsedDirectory) && Directory.Exists(_lastBrowsedDirectory) ? _lastBrowsedDirectory : null);

                if (!string.IsNullOrWhiteSpace(initialDir))
                {
                    dialog.SelectedPath = initialDir;
                }

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    TargetPath = dialog.SelectedPath;
                    _lastBrowsedDirectory = dialog.SelectedPath;
                    SaveLastDirectory(dialog.SelectedPath);
                }
            }
        }

        private void BrowseWspFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "SharePoint WSP Package (*.wsp)|*.wsp|All Files (*.*)|*.*",
                Title = "Select SharePoint Solution Package (.wsp)"
            };

            string initialDir = !string.IsNullOrWhiteSpace(TargetPath)
                ? (Directory.Exists(TargetPath) ? TargetPath : Path.GetDirectoryName(TargetPath))
                : (!string.IsNullOrWhiteSpace(_lastBrowsedDirectory) && Directory.Exists(_lastBrowsedDirectory) ? _lastBrowsedDirectory : null);

            if (!string.IsNullOrWhiteSpace(initialDir) && Directory.Exists(initialDir))
            {
                dialog.InitialDirectory = initialDir;
            }

            if (dialog.ShowDialog() == true)
            {
                TargetPath = dialog.FileName;
                _lastBrowsedDirectory = Path.GetDirectoryName(dialog.FileName);
                SaveLastDirectory(_lastBrowsedDirectory);
            }
        }

        private static string GetSettingsFilePath()
        {
            var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScanSharp");
            if (!Directory.Exists(appData)) Directory.CreateDirectory(appData);
            return Path.Combine(appData, "last_sp_dir.txt");
        }

        private static string LoadLastDirectory()
        {
            try
            {
                var file = GetSettingsFilePath();
                if (File.Exists(file))
                {
                    var path = File.ReadAllText(file).Trim();
                    if (Directory.Exists(path)) return path;
                    if (File.Exists(path)) return Path.GetDirectoryName(path);
                }
            }
            catch { }
            return null;
        }

        private static void SaveLastDirectory(string path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return;
                var dir = Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                {
                    File.WriteAllText(GetSettingsFilePath(), dir);
                }
            }
            catch { }
        }

        private async Task ExecuteScanAsync()
        {
            if (string.IsNullOrWhiteSpace(TargetPath)) return;

            IsScanning = true;
            ProgressPercentage = 0;
            StatusMessage = "Initializing SharePoint Subscription Edition Migration Scanner...";
            _cts = new CancellationTokenSource();

            try
            {
                var scanner = ScannerFactory.CreateSharePointMigrationScanner();
                var progress = new Progress<ScanProgressReport>(report =>
                {
                    double pct = report.TotalFiles > 0 ? (report.FilesScanned * 100.0 / report.TotalFiles) : 0;
                    ProgressPercentage = Math.Min(100.0, Math.Max(0.0, pct));
                    StatusMessage = $"Scanning {Path.GetFileName(report.CurrentFile)} ({report.FilesScanned}/{report.TotalFiles})...";
                });

                var result = await scanner.ScanSharePointSolutionAsync(TargetPath, progress, _cts.Token);
                StatusMessage = $"Migration Scan Complete! Grade: {result.Grade} ({result.ScorePercentage}%)";

                AnalysisCompleted?.Invoke(result);
            }
            catch (OperationCanceledException)
            {
                StatusMessage = "Scan cancelled by user.";
            }
            catch (Exception ex)
            {
                StatusMessage = $"Scan Error: {ex.Message}";
                MessageBox.Show($"SharePoint SE Migration Scan failed: {ex.Message}", "Migration Audit Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsScanning = false;
            }
        }

        private void CancelScan()
        {
            _cts?.Cancel();
        }

        protected void OnPropertyChanged([CallerMemberName] string propName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }
    }
}
