using Newtonsoft.Json.Linq;
using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Rules;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.Core.Scanner
{
    /// <summary>
    /// Orchestrates the full scanning pipeline: discovers projects and files,
    /// routes each file to the appropriate analyzer, executes all applicable rules,
    /// and aggregates results into a <see cref="ScanResult"/>.
    /// Files are processed one at a time to keep memory usage bounded.
    /// </summary>
    public class SolutionScanner : ISolutionScanner
    {
        private readonly RuleEngine _ruleEngine;
        private readonly IReadOnlyDictionary<string, IFileAnalyzer> _analyzers;
        private readonly Services.CacheService _cacheService = new Services.CacheService();

        private static readonly Dictionary<string, string> ExtensionToFileType =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { ".cs",       FileTypeTokens.CSharp },
            { ".aspx",     FileTypeTokens.Aspx   },
            { ".ascx",     FileTypeTokens.Aspx   },
            { ".master",   FileTypeTokens.Aspx   },
            { ".html",     FileTypeTokens.Aspx   },
            { ".htm",      FileTypeTokens.Aspx   },
            { ".js",       FileTypeTokens.Js     },
            { ".css",      FileTypeTokens.Css    },
            { ".config",   FileTypeTokens.Config },
            { ".xml",      FileTypeTokens.Xml    },
            { ".feature",  FileTypeTokens.Xml    },
            { ".csproj",   FileTypeTokens.Xml    },
            { ".elements", FileTypeTokens.Xml    },
            { ".ps1",      "ps1"                 },
            { ".psm1",     "ps1"                 },
            { ".xaml",     "xaml"                },
            { ".json",     "json"                },
            { ".sql",      "sql"                 },
            { ".bdcm",     FileTypeTokens.Xml    },
        };

        private const string SharePointKeyword = "Microsoft.SharePoint";
        private const string WebFormsKeyword = "System.Web";
        private const string WebForms2Keyword = "WebApplication";
        private const string NetSdkKeyword = "Microsoft.NET.Sdk";
        private const string AngularCoreKeyword = "@angular/core";

        public SolutionScanner(RuleEngine ruleEngine, IReadOnlyDictionary<string, IFileAnalyzer> analyzers)
        {
            _ruleEngine = ruleEngine ?? throw new ArgumentNullException(nameof(ruleEngine));
            _analyzers = analyzers ?? throw new ArgumentNullException(nameof(analyzers));
        }

        /// <summary>
        /// Gets the RuleEngine instance used by this scanner.
        /// </summary>
        public RuleEngine RuleEngine => _ruleEngine;

        public async Task<SolutionModel> ScanFolderAsync(string rootPath, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (string.IsNullOrWhiteSpace(rootPath)) throw new ArgumentException("Root path must not be empty.");
            return await Task.Run(() => Discover(rootPath, cancellationToken), cancellationToken);
        }

        public async Task<ScanResult> ScanAsync(SolutionModel solution, IProgress<ScanProgressReport> progress, CancellationToken cancellationToken = default(CancellationToken), bool enableDuplicateDetection = true)
        {
            var stopwatch = Stopwatch.StartNew();
            var allIssues = new System.Collections.Concurrent.ConcurrentBag<CodeIssue>();
            var allErrors = new System.Collections.Concurrent.ConcurrentBag<ScanError>();

            var solutionDir = Directory.Exists(solution.SolutionPath) ? solution.SolutionPath : (Path.GetDirectoryName(solution.SolutionPath) ?? solution.SolutionPath);
            
            string rcPath = Path.Combine(solutionDir, ".scansharprc");
            string rcHash = string.Empty;
            if (File.Exists(rcPath))
            {
                rcHash = _cacheService.ComputeHash(rcPath);
            }
            
            string rulesHash = _ruleEngine.GetRulesHash();
            var oldCache = _cacheService.LoadCache(solutionDir);
            if (oldCache != null && (oldCache.RcFileHash != rcHash || oldCache.RulesHash != rulesHash))
            {
                oldCache = null; // Invalidate the entire cache if .scansharprc OR active rule set changed
            }

            var newCache = new Services.ScanCache 
            { 
                SolutionPath = solution.SolutionPath, 
                LastScanDate = DateTime.Now,
                RcFileHash = rcHash,
                RulesHash = rulesHash
            };

            var fileSuppressions = LoadFileSuppressions(solutionDir);

            var filesToScan = solution.Projects.SelectMany(p => p.Files.Select(f => new { Path = f, Project = p.ProjectName })).ToList();
            var totalFiles = filesToScan.Count;
            var scanned = 0;
            int maxConcurrency = Math.Max(2, Math.Min(Environment.ProcessorCount * 2, 8));
            var semaphore = new SemaphoreSlim(maxConcurrency);

            var tasks = filesToScan.Select(async file =>
            {
                await semaphore.WaitAsync(cancellationToken);
                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var hash = _cacheService.ComputeHash(file.Path);
                    List<CodeIssue> fileIssues;

                    if (oldCache != null && oldCache.FileEntries.TryGetValue(file.Path, out var entry) && entry.Hash == hash)
                    {
                        fileIssues = entry.CachedIssues;
                        var suppressedRulesForFile = GetSuppressedRulesForFile(file.Path, fileSuppressions);
                        foreach (var issue in fileIssues)
                        {
                            issue.IsSuppressed = suppressedRulesForFile.Contains(issue.RuleId);
                            var activeRule = _ruleEngine.GetRule(issue.RuleId);
                            if (activeRule != null)
                            {
                                issue.Title = activeRule.Title;
                                issue.IssueType = activeRule.Category;
                                issue.Severity = activeRule.Severity;
                            }
                        }
                    }
                    else
                    {
                        fileIssues = await ProcessFileAsync(file.Path, file.Project, fileSuppressions, allErrors, cancellationToken);
                    }

                    foreach (var issue in fileIssues)
                    {
                        allIssues.Add(issue);
                    }

                    lock (newCache.FileEntries)
                    {
                        newCache.FileEntries[file.Path] = new Services.FileCacheEntry
                        {
                            FilePath = file.Path,
                            Hash = hash,
                            CachedIssues = fileIssues
                        };
                    }

                    var currentScanned = Interlocked.Increment(ref scanned);
                    progress?.Report(new ScanProgressReport
                    {
                        CurrentProject = file.Project,
                        CurrentFile = Path.GetFileName(file.Path),
                        FilesScanned = currentScanned,
                        TotalFiles = totalFiles,
                        IssuesDetected = allIssues.Count
                    });
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);
            _cacheService.SaveCache(solutionDir, newCache);
            stopwatch.Stop();

            // Run duplicate code detector
            var duplicateBlocks = new List<DuplicateBlockResult>();
            if (enableDuplicateDetection)
            {
                try
                {
                    var filePaths = filesToScan.Select(f => f.Path).ToList();
                    var detector = new Services.DuplicateCodeDetectorService();
                    duplicateBlocks = detector.FindDuplicates(filePaths);
                }
                catch
                {
                    // Fail-safe
                }
            }

            var issuesList = allIssues.ToList();
            if (_ruleEngine.ActiveProfileRuleIds != null)
            {
                issuesList = issuesList.Where(i => _ruleEngine.ActiveProfileRuleIds.Contains(i.RuleId)).ToList();
            }
            var score = CalculateScore(solution, issuesList);
            var summary = BuildSummary(solution, issuesList);
            summary.OverallGrade = score.Grade;
            summary.OverallScore = score.OverallScore;

            summary.DuplicateGroupsCount = duplicateBlocks.Count;
            summary.TotalDuplicateMethodsCount = duplicateBlocks.Sum(b => b.Locations.Count);

            return new ScanResult
            {
                Solution = solution,
                Issues = issuesList,
                Errors = allErrors.ToList(),
                Summary = summary,
                Score = score,
                ScanDuration = stopwatch.Elapsed,
                ScanDate = DateTime.Now,
                DuplicateBlocks = duplicateBlocks,
                RuleTelemetry = _ruleEngine.GetTelemetry()
            };
        }

        private SolutionModel Discover(string rootPath, CancellationToken ct)
        {
            var solution = new SolutionModel
            {
                ScanDate = DateTime.Now
            };

            string slnFile = null;
            if (File.Exists(rootPath) && rootPath.EndsWith(".sln", StringComparison.OrdinalIgnoreCase))
            {
                slnFile = rootPath;
                solution.SolutionPath = rootPath;
                solution.SolutionName = Path.GetFileNameWithoutExtension(rootPath);
                rootPath = Path.GetDirectoryName(rootPath) ?? rootPath;
            }
            else if (Directory.Exists(rootPath))
            {
                var slnFiles = Directory.GetFiles(rootPath, "*.sln", SearchOption.TopDirectoryOnly);
                slnFile = slnFiles.FirstOrDefault();
                solution.SolutionPath = slnFile ?? rootPath;
                solution.SolutionName = slnFile != null
                    ? Path.GetFileNameWithoutExtension(slnFile)
                    : Path.GetFileName(rootPath.TrimEnd(Path.DirectorySeparatorChar));
            }
            else
            {
                throw new DirectoryNotFoundException("Root path not found: " + rootPath);
            }

            ct.ThrowIfCancellationRequested();

            var discoveredProjectPaths = new List<string>();
            var discoveredFrontendDirectories = new List<string>();

            if (slnFile != null)
            {
                foreach (var line in File.ReadAllLines(slnFile))
                {
                    if (!line.StartsWith("Project(", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var parts = line.Split(',');
                    if (parts.Length <= 1)
                    {
                        continue;
                    }

                    var relativePath = parts[1].Trim(' ', '"');
                    if (!relativePath.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var slnDir = Path.GetDirectoryName(slnFile) ?? string.Empty;
                    var fullPath = Path.GetFullPath(Path.Combine(slnDir, relativePath));
                    if (File.Exists(fullPath))
                    {
                        discoveredProjectPaths.Add(fullPath);
                    }
                }
            }

            if (discoveredProjectPaths.Count == 0)
            {
                discoveredProjectPaths.AddRange(Directory.GetFiles(rootPath, "*.csproj", SearchOption.AllDirectories));
            }

            discoveredFrontendDirectories.AddRange(DiscoverFrontendDirectories(rootPath));

            if (discoveredProjectPaths.Count == 0 && discoveredFrontendDirectories.Count == 0)
            {
                solution.Projects.Add(BuildVirtualProject(rootPath, "Root", ct));
            }
            else
            {
                foreach (var csproj in discoveredProjectPaths.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    ct.ThrowIfCancellationRequested();
                    solution.Projects.Add(BuildProjectFromCsproj(csproj, ct));
                }

                foreach (var frontendDirectory in discoveredFrontendDirectories.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    ct.ThrowIfCancellationRequested();
                    solution.Projects.Add(BuildFrontendProject(frontendDirectory, ct));
                }
            }

            return solution;
        }

        private ProjectModel BuildProjectFromCsproj(string csprojPath, CancellationToken ct)
        {
            var projectDir = Path.GetDirectoryName(csprojPath) ?? string.Empty;
            var projectName = Path.GetFileNameWithoutExtension(csprojPath);
            var content = string.Empty;

            try
            {
                content = File.ReadAllText(csprojPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SolutionScanner] Cannot read " + csprojPath + ": " + ex.Message);
            }

            return new ProjectModel
            {
                ProjectName = projectName,
                ProjectPath = csprojPath,
                ProjectType = DetermineProjectType(content),
                Files = CollectSupportedFiles(projectDir, ct)
            };
        }

        private static ProjectModel BuildVirtualProject(string folder, string name, CancellationToken ct)
        {
            return new ProjectModel
            {
                ProjectName = name,
                ProjectPath = folder,
                ProjectType = "Unknown",
                Files = CollectSupportedFiles(folder, ct)
            };
        }

        private static ProjectModel BuildFrontendProject(string folder, CancellationToken ct)
        {
            return new ProjectModel
            {
                ProjectName = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar)),
                ProjectPath = folder,
                ProjectType = "AngularFrontend",
                Files = CollectSupportedFiles(folder, ct)
            };
        }

        private static List<string> CollectSupportedFiles(string folder, CancellationToken ct)
        {
            var files = new List<string>();
            try
            {
                foreach (var file in EnumerateCandidateFiles(folder, ct))
                {
                    var ext = Path.GetExtension(file);
                    if (ExtensionToFileType.ContainsKey(ext))
                    {
                        files.Add(file);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SolutionScanner] File collection error in " + folder + ": " + ex.Message);
            }

            return files;
        }

        private static IEnumerable<string> EnumerateCandidateFiles(string rootFolder, CancellationToken ct)
        {
            var pendingDirectories = new Stack<string>();
            pendingDirectories.Push(rootFolder);

            while (pendingDirectories.Count > 0)
            {
                ct.ThrowIfCancellationRequested();
                var current = pendingDirectories.Pop();

                IEnumerable<string> childDirectories;
                try
                {
                    childDirectories = Directory.EnumerateDirectories(current);
                }
                catch
                {
                    continue;
                }

                foreach (var childDirectory in childDirectories)
                {
                    if (!ShouldSkipDirectory(childDirectory))
                    {
                        pendingDirectories.Push(childDirectory);
                    }
                }

                IEnumerable<string> currentFiles;
                try
                {
                    currentFiles = Directory.EnumerateFiles(current, "*.*", SearchOption.TopDirectoryOnly);
                }
                catch
                {
                    continue;
                }

                foreach (var file in currentFiles)
                {
                    ct.ThrowIfCancellationRequested();
                    yield return file;
                }
            }
        }

        private static string DetermineProjectType(string csprojContent)
        {
            if (csprojContent.IndexOf(SharePointKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "SharePoint";
            }

            if (csprojContent.IndexOf(WebFormsKeyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                csprojContent.IndexOf(WebForms2Keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "WebForms";
            }

            if (csprojContent.IndexOf(NetSdkKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return csprojContent.IndexOf("Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "AspNetCore"
                    : "DotNetCore";
            }

            return "ClassLibrary";
        }

        private static IEnumerable<string> DiscoverFrontendDirectories(string rootPath)
        {
            var frontendDirectories = new List<string>();
            try
            {
                foreach (var packageJsonPath in Directory.EnumerateFiles(rootPath, "package.json", SearchOption.AllDirectories))
                {
                    var directory = Path.GetDirectoryName(packageJsonPath) ?? string.Empty;
                    if (ShouldSkipDirectory(directory))
                    {
                        continue;
                    }

                    var angularJsonPath = Path.Combine(directory, "angular.json");
                    if (File.Exists(angularJsonPath) || PackageJsonContainsAngular(packageJsonPath))
                    {
                        frontendDirectories.Add(directory);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SolutionScanner] Frontend discovery error: " + ex.Message);
            }

            return frontendDirectories;
        }

        private static bool PackageJsonContainsAngular(string packageJsonPath)
        {
            try
            {
                var packageJson = JObject.Parse(File.ReadAllText(packageJsonPath));
                return DependencySectionContains(packageJson["dependencies"] as JObject) ||
                       DependencySectionContains(packageJson["devDependencies"] as JObject);
            }
            catch
            {
                return false;
            }
        }

        private static bool DependencySectionContains(JObject dependencies)
        {
            if (dependencies == null)
            {
                return false;
            }

            return dependencies.Properties().Any(p => string.Equals(p.Name, AngularCoreKeyword, StringComparison.OrdinalIgnoreCase));
        }

        private static bool ShouldSkipDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return true;
            }

            return directory.IndexOf("\\node_modules\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   directory.IndexOf("\\bin\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   directory.IndexOf("\\obj\\", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   directory.IndexOf("\\.git\\", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private async Task<List<CodeIssue>> ProcessFileAsync(
            string filePath,
            string projectName,
            List<FileSuppression> fileSuppressions,
            System.Collections.Concurrent.ConcurrentBag<ScanError> errors,
            CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();

            var ext = Path.GetExtension(filePath);
            string fileType;
            if (!ExtensionToFileType.TryGetValue(ext, out fileType))
            {
                return new List<CodeIssue>();
            }

            var fileName = Path.GetFileName(filePath);
            if (fileName.Equals("web.config", StringComparison.OrdinalIgnoreCase) ||
                fileName.EndsWith(".config", StringComparison.OrdinalIgnoreCase))
            {
                fileType = FileTypeTokens.Config;
            }

            IFileAnalyzer analyzer;
            if (!_analyzers.TryGetValue(fileType, out analyzer))
            {
                return new List<CodeIssue>();
            }

            FileContext context = null;
            try
            {
                context = await analyzer.BuildContextAsync(filePath, projectName, ct);
                if (context != null)
                {
                    context.SuppressedRules = GetSuppressedRulesForFile(filePath, fileSuppressions);
                }
            }
            catch (Exception ex)
            {
                errors.Add(new ScanError
                {
                    FilePath = filePath,
                    ErrorMessage = "Failed to build file context: " + ex.Message
                });
                return new List<CodeIssue>();
            }

            try
            {
                if (context == null)
                {
                    return new List<CodeIssue>();
                }

                return _ruleEngine.Execute(context);
            }
            catch (Exception ex)
            {
                errors.Add(new ScanError
                {
                    FilePath = filePath,
                    ErrorMessage = "Rule engine failure: " + ex.Message
                });
                return new List<CodeIssue>();
            }
        }

        private static ScanSummary BuildSummary(SolutionModel solution, List<CodeIssue> issues)
        {
            var cs = 0;
            var aspx = 0;
            var js = 0;
            var css = 0;
            var config = 0;
            var xml = 0;
            foreach (var project in solution.Projects)
            {
                foreach (var file in project.Files)
                {
                    switch (Path.GetExtension(file).ToLowerInvariant())
                    {
                        case ".cs":
                            cs++;
                            break;
                        case ".aspx":
                        case ".ascx":
                        case ".master":
                            aspx++;
                            break;
                        case ".js":
                            js++;
                            break;
                        case ".css":
                            css++;
                            break;
                        case ".config":
                            config++;
                            break;
                        case ".xml":
                        case ".feature":
                            xml++;
                            break;
                    }
                }
            }

            var activeIssues = issues.Where(i => !i.IsSuppressed).ToList();

            return new ScanSummary
            {
                TotalProjects = solution.Projects.Count,
                TotalFilesScanned = solution.TotalFileCount,
                TotalIssuesFound = activeIssues.Count,
                SuppressedCount = issues.Count(i => i.IsSuppressed),
                CSharpFiles = cs,
                AspxFiles = aspx,
                JavaScriptFiles = js,
                CssFiles = css,
                ConfigFiles = config,
                XmlFiles = xml,
                SecurityIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Security),
                PerformanceIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Performance),
                DocumentationIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Documentation),
                NamingIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Naming),
                ComplexityIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Complexity),
                DeadCodeIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.DeadCode),
                AspNetIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.AspNet),
                SharePointIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.SharePoint),
                JavaScriptIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.JavaScript),
                CssIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Css),
                ConfigIssues = activeIssues.Count(i => i.IssueType == IssueTypeConstants.Config)
            };
        }

        private static QualityScore CalculateScore(SolutionModel solution, List<CodeIssue> issues)
        {
            var totalFiles = Math.Max(solution.TotalFileCount, 1);
            var activeIssues = issues.Where(i => !i.IsSuppressed).ToList();

            if (activeIssues.Count == 0)
            {
                return new QualityScore
                {
                    OverallScore = 100.0,
                    ProjectScores = solution.Projects.ToDictionary(p => p.ProjectName, p => 100.0)
                };
            }

            var standardsCats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Naming", "Documentation", "Complexity", "Style", "Formatting", "CodeQuality" };
            var securityPerfCats = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Security", "Performance", "DeadCode", "AspNet", "SharePoint", "Config", "JavaScript", "Css", "Reliability" };

            var presentCategories = activeIssues.Select(i => i.IssueType).Where(c => !string.IsNullOrEmpty(c)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            bool isStandardsOnly = presentCategories.Count > 0 && presentCategories.All(c => standardsCats.Contains(c));
            bool isSecurityPerfOnly = presentCategories.Count > 0 && presentCategories.All(c => securityPerfCats.Contains(c));

            // In Code Optimization & Security mode, exclude Medium and Low style issues (like documentation & naming) from rating
            if (isSecurityPerfOnly)
            {
                activeIssues = activeIssues.Where(i => i.Severity == Severity.Critical || i.Severity == Severity.High).ToList();
            }

            var totalPenalty = activeIssues.Sum(i => SeverityWeight(i.Severity, isStandardsOnly));
            var penaltyPerFile = totalPenalty / totalFiles;
            var overall = Math.Max(0, Math.Min(100, 100 - (penaltyPerFile * 8.0)));

            var projectScores = new Dictionary<string, double>();
            foreach (var project in solution.Projects)
            {
                var projectFiles = Math.Max(project.Files.Count, 1);
                var projectIssues = activeIssues.Where(i => i.ProjectName == project.ProjectName).ToList();
                if (projectIssues.Count == 0)
                {
                    projectScores[project.ProjectName] = 100.0;
                }
                else
                {
                    var projectPenalty = projectIssues.Sum(i => SeverityWeight(i.Severity, isStandardsOnly));
                    var projectPenaltyPerFile = projectPenalty / projectFiles;
                    projectScores[project.ProjectName] = Math.Round(Math.Max(0, Math.Min(100, 100 - (projectPenaltyPerFile * 8.0))), 1);
                }
            }

            return new QualityScore
            {
                OverallScore = Math.Round(overall, 1),
                ProjectScores = projectScores
            };
        }

        private static double SeverityWeight(Severity severity, bool isStandardsOnly)
        {
            switch (severity)
            {
                case Severity.Critical:
                    return 5.0;
                case Severity.High:
                    return 2.5;
                case Severity.Medium:
                    return isStandardsOnly ? 1.0 : 0.4;
                case Severity.Low:
                    return isStandardsOnly ? 0.3 : 0.1;
                default:
                    return 0.0;
            }
        }

        private List<FileSuppression> LoadFileSuppressions(string solutionDir)
        {
            var list = new List<FileSuppression>();
            string rcPath = Path.Combine(solutionDir, ".scansharprc");
            if (!File.Exists(rcPath))
            {
                return list;
            }

            try
            {
                string jsonText = File.ReadAllText(rcPath);
                var obj = JObject.Parse(jsonText);
                var suppressions = obj["suppressions"] as JArray;
                if (suppressions != null)
                {
                    foreach (var token in suppressions)
                    {
                        var path = token["path"]?.ToString();
                        var rulesToken = token["rules"] as JArray;
                        if (!string.IsNullOrEmpty(path) && rulesToken != null)
                        {
                            var rules = rulesToken.Select(r => r.ToString()).ToList();
                            list.Add(new FileSuppression { PathPattern = path, Rules = rules });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[SolutionScanner] Error loading .scansharprc: " + ex.Message);
            }

            return list;
        }

        private HashSet<string> GetSuppressedRulesForFile(string filePath, List<FileSuppression> fileSuppressions)
        {
            var suppressedRulesForFile = new HashSet<string>();
            foreach (var suppression in fileSuppressions)
            {
                if (MatchGlob(suppression.PathPattern, filePath))
                {
                    foreach (var rule in suppression.Rules)
                    {
                        suppressedRulesForFile.Add(rule);
                    }
                }
            }
            return suppressedRulesForFile;
        }

        public static bool MatchGlob(string globPattern, string filePath)
        {
            string normalizedPath = filePath.Replace('\\', '/');
            string normalizedPattern = globPattern.Replace('\\', '/');

            string regexPattern = System.Text.RegularExpressions.Regex.Escape(normalizedPattern)
                .Replace(@"\*\*\/", "(?:.*/)?")
                .Replace(@"\*\*", ".*")
                .Replace(@"\*", "[^/]*")
                .Replace(@"\?", ".");
            
            string finalRegex = "(?:^|/)" + regexPattern + "$";
            return System.Text.RegularExpressions.Regex.IsMatch(normalizedPath, finalRegex, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
    }

    public class FileSuppression
    {
        public string PathPattern { get; set; }
        public List<string> Rules { get; set; }
    }
}
