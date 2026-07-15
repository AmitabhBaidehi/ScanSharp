using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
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
        
        private bool _isExporting;
        private double _exportProgress;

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

        public string[] Severities { get; }
        public string[] Categories { get; }
        public string[] Projects { get; }

        public ICommand ExportPdfCommand { get; }
        public ICommand ExportExcelCommand { get; }
        public ICommand NewScanCommand { get; }
        public ICommand ClearFiltersCommand { get; }
        public ICommand ShowDashboardCommand { get; }

        public ScanResultsViewModel(ScanResult scanResult)
        {
            _scanResult = scanResult;
            _allIssues = scanResult.Issues.OrderByDescending(i => i.Severity).ToList();
            _filteredIssues = new ObservableCollection<CodeIssue>(_allIssues.Where(i => !i.IsSuppressed));

            ExportPdfCommand = new RelayCommand(_ => ExportPdf());
            ExportExcelCommand = new RelayCommand(_ => ExportExcel());
            NewScanCommand = new RelayCommand(_ => NewScan());
            ClearFiltersCommand = new RelayCommand(_ => ClearFilters());
            ShowDashboardCommand = new RelayCommand(_ => new Views.DashboardWindow(_scanResult).Show());

            Severities = new[] { "All", "Critical", "High", "Medium", "Low" };
            Categories = new[] { "All" }.Concat(_allIssues.Where(i => !i.IsSuppressed).Select(i => i.IssueType).Distinct().OrderBy(c => c)).ToArray();
            Projects = new[] { "All" }.Concat(_allIssues.Where(i => !i.IsSuppressed).Select(i => i.ProjectName).Distinct().OrderBy(p => p)).ToArray();
        }

        private void ApplyFilters()
        {
            var filtered = _allIssues.AsEnumerable();

            if (!ShowSuppressedIssues)
                filtered = filtered.Where(i => !i.IsSuppressed);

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
                        generator.Generate(_scanResult, dialog.FileName, progressReporter);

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
                try
                {
                    new ExcelReportGenerator().ExportToExcel(_scanResult, dialog.FileName);
                    if (System.Windows.MessageBox.Show("Report exported successfully. Open file?", "Export Success", System.Windows.MessageBoxButton.YesNo) == System.Windows.MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
                    }
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show("Failed to export Excel: " + ex.Message, "Error", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
            }
        }

        private void NewScan()
        {
            var main = new Views.MainWindow();
            main.Show();
            System.Windows.Application.Current.Windows.OfType<Views.ScanResultsWindow>().FirstOrDefault()?.Close();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
