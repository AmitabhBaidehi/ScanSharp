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

        private string _pattern = string.Empty;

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

        public string Pattern
        {
            get => _pattern;
            set { _pattern = value; OnPropertyChanged(); }
        }

        [JsonProperty("Enabled")]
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
        private bool _isDirty = false;
        private ObservableCollection<RuleSettingItem> _rules =
            new ObservableCollection<RuleSettingItem>();
        private ICollectionView _rulesView;
        private RuleSettingItem _selectedRule;
        private string _selectedCategory = "All";

        private ObservableCollection<string> _profiles = new ObservableCollection<string>();
        private string _selectedProfileName;

        public ICollectionView RulesView => _rulesView;

        public RuleSettingItem SelectedRule
        {
            get => _selectedRule;
            set
            {
                _selectedRule = value;
                OnPropertyChanged();
                OnPropertyChanged("IsCustomRuleSelected");
            }
        }

        public bool IsCustomRuleSelected => SelectedRule != null && !_compiledRuleIds.Contains(SelectedRule.RuleId);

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

        public ObservableCollection<string> Profiles => _profiles;

        private bool _isLoadingProfile = false;

        public string SelectedProfileName
        {
            get => _selectedProfileName;
            set
            {
                _selectedProfileName = value;
                OnPropertyChanged();
                if (!_isLoadingProfile)
                {
                    LoadProfile(false);
                }
            }
        }

        private HashSet<string> _compiledRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public List<string> Categories { get; } = new List<string>
        {
            "All", "Documentation", "DeadCode", "Naming", "Complexity",
            "Security", "Performance", "AspNet", "SharePoint", "JavaScript", "Css", "Config"
        };

        public List<string> RuleCategories { get; } = new List<string>
        {
            "Documentation", "DeadCode", "Naming", "Complexity",
            "Security", "Performance", "AspNet", "SharePoint", "JavaScript", "Css", "Config"
        };

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand EnableAllCommand { get; }
        public ICommand DisableAllCommand { get; }
        public ICommand ResetDefaultCommand { get; }
        public ICommand AddRuleCommand { get; }
        public ICommand RemoveRuleCommand { get; }

        public ICommand LoadProfileCommand { get; }
        public ICommand SaveProfileCommand { get; }
        public ICommand DeleteProfileCommand { get; }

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
                _ => SelectedRule != null && !_compiledRuleIds.Contains(SelectedRule.RuleId));

            // Seed example profiles on window open in case they haven't been seeded yet
            string rulesPath = Core.Scanner.ScannerFactory.GetRulesJsonPath();
            string profilesDir = Core.Scanner.ScannerFactory.GetProfilesDirectory();
            Core.Scanner.ScannerFactory.SeedExampleProfiles(profilesDir, rulesPath);

            // Populate compiled rules list
            var ruleLoader = new ScanSharp.Core.Rules.RuleLoader();
            try
            {
                var compiledRules = ruleLoader.LoadAll(rulesPath);
                foreach (var r in compiledRules)
                {
                    _compiledRuleIds.Add(r.RuleId);
                }
            }
            catch
            {
                // Fail-safe
            }

            // Load profiles
            LoadProfilesList();

            LoadProfileCommand = new RelayCommand(_ => LoadProfile(true));
            SaveProfileCommand = new RelayCommand(_ => SaveCurrentAsProfile());
            DeleteProfileCommand = new RelayCommand(_ => DeleteProfile());
        }

        private void LoadProfilesList()
        {
            _isLoadingProfile = true;
            try
            {
                _profiles.Clear();
                _profiles.Add("All Rules");

                string profilesDir = Core.Scanner.ScannerFactory.GetProfilesDirectory();
                if (Directory.Exists(profilesDir))
                {
                    foreach (var file in Directory.GetFiles(profilesDir, "*.json"))
                    {
                        try
                        {
                            var json = File.ReadAllText(file);
                            var profile = JsonConvert.DeserializeObject<Core.Models.ProfileModel>(json);
                            if (profile != null && !string.IsNullOrEmpty(profile.ProfileName))
                            {
                                _profiles.Add(profile.ProfileName);
                            }
                        }
                        catch
                        {
                            // Ignore
                        }
                    }
                }

                if (Core.Scanner.ScannerFactory.ActiveProfile != null)
                {
                    SelectedProfileName = Core.Scanner.ScannerFactory.ActiveProfile.ProfileName;
                }
                else
                {
                    SelectedProfileName = "All Rules";
                }
            }
            finally
            {
                _isLoadingProfile = false;
            }
        }

        private void LoadProfile(bool showMessage = false)
        {
            if (!_isLoadingProfile && _isDirty)
            {
                var result = System.Windows.MessageBox.Show(
                    "You have unsaved changes. Do you want to discard them and switch profile?",
                    "Unsaved Changes",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result == MessageBoxResult.No)
                {
                    _isLoadingProfile = true;
                    try
                    {
                        if (Core.Scanner.ScannerFactory.ActiveProfile != null)
                            SelectedProfileName = Core.Scanner.ScannerFactory.ActiveProfile.ProfileName;
                        else
                            SelectedProfileName = "All Rules";
                    }
                    finally
                    {
                        _isLoadingProfile = false;
                    }
                    return;
                }
            }

            _isDirty = false;

            if (string.IsNullOrEmpty(SelectedProfileName) || SelectedProfileName == "All Rules")
            {
                Core.Scanner.ScannerFactory.ActiveProfile = null;
                _isLoadingProfile = true;
                try
                {
                    foreach (var rule in _rules)
                    {
                        rule.IsEnabled = true;
                    }
                }
                finally
                {
                    _isLoadingProfile = false;
                }
                _rulesView.Refresh();
                if (showMessage)
                {
                    System.Windows.MessageBox.Show("Profile 'All Rules' loaded. Session-level filters cleared.", "Profile Loaded", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return;
            }

            string profilesDir = Core.Scanner.ScannerFactory.GetProfilesDirectory();
            string profilePath = Path.Combine(profilesDir, SelectedProfileName + ".json");
            if (File.Exists(profilePath))
            {
                try
                {
                    var json = File.ReadAllText(profilePath);
                    var profile = JsonConvert.DeserializeObject<Core.Models.ProfileModel>(json);
                    if (profile != null)
                    {
                        Core.Scanner.ScannerFactory.ActiveProfile = profile;
                        _isLoadingProfile = true;
                        try
                        {
                            foreach (var rule in _rules)
                            {
                                rule.IsEnabled = profile.EnabledRuleIds.Contains(rule.RuleId);
                            }
                        }
                        finally
                        {
                            _isLoadingProfile = false;
                        }
                        _rulesView.Refresh();
                        if (showMessage)
                        {
                            System.Windows.MessageBox.Show($"Profile '{profile.ProfileName}' loaded successfully for this session.", "Profile Loaded", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show("Failed to load profile: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void SaveCurrentAsProfile()
        {
            string profileName = ShowInputDialog("Save Profile", "Enter a name for the new profile:");
            if (string.IsNullOrEmpty(profileName)) return;

            profileName = profileName.Trim();
            if (profileName.Equals("All Rules", StringComparison.OrdinalIgnoreCase))
            {
                System.Windows.MessageBox.Show("Cannot overwrite standard 'All Rules' profile.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var enabledRuleIds = new HashSet<string>(
                _rules.Where(r => r.IsEnabled).Select(r => r.RuleId),
                StringComparer.OrdinalIgnoreCase
            );

            var profile = new Core.Models.ProfileModel
            {
                ProfileName = profileName,
                EnabledRuleIds = enabledRuleIds,
                CreatedDate = DateTime.UtcNow
            };

            try
            {
                string profilesDir = Core.Scanner.ScannerFactory.GetProfilesDirectory();
                string filePath = Path.Combine(profilesDir, profileName + ".json");
                string json = JsonConvert.SerializeObject(profile, Formatting.Indented);
                File.WriteAllText(filePath, json);

                LoadProfilesList();
                SelectedProfileName = profileName;

                System.Windows.MessageBox.Show($"Profile '{profileName}' saved successfully.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("Failed to save profile: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DeleteProfile()
        {
            if (string.IsNullOrEmpty(SelectedProfileName) || SelectedProfileName == "All Rules")
            {
                System.Windows.MessageBox.Show("Cannot delete the default 'All Rules' profile.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = System.Windows.MessageBox.Show(
                $"Are you sure you want to delete profile '{SelectedProfileName}'?",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    string profilesDir = Core.Scanner.ScannerFactory.GetProfilesDirectory();
                    string filePath = Path.Combine(profilesDir, SelectedProfileName + ".json");
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }

                    if (Core.Scanner.ScannerFactory.ActiveProfile != null && Core.Scanner.ScannerFactory.ActiveProfile.ProfileName == SelectedProfileName)
                    {
                        Core.Scanner.ScannerFactory.ActiveProfile = null;
                    }

                    LoadProfilesList();
                    System.Windows.MessageBox.Show("Profile deleted successfully.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show("Failed to delete profile: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private string ShowInputDialog(string title, string prompt, string defaultVal = "")
        {
            var dialog = new Window
            {
                Title = title,
                Width = 350,
                Height = 150,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                Background = System.Windows.Media.Brushes.White,
                ShowInTaskbar = false
            };

            var grid = new System.Windows.Controls.Grid { Margin = new Thickness(15) };
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new System.Windows.GridLength(10) });
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new System.Windows.GridLength(15) });
            grid.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = System.Windows.GridLength.Auto });

            var label = new System.Windows.Controls.TextBlock { Text = prompt, Foreground = System.Windows.Media.Brushes.Black };
            System.Windows.Controls.Grid.SetRow(label, 0);

            var textBox = new System.Windows.Controls.TextBox { Text = defaultVal, Padding = new Thickness(3) };
            System.Windows.Controls.Grid.SetRow(textBox, 2);

            var buttonPanel = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            System.Windows.Controls.Grid.SetRow(buttonPanel, 4);

            var btnOk = new System.Windows.Controls.Button { Content = "OK", Width = 75, IsDefault = true, Margin = new Thickness(0, 0, 5, 0) };
            btnOk.Click += (s, e) => { dialog.DialogResult = true; dialog.Close(); };
            var btnCancel = new System.Windows.Controls.Button { Content = "Cancel", Width = 75, IsCancel = true };
            btnCancel.Click += (s, e) => { dialog.DialogResult = false; dialog.Close(); };

            buttonPanel.Children.Add(btnOk);
            buttonPanel.Children.Add(btnCancel);

            grid.Children.Add(label);
            grid.Children.Add(textBox);
            grid.Children.Add(buttonPanel);

            dialog.Content = grid;
            if (dialog.ShowDialog() == true)
            {
                return textBox.Text;
            }
            return null;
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
            string path = Core.Scanner.ScannerFactory.GetRulesJsonPath();
            if (File.Exists(path))
            {
                var json   = File.ReadAllText(path);
                var config = JsonConvert.DeserializeObject<RulesRoot>(json);
                if (config != null)
                {
                    _rules.Clear();
                    foreach (var rule in config.Rules)
                    {
                        rule.PropertyChanged += Rule_PropertyChanged;
                        _rules.Add(rule);
                    }

                    if (Core.Scanner.ScannerFactory.ActiveProfile != null)
                    {
                        foreach (var rule in _rules)
                        {
                            rule.IsEnabled = Core.Scanner.ScannerFactory.ActiveProfile.EnabledRuleIds.Contains(rule.RuleId);
                        }
                    }

                    _rulesView.Refresh();
                    _isDirty = false;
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
            string path = Core.Scanner.ScannerFactory.GetRulesJsonPath();
            var config  = new RulesRoot { Rules = _rules.ToList() };
            var json    = JsonConvert.SerializeObject(config, Formatting.Indented);
            File.WriteAllText(path, json);
            _isDirty = false;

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
                Pattern        = "TODO: regex pattern",
                IsEnabled      = true
            };
            newRule.PropertyChanged += Rule_PropertyChanged;
            _rules.Add(newRule);
            _isDirty = true;
            SelectedRule = newRule;
            _rulesView.Refresh();
        }

        private void RemoveSelectedRule()
        {
            if (SelectedRule != null)
            {
                if (_compiledRuleIds.Contains(SelectedRule.RuleId))
                {
                    System.Windows.MessageBox.Show(
                        "Built-in rule '" + SelectedRule.RuleId + "' cannot be deleted. You can disable it by unchecking the 'IsEnabled' checkbox.",
                        "Delete Blocked",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                var res = System.Windows.MessageBox.Show(
                    "Are you sure you want to remove rule " + SelectedRule.RuleId + "?",
                    "Confirm Delete",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (res == MessageBoxResult.Yes)
                {
                    SelectedRule.PropertyChanged -= Rule_PropertyChanged;
                    _rules.Remove(SelectedRule);
                    _isDirty = true;
                    SelectedRule = null;
                    _rulesView.Refresh();
                }
            }
        }

        private class RulesRoot
        {
            public List<RuleSettingItem> Rules { get; set; } = new List<RuleSettingItem>();
        }

        private void Rule_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (!_isLoadingProfile)
            {
                _isDirty = true;
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
