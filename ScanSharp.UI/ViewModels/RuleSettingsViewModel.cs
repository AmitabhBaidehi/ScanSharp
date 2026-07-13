using Newtonsoft.Json;
using ScanSharp.UI.ViewModels;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Data;

namespace ScanSharp.UI.ViewModels
{
    public class RuleSettingItem : INotifyPropertyChanged
    {
        private bool _isEnabled;
        private string _ruleId = string.Empty;
        private string _category = string.Empty;
        private string _severity = string.Empty;
        private string _description = string.Empty;
        private string _recommendation = string.Empty;

        public string RuleId
        {
            get => _ruleId;
            set { _ruleId = value; OnPropertyChanged(); }
        }

        public string Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); }
        }

        public string Severity
        {
            get => _severity;
            set { _severity = value; OnPropertyChanged(); }
        }

        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        public string Recommendation
        {
            get => _recommendation;
            set { _recommendation = value; OnPropertyChanged(); }
        }

        public bool IsEnabled
        {
            get => _isEnabled;
            set { _isEnabled = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class RuleSettingsViewModel : INotifyPropertyChanged
    {
        private ObservableCollection<RuleSettingItem> _rules =
            new ObservableCollection<RuleSettingItem>();
        private ICollectionView _rulesView;
        private RuleSettingItem _selectedRule;
        private string _selectedCategory = "All";

        public ICollectionView RulesView => _rulesView;

        public RuleSettingItem SelectedRule
        {
            get => _selectedRule;
            set { _selectedRule = value; OnPropertyChanged(); }
        }

        public string SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                _selectedCategory = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        public List<string> Categories { get; } = new List<string>
        {
            "All", "Documentation", "DeadCode", "Naming", "Complexity",
            "Security", "Performance", "AspNet", "SharePoint", "JavaScript", "Css", "Config"
        };

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand EnableAllCommand { get; }
        public ICommand DisableAllCommand { get; }
        public ICommand ResetDefaultCommand { get; }
        public ICommand AddRuleCommand { get; }
        public ICommand RemoveRuleCommand { get; }

        public RuleSettingsViewModel()
        {
            _rulesView        = CollectionViewSource.GetDefaultView(_rules);
            _rulesView.Filter = FilterRules;

            LoadRules();
            SaveCommand         = new RelayCommand(_ => Save());
            CancelCommand       = new RelayCommand(_ => Cancel());
            EnableAllCommand    = new RelayCommand(_ => ToggleAll(true));
            DisableAllCommand   = new RelayCommand(_ => ToggleAll(false));
            ResetDefaultCommand = new RelayCommand(_ => ResetToDefault());
            AddRuleCommand      = new RelayCommand(_ => AddNewRule());
            RemoveRuleCommand   = new RelayCommand(
                _ => RemoveSelectedRule(),
                _ => SelectedRule != null);
        }

        private bool FilterRules(object obj)
        {
            var rule = obj as RuleSettingItem;
            if (rule == null) return false;
            if (SelectedCategory == "All") return true;
            return rule.Category.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase);
        }

        private void LoadRules()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            if (File.Exists(path))
            {
                var json   = File.ReadAllText(path);
                var config = JsonConvert.DeserializeObject<RulesRoot>(json);
                if (config != null)
                {
                    _rules.Clear();
                    foreach (var rule in config.Rules)
                        _rules.Add(rule);

                    _rulesView.Refresh();
                }
            }
        }

        private void ApplyFilter()
        {
            _rulesView.Refresh();
        }

        private void ToggleAll(bool enabled)
        {
            foreach (RuleSettingItem rule in _rulesView)
                rule.IsEnabled = enabled;
        }

        private void ResetToDefault()
        {
            foreach (var rule in _rules)
                rule.IsEnabled = true;
        }

        private void Save()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
            var config  = new RulesRoot { Rules = _rules.ToList() };
            var json    = JsonConvert.SerializeObject(config, Formatting.Indented);
            File.WriteAllText(path, json);

            System.Windows.MessageBox.Show("Settings saved successfully.", "Success",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void Cancel()
        {
            // Close window logic handled in View
        }

        private void AddNewRule()
        {
            var newRule = new RuleSettingItem
            {
                RuleId         = "NEW_" + (_rules.Count + 1),
                Category       = SelectedCategory == "All" ? "Security" : SelectedCategory,
                Severity       = "Medium",
                Description    = "New rule description",
                Recommendation = "Recommendation logic",
                IsEnabled      = true
            };
            _rules.Add(newRule);
            SelectedRule = newRule;
            _rulesView.Refresh();
        }

        private void RemoveSelectedRule()
        {
            if (SelectedRule != null)
            {
                var res = System.Windows.MessageBox.Show(
                    "Are you sure you want to remove rule " + SelectedRule.RuleId + "?",
                    "Confirm Delete",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (res == MessageBoxResult.Yes)
                {
                    _rules.Remove(SelectedRule);
                    SelectedRule = null;
                    _rulesView.Refresh();
                }
            }
        }

        private class RulesRoot
        {
            public List<RuleSettingItem> Rules { get; set; } = new List<RuleSettingItem>();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
