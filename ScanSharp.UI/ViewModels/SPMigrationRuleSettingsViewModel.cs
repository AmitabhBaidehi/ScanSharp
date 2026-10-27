using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;

namespace ScanSharp.UI.ViewModels
{
    public class SPMigrationRuleItemViewModel : INotifyPropertyChanged
    {
        private SPMigrationRuleModel _model;

        public SPMigrationRuleItemViewModel(SPMigrationRuleModel model)
        {
            _model = model ?? new SPMigrationRuleModel();
        }

        public SPMigrationRuleModel Model => _model;

        public string RuleId
        {
            get => _model.RuleId;
            set { _model.RuleId = value; OnPropertyChanged(); }
        }

        public string Category
        {
            get => _model.Category;
            set { _model.Category = value; OnPropertyChanged(); }
        }

        public string Severity
        {
            get => _model.Severity;
            set { _model.Severity = value; OnPropertyChanged(); }
        }

        public string Title
        {
            get => _model.Title;
            set { _model.Title = value; OnPropertyChanged(); }
        }

        public string Description
        {
            get => _model.Description;
            set { _model.Description = value; OnPropertyChanged(); }
        }

        public string Recommendation
        {
            get => _model.Recommendation;
            set { _model.Recommendation = value; OnPropertyChanged(); }
        }

        public string Pattern
        {
            get => _model.Pattern;
            set { _model.Pattern = value; OnPropertyChanged(); }
        }

        public double BaseEffortHours
        {
            get => _model.BaseEffortHours;
            set { _model.BaseEffortHours = value; OnPropertyChanged(); }
        }

        public double EffortPerViolationHours
        {
            get => _model.EffortPerViolationHours;
            set { _model.EffortPerViolationHours = value; OnPropertyChanged(); }
        }

        public string FixExample
        {
            get => _model.FixExample;
            set { _model.FixExample = value; OnPropertyChanged(); }
        }

        public string FileTypesText
        {
            get => _model.FileTypes != null ? string.Join(", ", _model.FileTypes) : string.Empty;
            set
            {
                _model.FileTypes = value?.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                                         .Select(f => f.Trim().ToLower())
                                         .ToList() ?? new List<string>();
                OnPropertyChanged();
            }
        }

        public bool Enabled
        {
            get => _model.Enabled;
            set { _model.Enabled = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }
    }

    public class SPMigrationRuleSettingsViewModel : INotifyPropertyChanged
    {
        private string _searchText = string.Empty;
        private string _selectedCategory = "All Categories";
        private string _selectedStatus = "All";
        private SPMigrationRuleItemViewModel _selectedRule;

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<SPMigrationRuleItemViewModel> Rules { get; } = new ObservableCollection<SPMigrationRuleItemViewModel>();
        public ObservableCollection<string> Categories { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> StatusOptions { get; } = new ObservableCollection<string> { "All", "Enabled Only", "Disabled Only" };

        public ICollectionView FilteredRules { get; }

        public string SearchText
        {
            get => _searchText;
            set
            {
                if (_searchText != value)
                {
                    _searchText = value;
                    OnPropertyChanged();
                    FilteredRules.Refresh();
                }
            }
        }

        public string SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (_selectedCategory != value)
                {
                    _selectedCategory = value;
                    OnPropertyChanged();
                    FilteredRules.Refresh();
                }
            }
        }

        public string SelectedStatus
        {
            get => _selectedStatus;
            set
            {
                if (_selectedStatus != value)
                {
                    _selectedStatus = value;
                    OnPropertyChanged();
                    FilteredRules.Refresh();
                }
            }
        }

        public SPMigrationRuleItemViewModel SelectedRule
        {
            get => _selectedRule;
            set { _selectedRule = value; OnPropertyChanged(); }
        }

        public int TotalCount => Rules.Count;
        public int EnabledCount => Rules.Count(r => r.Enabled);
        public int DisabledCount => Rules.Count(r => !r.Enabled);

        public ICommand EnableAllCommand { get; }
        public ICommand DisableAllCommand { get; }
        public ICommand AddRuleCommand { get; }
        public ICommand EditRuleCommand { get; }
        public ICommand DeleteRuleCommand { get; }
        public ICommand ExportExcelCommand { get; }
        public ICommand ImportExcelCommand { get; }
        public ICommand SaveCommand { get; }

        public event Action RequestClose;
        public event Func<SPMigrationRuleModel, bool> RequestEditRule;

        public SPMigrationRuleSettingsViewModel()
        {
            FilteredRules = CollectionViewSource.GetDefaultView(Rules);
            FilteredRules.Filter = FilterRule;

            EnableAllCommand = new RelayCommand(_ => SetAllEnabled(true));
            DisableAllCommand = new RelayCommand(_ => SetAllEnabled(false));
            AddRuleCommand = new RelayCommand(_ => AddRule());
            EditRuleCommand = new RelayCommand(_ => EditRule(SelectedRule), _ => SelectedRule != null);
            DeleteRuleCommand = new RelayCommand(_ => DeleteRule(SelectedRule), _ => SelectedRule != null);
            ExportExcelCommand = new RelayCommand(_ => ExportToExcel());
            ImportExcelCommand = new RelayCommand(_ => ImportFromExcel());
            SaveCommand = new RelayCommand(_ => SaveSettings());

            LoadRulesData();
        }

        private void LoadRulesData()
        {
            Rules.Clear();
            var rawModels = SPMigrationRuleService.LoadRules();
            foreach (var m in rawModels)
            {
                var item = new SPMigrationRuleItemViewModel(m);
                item.PropertyChanged += (s, e) => UpdateCounts();
                Rules.Add(item);
            }

            RebuildCategories();
            UpdateCounts();
        }

        private void RebuildCategories()
        {
            Categories.Clear();
            Categories.Add("All Categories");
            var cats = Rules.Select(r => r.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c => c);
            foreach (var c in cats) Categories.Add(c);
        }

        private void UpdateCounts()
        {
            OnPropertyChanged(nameof(TotalCount));
            OnPropertyChanged(nameof(EnabledCount));
            OnPropertyChanged(nameof(DisabledCount));
        }

        private bool FilterRule(object obj)
        {
            if (!(obj is SPMigrationRuleItemViewModel rule)) return false;

            if (!string.IsNullOrWhiteSpace(SelectedCategory) && !SelectedCategory.Equals("All Categories", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.Equals(rule.Category, SelectedCategory, StringComparison.OrdinalIgnoreCase)) return false;
            }

            if (SelectedStatus == "Enabled Only" && !rule.Enabled) return false;
            if (SelectedStatus == "Disabled Only" && rule.Enabled) return false;

            if (!string.IsNullOrWhiteSpace(SearchText))
            {
                string search = SearchText.Trim().ToLower();
                bool matchId = rule.RuleId.ToLower().Contains(search);
                bool matchTitle = rule.Title.ToLower().Contains(search);
                bool matchDesc = rule.Description.ToLower().Contains(search);
                bool matchCategory = rule.Category.ToLower().Contains(search);
                if (!matchId && !matchTitle && !matchDesc && !matchCategory) return false;
            }

            return true;
        }

        private void SetAllEnabled(bool state)
        {
            foreach (SPMigrationRuleItemViewModel r in FilteredRules)
            {
                r.Enabled = state;
            }
            UpdateCounts();
        }

        private void AddRule()
        {
            var newModel = new SPMigrationRuleModel
            {
                RuleId = $"SPM{Rules.Count + 1:D3}",
                Category = "General",
                Severity = "Medium",
                Title = "Custom Migration Rule",
                Description = "Custom SharePoint SE Migration Rule",
                Enabled = true,
                BaseEffortHours = 4.0,
                EffortPerViolationHours = 0.5
            };

            if (RequestEditRule != null)
            {
                if (RequestEditRule.Invoke(newModel))
                {
                    var item = new SPMigrationRuleItemViewModel(newModel);
                    item.PropertyChanged += (s, e) => UpdateCounts();
                    Rules.Add(item);
                    RebuildCategories();
                    UpdateCounts();
                    SelectedRule = item;
                }
            }
        }

        private void EditRule(SPMigrationRuleItemViewModel item)
        {
            if (item == null) return;
            if (RequestEditRule != null)
            {
                if (RequestEditRule.Invoke(item.Model))
                {
                    // Refresh view model properties from model
                    item.RuleId = item.Model.RuleId;
                    item.Category = item.Model.Category;
                    item.Severity = item.Model.Severity;
                    item.Title = item.Model.Title;
                    item.Description = item.Model.Description;
                    item.Recommendation = item.Model.Recommendation;
                    item.Pattern = item.Model.Pattern;
                    item.BaseEffortHours = item.Model.BaseEffortHours;
                    item.EffortPerViolationHours = item.Model.EffortPerViolationHours;
                    item.FixExample = item.Model.FixExample;
                    item.FileTypesText = item.Model.FileTypes != null ? string.Join(", ", item.Model.FileTypes) : "";
                    item.Enabled = item.Model.Enabled;

                    RebuildCategories();
                    FilteredRules.Refresh();
                }
            }
        }

        private void DeleteRule(SPMigrationRuleItemViewModel item)
        {
            if (item == null) return;
            var confirm = MessageBox.Show($"Are you sure you want to delete rule '{item.RuleId} — {item.Title}'?", "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (confirm == MessageBoxResult.Yes)
            {
                Rules.Remove(item);
                RebuildCategories();
                UpdateCounts();
            }
        }

        private void ExportToExcel()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"SharePoint_SE_Migration_Rules_Inventory_{DateTime.Now:yyyyMMdd}.xlsx",
                Title = "Export SharePoint SE Migration Rules to Excel"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    SPMigrationRuleService.ExportToExcel(dialog.FileName, Rules.Select(r => r.Model));
                    MessageBox.Show($"SharePoint SE Migration rules inventory successfully exported to:\n{dialog.FileName}", "Export Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to export rules to Excel: {ex.Message}", "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ImportFromExcel()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Excel Workbook (*.xlsx)|*.xlsx|All Files (*.*)|*.*",
                Title = "Import SharePoint SE Migration Rules from Excel"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    var result = SPMigrationRuleService.ImportFromExcel(dialog.FileName, Rules.Select(r => r.Model));
                    LoadRulesData();
                    MessageBox.Show($"Import Complete!\n• Total Imported: {result.TotalImported}\n• Added: {result.AddedCount}\n• Updated: {result.UpdatedCount}\n• Removed/Disabled: {result.RemovedOrDisabledCount}", "Import Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to import rules from Excel: {ex.Message}", "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void SaveSettings()
        {
            try
            {
                SPMigrationRuleService.SaveRules(Rules.Select(r => r.Model).ToList());
                MessageBox.Show("SharePoint SE Migration Rule Settings saved successfully!", "Save Success", MessageBoxButton.OK, MessageBoxImage.Information);
                RequestClose?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save SharePoint SE Migration rule settings: {ex.Message}", "Save Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        protected void OnPropertyChanged([CallerMemberName] string propName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propName));
        }
    }
}
