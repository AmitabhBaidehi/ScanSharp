using Newtonsoft.Json;
using ScanSharp.Core.Report;
using ScanSharp.Core.Scanner;
using ScanSharp.UI.ViewModels;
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
    public class RuleSettingItem : INotifyPropertyChanged
    {
        private bool _isEnabled = true;
        private string _ruleId = string.Empty;
        private string _ruleType = "Code"; // "Code" or "SQL"
        private string _category = "General";
        private string _severity = "Medium";
        private string _name = string.Empty;
        private string _description = string.Empty;
        private string _recommendation = string.Empty;
        private string _pattern = string.Empty;

        [JsonProperty("RuleId")]
        public string RuleId
        {
            get => _ruleId;
            set { _ruleId = value; OnPropertyChanged(); }
        }

        [JsonProperty("RuleType")]
        public string RuleType
        {
            get => _ruleType;
            set { _ruleType = value; OnPropertyChanged(); }
        }

        [JsonProperty("Category")]
        public string Category
        {
            get => _category;
            set { _category = value; OnPropertyChanged(); }
        }

        [JsonProperty("Severity")]
        public string Severity
        {
            get => _severity;
            set { _severity = value; OnPropertyChanged(); }
        }

        [JsonProperty("Title")]
        public string Title
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); OnPropertyChanged(nameof(Name)); }
        }

        [JsonProperty("Name")]
        public string Name
        {
            get => string.IsNullOrWhiteSpace(_name) ? Description : _name;
            set { _name = value; OnPropertyChanged(); OnPropertyChanged(nameof(Title)); }
        }

        [JsonProperty("Description")]
        public string Description
        {
            get => _description;
            set { _description = value; OnPropertyChanged(); }
        }

        [JsonProperty("Recommendation")]
        public string Recommendation
        {
            get => _recommendation;
            set { _recommendation = value; OnPropertyChanged(); }
        }

        [JsonProperty("FixExample")]
        public string FixExample
        {
            get => _pattern;
            set { _pattern = value; OnPropertyChanged(); OnPropertyChanged(nameof(Pattern)); }
        }

        [JsonProperty("Pattern")]
        public string Pattern
        {
            get => _pattern;
            set { _pattern = value; OnPropertyChanged(); OnPropertyChanged(nameof(FixExample)); }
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

        public ObservableCollection<string> Categories { get; } = new ObservableCollection<string>
        {
            "All", "Documentation", "DeadCode", "Naming", "Complexity",
            "Security", "Performance", "AspNet", "SharePoint", "JavaScript", "Css", "Config", "CodeQuality", "SQL Safety", "Reliability"
        };

        public ObservableCollection<string> RuleCategories { get; } = new ObservableCollection<string>
        {
            "Documentation", "DeadCode", "Naming", "Complexity",
            "Security", "Performance", "AspNet", "SharePoint", "JavaScript", "Css", "Config", "CodeQuality", "SQL Safety", "Reliability"
        };

        public List<string> Severities { get; } = new List<string>
        {
            "Critical", "High", "Medium", "Low", "Info", "Warning"
        };

        public List<string> RuleTypes { get; } = new List<string>
        {
            "Code", "SQL"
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

        public ICommand ExportExcelCommand { get; }
        public ICommand ImportExcelCommand { get; }

        public RuleSettingsViewModel()
        {
            _rulesView = CollectionViewSource.GetDefaultView(_rules);
            _rulesView.Filter = FilterRules;

            LoadRules();

            SaveCommand = new RelayCommand(_ => Save());
            CancelCommand = new RelayCommand(_ => Cancel());
            EnableAllCommand = new RelayCommand(_ => ToggleAll(true));
            DisableAllCommand = new RelayCommand(_ => ToggleAll(false));
            ResetDefaultCommand = new RelayCommand(_ => ResetToDefault());
            AddRuleCommand = new RelayCommand(_ => AddNewRule());
            RemoveRuleCommand = new RelayCommand(
                _ => RemoveSelectedRule(),
                _ => SelectedRule != null);

            ExportExcelCommand = new RelayCommand(_ => ExportExcel());
            ImportExcelCommand = new RelayCommand(_ => ImportExcel());

            // Seed example profiles on window open
            string rulesPath = ScannerFactory.GetRulesJsonPath();
            string profilesDir = ScannerFactory.GetProfilesDirectory();
            ScannerFactory.SeedExampleProfiles(profilesDir, rulesPath);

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

                string profilesDir = ScannerFactory.GetProfilesDirectory();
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
                        }
                    }
                }

                if (ScannerFactory.ActiveProfile != null)
                {
                    SelectedProfileName = ScannerFactory.ActiveProfile.ProfileName;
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
                var result = MessageBox.Show(
                    "You have unsaved changes. Do you want to discard them and switch profile?",
                    "Unsaved Changes",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result == MessageBoxResult.No)
                {
                    _isLoadingProfile = true;
                    try
                    {
                        if (ScannerFactory.ActiveProfile != null)
                            SelectedProfileName = ScannerFactory.ActiveProfile.ProfileName;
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
                ScannerFactory.ActiveProfile = null;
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
                    MessageBox.Show("Profile 'All Rules' loaded. Session-level filters cleared.", "Profile Loaded", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                return;
            }

            string profilesDir = ScannerFactory.GetProfilesDirectory();
            string profilePath = Path.Combine(profilesDir, SelectedProfileName + ".json");
            if (File.Exists(profilePath))
            {
                try
                {
                    var json = File.ReadAllText(profilePath);
                    var profile = JsonConvert.DeserializeObject<Core.Models.ProfileModel>(json);
                    if (profile != null)
                    {
                        ScannerFactory.ActiveProfile = profile;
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
                            MessageBox.Show($"Profile '{profile.ProfileName}' loaded successfully for this session.", "Profile Loaded", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Failed to load profile: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
                MessageBox.Show("Cannot overwrite standard 'All Rules' profile.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
                string profilesDir = ScannerFactory.GetProfilesDirectory();
                string filePath = Path.Combine(profilesDir, profileName + ".json");
                string json = JsonConvert.SerializeObject(profile, Formatting.Indented);
                File.WriteAllText(filePath, json);

                LoadProfilesList();
                SelectedProfileName = profileName;

                MessageBox.Show($"Profile '{profileName}' saved successfully.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save profile: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void DeleteProfile()
        {
            if (string.IsNullOrEmpty(SelectedProfileName) || SelectedProfileName == "All Rules")
            {
                MessageBox.Show("Cannot delete the default 'All Rules' profile.", "Warning", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var result = MessageBox.Show(
                $"Are you sure you want to delete profile '{SelectedProfileName}'?",
                "Confirm Delete",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question
            );

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    string profilesDir = ScannerFactory.GetProfilesDirectory();
                    string filePath = Path.Combine(profilesDir, SelectedProfileName + ".json");
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }

                    if (ScannerFactory.ActiveProfile != null && ScannerFactory.ActiveProfile.ProfileName == SelectedProfileName)
                    {
                        ScannerFactory.ActiveProfile = null;
                    }

                    LoadProfilesList();
                    MessageBox.Show("Profile deleted successfully.", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Failed to delete profile: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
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

        private string _searchQuery = string.Empty;

        public string SearchQuery
        {
            get => _searchQuery;
            set
            {
                _searchQuery = value;
                OnPropertyChanged();
                ApplyFilter();
            }
        }

        private bool FilterRules(object obj)
        {
            var rule = obj as RuleSettingItem;
            if (rule == null) return false;

            if (SelectedCategory != "All" && !rule.Category.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrWhiteSpace(SearchQuery))
            {
                string q = SearchQuery.Trim();
                bool matchesId = rule.RuleId != null && rule.RuleId.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchesName = rule.Name != null && rule.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchesDesc = rule.Description != null && rule.Description.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                bool matchesCat = rule.Category != null && rule.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                return matchesId || matchesName || matchesDesc || matchesCat;
            }

            return true;
        }

        private void LoadRules()
        {
            _isLoadingProfile = true;
            try
            {
                _rules.Clear();

                // 1. Load C# Code Rules
                string csharpPath = ScannerFactory.GetRulesJsonPath();
                if (File.Exists(csharpPath))
                {
                    var json = File.ReadAllText(csharpPath);
                    var config = JsonConvert.DeserializeObject<RulesRoot>(json);
                    if (config != null && config.Rules != null)
                    {
                        foreach (var rule in config.Rules)
                        {
                            rule.RuleType = "Code";
                            rule.PropertyChanged += Rule_PropertyChanged;
                            _rules.Add(rule);
                            EnsureCategoryRegistered(rule.Category);
                        }
                    }
                }

                // 2. Load SQL Rules
                string sqlPath = ScannerFactory.GetSqlRulesJsonPath();
                if (File.Exists(sqlPath))
                {
                    var json = File.ReadAllText(sqlPath);
                    var sqlList = JsonConvert.DeserializeObject<List<SqlRuleConfigItem>>(json);
                    if (sqlList != null)
                    {
                        foreach (var sRule in sqlList)
                        {
                            var ruleItem = new RuleSettingItem
                            {
                                RuleId = sRule.RuleId,
                                RuleType = "SQL",
                                Category = string.IsNullOrWhiteSpace(sRule.Category) ? "SQL Safety" : sRule.Category,
                                Severity = string.IsNullOrWhiteSpace(sRule.Severity) ? "Warning" : sRule.Severity,
                                IsEnabled = sRule.IsEnabled,
                                Name = sRule.Name ?? "",
                                Description = sRule.Description ?? "",
                                Recommendation = sRule.Recommendation ?? "",
                                Pattern = sRule.FixExample ?? ""
                            };
                            ruleItem.PropertyChanged += Rule_PropertyChanged;
                            _rules.Add(ruleItem);
                            EnsureCategoryRegistered(ruleItem.Category);
                        }
                    }
                }

                if (ScannerFactory.ActiveProfile != null)
                {
                    foreach (var rule in _rules)
                    {
                        rule.IsEnabled = ScannerFactory.ActiveProfile.EnabledRuleIds.Contains(rule.RuleId);
                    }
                }

                _rulesView.Refresh();
                _isDirty = false;
            }
            finally
            {
                _isLoadingProfile = false;
            }
        }

        private void EnsureCategoryRegistered(string category)
        {
            if (string.IsNullOrWhiteSpace(category)) return;

            if (!Categories.Contains(category, StringComparer.OrdinalIgnoreCase))
            {
                Categories.Add(category);
            }
            if (!RuleCategories.Contains(category, StringComparer.OrdinalIgnoreCase))
            {
                RuleCategories.Add(category);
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
            var res = MessageBox.Show(
                "Are you sure you want to reset all rules to factory defaults?\n\nThis will restore all default C# and SQL rules and enable them.",
                "Reset to Defaults",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (res == MessageBoxResult.Yes)
            {
                try
                {
                    string baseCsharpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
                    string appDataCsharpPath = ScannerFactory.GetRulesJsonPath();
                    if (File.Exists(baseCsharpPath) && !baseCsharpPath.Equals(appDataCsharpPath, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(baseCsharpPath, appDataCsharpPath, true);
                    }

                    string baseSqlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "sql-rules.json");
                    string appDataSqlPath = ScannerFactory.GetSqlRulesJsonPath();
                    if (File.Exists(baseSqlPath) && !baseSqlPath.Equals(appDataSqlPath, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(baseSqlPath, appDataSqlPath, true);
                    }

                    LoadRules();
                    MessageBox.Show("All rules have been reset to factory defaults.", "Reset Complete", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Failed to reset rules to defaults: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void Save()
        {
            try
            {
                // 1. Save C# Code Rules
                string csharpPath = ScannerFactory.GetRulesJsonPath();
                var csharpRules = _rules.Where(r => r.RuleType == "Code" || r.RuleId.StartsWith("CR", StringComparison.OrdinalIgnoreCase) || (!r.RuleId.StartsWith("SR", StringComparison.OrdinalIgnoreCase) && r.RuleType != "SQL")).ToList();
                var config = new RulesRoot { Rules = csharpRules };
                var csharpJson = JsonConvert.SerializeObject(config, Formatting.Indented);
                File.WriteAllText(csharpPath, csharpJson);

                // Also sync to base directory resources if present
                string baseResourceCsharpPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
                if (File.Exists(baseResourceCsharpPath) && !baseResourceCsharpPath.Equals(csharpPath, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.WriteAllText(baseResourceCsharpPath, csharpJson); } catch { }
                }

                // 2. Save SQL Rules
                string sqlPath = ScannerFactory.GetSqlRulesJsonPath();
                var sqlRules = _rules.Where(r => r.RuleType == "SQL" || r.RuleId.StartsWith("SR", StringComparison.OrdinalIgnoreCase)).Select(r => new SqlRuleConfigItem
                {
                    RuleId = r.RuleId,
                    Name = string.IsNullOrWhiteSpace(r.Name) ? r.Description : r.Name,
                    Category = r.Category,
                    Severity = r.Severity,
                    Description = r.Description,
                    Recommendation = r.Recommendation,
                    FixExample = r.Pattern,
                    IsEnabled = r.IsEnabled
                }).ToList();

                var sqlJson = JsonConvert.SerializeObject(sqlRules, Formatting.Indented);
                File.WriteAllText(sqlPath, sqlJson);

                string baseResourceSqlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "sql-rules.json");
                if (File.Exists(baseResourceSqlPath) && !baseResourceSqlPath.Equals(sqlPath, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.WriteAllText(baseResourceSqlPath, sqlJson); } catch { }
                }

                _isDirty = false;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save rules to disk:\n" + ex.Message, "Error Saving Rules", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ExportExcel()
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Export Rule Inventory to Excel",
                    Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                    FileName = "ScanSharp_Rules_Inventory.xlsx"
                };

                if (dialog.ShowDialog() == true)
                {
                    var inventoryItems = _rules.Select(r => new RuleInventoryItem
                    {
                        RuleId = r.RuleId,
                        RuleType = r.RuleType,
                        Category = r.Category,
                        Severity = r.Severity,
                        IsEnabled = r.IsEnabled,
                        Name = r.Name,
                        Description = r.Description,
                        Recommendation = r.Recommendation,
                        PatternOrFixExample = r.Pattern
                    });

                    RuleInventoryExcelService.ExportRulesToExcel(dialog.FileName, inventoryItems);

                    var res = MessageBox.Show(
                        "Rules inventory exported successfully to:\n" + dialog.FileName + "\n\nWould you like to open the folder containing the file?",
                        "Export Successful",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Information);

                    if (res == MessageBoxResult.Yes)
                    {
                        System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + dialog.FileName + "\"");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to export rules to Excel:\n" + ex.Message, "Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ImportExcel()
        {
            try
            {
                var dialog = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Import Rule Inventory from Excel",
                    Filter = "Excel Workbook (*.xlsx)|*.xlsx"
                };

                if (dialog.ShowDialog() == true)
                {
                    var currentInventory = _rules.Select(r => new RuleInventoryItem
                    {
                        RuleId = r.RuleId,
                        RuleType = r.RuleType,
                        Category = r.Category,
                        Severity = r.Severity,
                        IsEnabled = r.IsEnabled,
                        Name = r.Name,
                        Description = r.Description,
                        Recommendation = r.Recommendation,
                        PatternOrFixExample = r.Pattern
                    }).ToList();

                    var result = RuleInventoryExcelService.ImportRulesFromExcel(dialog.FileName, currentInventory);

                    _isLoadingProfile = true;
                    try
                    {
                        _rules.Clear();
                        foreach (var item in result.FinalRules)
                        {
                            var ruleItem = new RuleSettingItem
                            {
                                RuleId = item.RuleId,
                                RuleType = string.IsNullOrWhiteSpace(item.RuleType) ? (item.RuleId.StartsWith("SR", StringComparison.OrdinalIgnoreCase) ? "SQL" : "Code") : item.RuleType,
                                Category = item.Category,
                                Severity = item.Severity,
                                IsEnabled = item.IsEnabled,
                                Name = item.Name,
                                Description = item.Description,
                                Recommendation = item.Recommendation,
                                Pattern = item.PatternOrFixExample
                            };
                            ruleItem.PropertyChanged += Rule_PropertyChanged;
                            _rules.Add(ruleItem);
                            EnsureCategoryRegistered(ruleItem.Category);
                        }

                        foreach (var newCat in result.NewCategories)
                        {
                            EnsureCategoryRegistered(newCat);
                        }
                    }
                    finally
                    {
                        _isLoadingProfile = false;
                    }

                    _rulesView.Refresh();
                    Save(); // Save changes and new categories to disk immediately

                    string newCatMsg = result.NewCategories.Count > 0
                        ? "\n• New Categories Discovered: " + string.Join(", ", result.NewCategories)
                        : "";

                    MessageBox.Show(
                        "📊 Rules Inventory Import Complete!\n\n" +
                        "• Total Rules Processed: " + result.TotalImported + "\n" +
                        "• Rules Updated: " + result.UpdatedCount + "\n" +
                        "• New Rules Added: " + result.AddedCount + "\n" +
                        "• Rules Removed / Disabled: " + result.RemovedOrDisabledCount +
                        newCatMsg + "\n\n" +
                        "All changes and new category definitions have been saved and applied across ScanSharp.",
                        "Import Successful",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to import rules from Excel:\n" + ex.Message, "Import Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Cancel()
        {
            // Close window logic handled in View
        }

        private void AddNewRule()
        {
            string defaultType = SelectedCategory == "SQL Safety" ? "SQL" : "Code";
            string defaultPrefix = defaultType == "SQL" ? "SR_CUSTOM_" : "CR_CUSTOM_";

            var newRule = new RuleSettingItem
            {
                RuleId = defaultPrefix + (_rules.Count + 1),
                RuleType = defaultType,
                Category = SelectedCategory == "All" ? "Security" : SelectedCategory,
                Severity = "Medium",
                Name = "New Rule Title",
                Description = "Description of the rule",
                Recommendation = "Recommendation logic",
                Pattern = "Fix / pattern details",
                IsEnabled = true
            };
            newRule.PropertyChanged += Rule_PropertyChanged;
            _rules.Add(newRule);
            EnsureCategoryRegistered(newRule.Category);
            _isDirty = true;
            SelectedRule = newRule;
            _rulesView.Refresh();
        }

        private void RemoveSelectedRule()
        {
            if (SelectedRule == null) return;

            string nameOrDesc = !string.IsNullOrWhiteSpace(SelectedRule.Name) ? SelectedRule.Name : SelectedRule.Description;
            var res = MessageBox.Show(
                $"Are you sure you want to delete rule '{SelectedRule.RuleId}' ({nameOrDesc})?\n\nThis rule will be permanently removed from the active rules inventory.",
                "Confirm Rule Deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (res == MessageBoxResult.Yes)
            {
                SelectedRule.PropertyChanged -= Rule_PropertyChanged;
                _rules.Remove(SelectedRule);
                _isDirty = true;
                SelectedRule = null;
                _rulesView.Refresh();
                Save(); // Permanently save removal to rules.json / sql-rules.json immediately!
            }
        }

        private class RulesRoot
        {
            public List<RuleSettingItem> Rules { get; set; } = new List<RuleSettingItem>();
        }

        private class SqlRuleConfigItem
        {
            public string RuleId { get; set; }
            public string Name { get; set; }
            public string Category { get; set; }
            public string Severity { get; set; }
            public string Description { get; set; }
            public string Recommendation { get; set; }
            public string FixExample { get; set; }
            public bool IsEnabled { get; set; } = true;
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
