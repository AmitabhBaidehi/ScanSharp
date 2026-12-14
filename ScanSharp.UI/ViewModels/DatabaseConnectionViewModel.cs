using ScanSharp.Core.Database;
using ScanSharp.Core.Models.Database;
using ScanSharp.Core.Report;
using ScanSharp.Core.SqlRules;
using ScanSharp.Core.Scanner;
using ScanSharp.Core.Models;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Data.SqlClient;
using System.Threading.Tasks;

namespace ScanSharp.UI.ViewModels
{
    /// <summary>
    /// ViewModel managing connection inputs, profiles list, and structural db browsing state.
    /// </summary>
    public class DatabaseConnectionViewModel : INotifyPropertyChanged
    {
        private readonly SqlConnectionService _sqlService;
        private readonly ConnectionProfileService _profileService;
        private readonly TableRelationshipService _relationService;

        private ObservableCollection<DatabaseProfile> _profiles;
        private DatabaseProfile _selectedProfile;
        private string _profileName = string.Empty;
        private string _server = string.Empty;
        private bool _useWindowsAuth = true;
        private string _username = string.Empty;
        private bool _saveProfileChecked;

        private ObservableCollection<string> _databases;
        private string _selectedDatabase;
        private bool _isConnected;
        private string _statusMessage = string.Empty;
        private bool _isStatusError;

        private string _serverVersion = string.Empty;
        private DatabaseModel _loadedSchema;
        private bool _isLoadingSchema;

        // Session connection string to avoid holding plaintext passwords in properties
        private string _sessionConnectionString = string.Empty;
        public string GetSessionConnectionString() => _sessionConnectionString;

        // Table centric relationship selection
        private TableMetadata _selectedTable;
        private List<RelationshipNode> _selectedTableRelations;

        // Flat relationship list filter
        private string _foreignKeyFilterText = string.Empty;

        public ObservableCollection<CategoryFilterItem> SqlCategoryFilters { get; } = new ObservableCollection<CategoryFilterItem>();

        /// <summary>
        /// Command to initiate server connection and listing of databases.
        /// </summary>
        public ICommand ConnectCommand { get; }

        /// <summary>
        /// Command to save credentials profile.
        /// </summary>
        public ICommand SaveProfileCommand { get; }

        /// <summary>
        /// Command to delete selected credentials profile.
        /// </summary>
        public ICommand DeleteProfileCommand { get; }

        /// <summary>
        /// Command to export database analysis report.
        /// </summary>
        public ICommand ExportReportCommand { get; }

        public ICommand SelectAllSqlCategoriesCommand { get; }
        public ICommand DeselectAllSqlCategoriesCommand { get; }

        /// <summary>
        /// Instantiates a new DatabaseConnectionViewModel and hooks commands.
        /// </summary>
        public DatabaseConnectionViewModel()
        {
            _sqlService = new SqlConnectionService();
            _profileService = new ConnectionProfileService();
            _relationService = new TableRelationshipService();

            _profiles = new ObservableCollection<DatabaseProfile>();
            _databases = new ObservableCollection<string>();

            ConnectCommand = new RelayCommand(ExecuteConnect);
            SaveProfileCommand = new RelayCommand(ExecuteSaveProfile);
            DeleteProfileCommand = new RelayCommand(ExecuteDeleteProfile);
            ExportReportCommand = new RelayCommand(ExecuteExportReport, CanExportReport);
            SelectAllSqlCategoriesCommand = new RelayCommand(_ => SetAllSqlCategories(true));
            DeselectAllSqlCategoriesCommand = new RelayCommand(_ => SetAllSqlCategories(false));

            LoadProfiles();
            LoadSqlCategoryFilters();
        }

        private string _activeSqlModeTitle = "⚡ Full Database Review Mode";
        private string _activeSqlModeDescription = "Evaluating SQL Safety, Security, Performance, & Reliability across all T-SQL routines.";

        public string ActiveSqlModeTitle
        {
            get => _activeSqlModeTitle;
            set { _activeSqlModeTitle = value; OnPropertyChanged(); }
        }

        public string ActiveSqlModeDescription
        {
            get => _activeSqlModeDescription;
            set { _activeSqlModeDescription = value; OnPropertyChanged(); }
        }

        private void SetAllSqlCategories(bool isSelected)
        {
            foreach (var item in SqlCategoryFilters)
            {
                item.IsSelected = isSelected;
            }
            UpdateSqlModeNotification();
        }

        private void UpdateSqlModeNotification()
        {
            var selectedCats = SqlCategoryFilters.Where(c => c.IsSelected).Select(c => c.CategoryName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            int count = selectedCats.Count;

            if (count == 0)
            {
                ActiveSqlModeTitle = "⚠️ No SQL Categories Selected";
                ActiveSqlModeDescription = "Please check at least one SQL rule category to analyze procedures and functions.";
                return;
            }

            if (count == SqlCategoryFilters.Count)
            {
                ActiveSqlModeTitle = "⚡ Full Database Review Mode";
                ActiveSqlModeDescription = "All SQL categories active. Comprehensive inspection for syntax, safety, security, & performance.";
            }
            else
            {
                ActiveSqlModeTitle = $"🛡️ Custom SQL Filter Mode ({count} selected)";
                ActiveSqlModeDescription = $"Analyzing selected SQL categories: {string.Join(", ", selectedCats)}.";
            }
        }

        private void LoadSqlCategoryFilters()
        {
            SqlCategoryFilters.Clear();
            var categoryMap = new Dictionary<string, List<CategoryRuleSummary>>(StringComparer.OrdinalIgnoreCase);

            var defaultCategories = new[] { "SQL Safety", "Security", "Performance", "Reliability" };
            foreach (var cat in defaultCategories)
            {
                categoryMap[cat] = new List<CategoryRuleSummary>();
            }

            try
            {
                string sqlPath = ScannerFactory.GetSqlRulesJsonPath();
                if (System.IO.File.Exists(sqlPath))
                {
                    string json = System.IO.File.ReadAllText(sqlPath);
                    var items = Newtonsoft.Json.JsonConvert.DeserializeObject<List<SqlRuleConfigItem>>(json);
                    if (items != null)
                    {
                        foreach (var item in items)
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
                                    Title = item.Title ?? item.RuleId ?? string.Empty,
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
                    OnSelectionChanged = UpdateSqlModeNotification
                };
                SqlCategoryFilters.Add(filterItem);
            }

            UpdateSqlModeNotification();
        }

        private class SqlRuleConfigItem
        {
            public string RuleId { get; set; }
            public string Category { get; set; }
            public string Title { get; set; }
            public string Severity { get; set; }
            public bool IsEnabled { get; set; }
        }

        /// <summary>
        /// Collection of saved database connection profiles.
        /// </summary>
        public ObservableCollection<DatabaseProfile> Profiles
        {
            get => _profiles;
            set { _profiles = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// The currently selected connection profile.
        /// </summary>
        public DatabaseProfile SelectedProfile
        {
            get => _selectedProfile;
            set
            {
                _selectedProfile = value;
                OnPropertyChanged();
                if (_selectedProfile != null)
                {
                    LoadProfile(_selectedProfile);
                }
            }
        }

        /// <summary>
        /// Name of the profile to save/delete.
        /// </summary>
        public string ProfileName
        {
            get => _profileName;
            set { _profileName = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// SQL Server host instance address.
        /// </summary>
        public string Server
        {
            get => _server;
            set { _server = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Whether Windows authentication is chosen.
        /// </summary>
        public bool UseWindowsAuth
        {
            get => _useWindowsAuth;
            set
            {
                _useWindowsAuth = value;
                OnPropertyChanged();
                if (_useWindowsAuth)
                {
                    Username = string.Empty;
                }
            }
        }

        /// <summary>
        /// User SQL Login username.
        /// </summary>
        public string Username
        {
            get => _username;
            set { _username = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Checkbox state to auto-save profile on connection.
        /// </summary>
        public bool SaveProfileChecked
        {
            get => _saveProfileChecked;
            set { _saveProfileChecked = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// List of accessible databases returned by server.
        /// </summary>
        public ObservableCollection<string> Databases
        {
            get => _databases;
            set { _databases = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// The selected catalog database to browse.
        /// </summary>
        public string SelectedDatabase
        {
            get => _selectedDatabase;
            set
            {
                _selectedDatabase = value;
                OnPropertyChanged();
                if (!string.IsNullOrEmpty(_selectedDatabase))
                {
                    LoadDatabaseSchema(_selectedDatabase);
                }
                else
                {
                    LoadedSchema = null;
                }
            }
        }

        /// <summary>
        /// Flag whether connection has been successfully established.
        /// </summary>
        public bool IsConnected
        {
            get => _isConnected;
            set { _isConnected = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// The dynamic user status or error message.
        /// </summary>
        public string StatusMessage
        {
            get => _statusMessage;
            set { _statusMessage = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Flag to indicate if StatusMessage represents an error.
        /// </summary>
        public bool IsStatusError
        {
            get => _isStatusError;
            set { _isStatusError = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Connected instance product version.
        /// </summary>
        public string ServerVersion
        {
            get => _serverVersion;
            set { _serverVersion = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// The loaded database schema metadata models.
        /// </summary>
        public DatabaseModel LoadedSchema
        {
            get => _loadedSchema;
            set
            {
                _loadedSchema = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FilteredForeignKeys));
                SelectedTable = null;
            }
        }

        /// <summary>
        /// Flag indicating busy state of database catalog querying.
        /// </summary>
        public bool IsLoadingSchema
        {
            get => _isLoadingSchema;
            set { _isLoadingSchema = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Currently selected table metadata.
        /// </summary>
        public TableMetadata SelectedTable
        {
            get => _selectedTable;
            set
            {
                _selectedTable = value;
                OnPropertyChanged();
                UpdateSelectedTableRelations();
            }
        }

        /// <summary>
        /// Recursive relationship tree nodes for the currently selected table.
        /// </summary>
        public List<RelationshipNode> SelectedTableRelations
        {
            get => _selectedTableRelations;
            set { _selectedTableRelations = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Search filter text for flat foreign key list.
        /// </summary>
        public string ForeignKeyFilterText
        {
            get => _foreignKeyFilterText;
            set
            {
                _foreignKeyFilterText = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(FilteredForeignKeys));
            }
        }

        /// <summary>
        /// Flat foreign key relationship list filtered by search query.
        /// </summary>
        public List<ForeignKeyMetadata> FilteredForeignKeys
        {
            get
            {
                if (LoadedSchema == null) return new List<ForeignKeyMetadata>();
                if (string.IsNullOrWhiteSpace(ForeignKeyFilterText)) return LoadedSchema.ForeignKeys;

                return LoadedSchema.ForeignKeys
                    .Where(fk => fk.ConstraintName.IndexOf(ForeignKeyFilterText, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 fk.ParentTable.IndexOf(ForeignKeyFilterText, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 fk.ReferencedTable.IndexOf(ForeignKeyFilterText, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
            }
        }

        /// <summary>
        /// Decrypts the selected profile password. Done on-demand, not stored in any ViewModel state.
        /// </summary>
        public string GetDecryptedPasswordOfSelectedProfile()
        {
            if (SelectedProfile == null) return string.Empty;
            return _profileService.DecryptPassword(SelectedProfile.EncryptedPassword);
        }

        private void LoadProfiles()
        {
            Profiles.Clear();
            var list = _profileService.LoadAllProfiles();
            foreach (var p in list)
            {
                Profiles.Add(p);
            }
        }

        private void LoadProfile(DatabaseProfile p)
        {
            ProfileName = p.ProfileName;
            Server = p.Server;
            UseWindowsAuth = p.UseWindowsAuth;
            Username = p.Username;
            SaveProfileChecked = true;
        }

        private async void ExecuteConnect(object obj)
        {
            string password = obj as string ?? string.Empty;
            StatusMessage = "Connecting to SQL Server...";
            IsStatusError = false;
            IsLoadingSchema = true;

            try
            {
                _sessionConnectionString = _sqlService.GetConnectionString(Server, UseWindowsAuth, Username, password);
                var connStr = _sessionConnectionString;
                
                ServerVersion = await Task.Run(() => _sqlService.TestConnectionAndGetVersion(connStr));
                var dbs = await Task.Run(() => _sqlService.ListDatabases(connStr));
                
                Databases.Clear();
                foreach (var db in dbs)
                {
                    Databases.Add(db);
                }

                IsConnected = true;
                StatusMessage = "Connected successfully. Select a database to browse.";

                if (SaveProfileChecked)
                {
                    SaveCurrentProfile(password);
                }
            }
            catch (Exception ex)
            {
                IsConnected = false;
                IsStatusError = true;
                StatusMessage = ex.Message;
                _sessionConnectionString = string.Empty;
            }
            finally
            {
                IsLoadingSchema = false;
            }
        }

        private void ExecuteSaveProfile(object obj)
        {
            string password = obj as string ?? string.Empty;
            if (string.IsNullOrWhiteSpace(ProfileName))
            {
                IsStatusError = true;
                StatusMessage = "Profile Name is required to save.";
                return;
            }
            SaveCurrentProfile(password);
            StatusMessage = $"Profile '{ProfileName}' saved.";
            IsStatusError = false;
        }

        private void SaveCurrentProfile(string password)
        {
            if (string.IsNullOrWhiteSpace(ProfileName)) return;

            var profile = new DatabaseProfile
            {
                ProfileName = ProfileName,
                Server = Server,
                UseWindowsAuth = UseWindowsAuth,
                Username = Username,
                EncryptedPassword = _profileService.EncryptPassword(password),
                CreatedDate = DateTime.Now
            };

            _profileService.SaveProfile(profile);
            LoadProfiles();
        }

        private void ExecuteDeleteProfile(object obj)
        {
            if (SelectedProfile == null) return;
            _profileService.DeleteProfile(SelectedProfile.ProfileName);
            LoadProfiles();
            SelectedProfile = null;
            ProfileName = string.Empty;
            StatusMessage = "Profile deleted.";
            IsStatusError = false;
        }

        private async void LoadDatabaseSchema(string dbName)
        {
            IsLoadingSchema = true;
            StatusMessage = $"Analyzing metadata & ScriptDom T-SQL rules for '{dbName}'...";
            IsStatusError = false;

            try
            {
                var connStr = _sessionConnectionString;
                LoadedSchema = await Task.Run(() => _sqlService.LoadSchema(connStr, dbName));
                StatusMessage = $"Successfully loaded metadata for database '{dbName}'.";
            }
            catch (Exception ex)
            {
                IsStatusError = true;
                StatusMessage = ex.Message;
                LoadedSchema = null;
            }
            finally
            {
                IsLoadingSchema = false;
            }
        }

        private void UpdateSelectedTableRelations()
        {
            if (SelectedTable == null || LoadedSchema == null)
            {
                SelectedTableRelations = new List<RelationshipNode>();
                return;
            }

            SelectedTableRelations = _relationService.BuildRelationshipTree(SelectedTable.TableName, LoadedSchema.ForeignKeys);
        }

        private bool CanExportReport(object obj)
        {
            return LoadedSchema != null && !IsLoadingSchema;
        }

        private void ExecuteExportReport(object obj)
        {
            if (LoadedSchema == null) return;

            var sfd = new SaveFileDialog
            {
                Filter = "PDF Report (*.pdf)|*.pdf|Excel Spreadsheet (*.xlsx)|*.xlsx",
                FileName = $"{LoadedSchema.DatabaseName}_Analysis_Report"
            };

            if (sfd.ShowDialog() == true)
            {
                StatusMessage = "Analyzing routines and generating report...";
                IsStatusError = false;

                var selectedSqlCategories = SqlCategoryFilters
                    .Where(c => c.IsSelected)
                    .Select(c => c.CategoryName)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var sqlEngine = new SqlRuleEngine();
                var parser = TSqlParserFactory.CreateParser(LoadedSchema.ServerVersion, out _);
                var allIssues = new List<CodeIssue>();

                var connBuilder = new SqlConnectionStringBuilder(_sessionConnectionString)
                {
                    InitialCatalog = LoadedSchema.DatabaseName
                };
                var targetDbConnectionString = connBuilder.ConnectionString;

                foreach (var routine in LoadedSchema.Objects)
                {
                    if (routine.IsEncrypted)
                    {
                        allIssues.Add(new CodeIssue
                        {
                            RuleId = "SR_ENC",
                            FileName = routine.FullName,
                            FilePath = routine.FullName,
                            ProjectName = "Database",
                            LineNumber = 1,
                            IssueType = "Security",
                            Severity = Severity.Info,
                            Description = "Cannot analyze: Stored procedure is encrypted",
                            Recommendation = "Ensure the procedure code is source-controlled and reviewed offline.",
                            SuggestedFix = "N/A",
                            CodeSnippet = new[] { "WITH ENCRYPTION" },
                            SnippetHighlightLine = 0
                        });
                        continue;
                    }

                    string statusMsg;
                    var definition = _sqlService.GetRoutineDefinition(targetDbConnectionString, routine.SchemaName, routine.ObjectName, out statusMsg);
                    if (definition == null)
                    {
                        allIssues.Add(new CodeIssue
                        {
                            RuleId = "SR_ERR",
                            FileName = routine.FullName,
                            FilePath = routine.FullName,
                            ProjectName = "Database",
                            LineNumber = 1,
                            IssueType = "Configuration",
                            Severity = Severity.Medium,
                            Description = string.IsNullOrEmpty(statusMsg) ? "Source unavailable: insufficient permissions" : statusMsg,
                            Recommendation = "Ensure the connecting user has VIEW DEFINITION permissions.",
                            SuggestedFix = "N/A",
                            CodeSnippet = new[] { "ACCESS DENIED" },
                            SnippetHighlightLine = 0
                        });
                        continue;
                    }

                    var routineIssues = sqlEngine.AnalyzeSql(definition, routine.FullName, parser, LoadedSchema, selectedSqlCategories);
                    if (routineIssues != null)
                    {
                        allIssues.AddRange(routineIssues);
                    }
                }

                try
                {
                    string ext = System.IO.Path.GetExtension(sfd.FileName).ToLower();
                    if (ext == ".pdf")
                    {
                        var pdfGen = new PdfReportGenerator();
                        pdfGen.GenerateDatabaseReport(LoadedSchema, allIssues, sfd.FileName);
                    }
                    else
                    {
                        var xlsGen = new ExcelReportGenerator();
                        xlsGen.ExportDatabaseToExcel(LoadedSchema, allIssues, sfd.FileName);
                    }

                    int realViolationsCount = allIssues.Count(i => i.RuleId != "SR_ERR" && i.RuleId != "SR_ENC");
                    int notAnalyzedCount = allIssues.Count(i => i.RuleId == "SR_ERR" || i.RuleId == "SR_ENC");

                    StatusMessage = $"Report exported successfully: {realViolationsCount} violations found, {notAnalyzedCount} routines not analyzed.";
                }
                catch (Exception ex)
                {
                    IsStatusError = true;
                    StatusMessage = $"Failed to export report: {ex.Message}";
                }
            }
        }

        /// <summary>
        /// PropertyChanged event for UI bindings.
        /// </summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Notification raise helper.
        /// </summary>
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
