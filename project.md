# ScanSharp — Complete Project Documentation

> **Version:** 1.0  
> **Generated:** 26 March 2026  
> **Solution:** `ScanSharp.sln`  
> **Location:** `E:\Backup\ScanSharp\`  
> **Visual Studio Version:** 17 (VS 2022+)

---

## 1. Project Overview

**ScanSharp** is a **desktop static code analysis tool** built with C# and WPF. It scans .NET solutions (WebForms, SharePoint, Class Libraries) for code quality, security, performance, naming, complexity, documentation, and framework-specific issues. It uses **Roslyn** for C# AST/semantic analysis and **regex-based** analysis for non-C# files (ASPX, JS, CSS, Config).
### Key Features

| Feature | Description |
|---|---|
| **80+ Code Review Rules** | 12 categories including Security, Performance, and Framework-specific issues (DONE) |
| **Strategic Dashboard** | Visual charts for severity distribution, categorical impact, and project health (DONE) |
| **Parallel Scanning** | Multi-threaded analysis using all CPU cores with SemaphoreSlim throttling (DONE) |
| **Incremental Caching** | Skips unchanged files using MD5-based incremental scanning (DONE) |
| **Theme Toggling** | Seamless switching between premium Light and Dark modes (DONE) |
| **AI Document Gen** | Generates README, HLD, LLD via Claude AI with 100% offline local fallback (DONE) |
| **Multi-Format Export** | Professional PDF, Excel (Multi-sheet), Word, and Markdown reporting (DONE) |

---

## 2. Solution Structure (UPDATED)

```
ScanSharp.sln
├── ScanSharp.Core/           # Core scanning engine
│   ├── Analyzer/             # Specialized file analyzers
│   ├── Models/               # Data & result models
│   ├── Report/               # Excel, PDF, Word, MD generators
│   ├── Rules/                # 80+ review rule implementations
│   ├── Scanner/              # Parallel orchestration & discovery
│   └── Services/             # Caching, Connectivity, Templates
│
├── ScanSharp.UI/             # WPF desktop application
│   ├── Views/                # Dashboard, Results, Main, Gen windows
│   ├── ViewModels/           # MVVM view models (Dashboard, Results, etc)
│   ├── Services/             # Theme switching management
│   └── Themes/               # Light, Dark, and Base XAML dictionaries
```
ased)
│   ├── Rules/                # (empty — tests to be added)
│   └── Scanner/              # (empty — tests to be added)
│
├── TestRunner/               # Console E2E test harness
│   └── Program.cs
│
├── resources/
│   └── rules.json            # Rule configuration (60 rules)
│
├── build_errors.log
├── error_only.log
└── full_build.log
```

### Total File Count

| Type | Count |
|---|---|
| C# Source Files (`.cs`) | **82** |
| XAML Files | **10** |
| JSON Configuration | **1** |
| Project Files (`.csproj`) | **4** |
| Solution File (`.sln`) | **1** |
| **Total Source Files** | **~98** |

---

## 3. Projects & Build Configuration

### 3.1 ScanSharp.Core (Class Library)

| Property | Value |
|---|---|
| **Target Framework** | `.NET Framework 4.8` |
| **Language Version** | C# 7.3 |
| **Nullable** | Disabled |
| **Implicit Usings** | Disabled |
| **Documentation** | XML doc generation enabled |

**NuGet Dependencies:**

| Package | Version | Purpose |
|---|---|---|
| `Microsoft.CodeAnalysis.CSharp` | 3.11.0 | Roslyn parser — SyntaxTree, SemanticModel |
| `Microsoft.CodeAnalysis.Workspaces.MSBuild` | 3.11.0 | MSBuild workspace integration |
| `iTextSharp` | 5.5.13.3 | PDF report generation |
| `Newtonsoft.Json` | 13.0.3 | rules.json deserialization |
| `Microsoft.Build.Locator` | 1.4.1 | Locate MSBuild SDK at runtime |

### 3.2 ScanSharp.UI (WPF Application)

| Property | Value |
|---|---|
| **Output Type** | WinExe |
| **Target Framework** | `.NET Framework 4.8` |
| **Language Version** | C# 7.3 |
| **UI Framework** | WPF + WinForms (for `FolderBrowserDialog`) |
| **Application Icon** | `ScanSharp.ico` |
| **Manifest** | `app.manifest` — runs as `asInvoker`, supports Windows 10/11 |
| **Startup Window** | `Views/MainWindow.xaml` |

**References:**
- All Core NuGet packages (same as ScanSharp.Core)
- System Framework assemblies: `System`, `System.Core`, `System.Xml.Linq`, `System.Data`, `System.Net.Http`, `System.Xml`, `WindowsBase`, `PresentationCore`, `PresentationFramework`
- Project reference → `ScanSharp.Core`

### 3.3 ScanSharp.Tests (xUnit Test Project)

| Property | Value |
|---|---|
| **Target Framework** | `.NET Framework 4.8` |
| **Test Framework** | xUnit 2.4.2 |
| **Test Runner** | xunit.runner.visualstudio 2.4.5 |
| **SDK** | Microsoft.NET.Test.Sdk 17.8.0 |
| **Status** | Scaffolded — directories exist but no tests written yet |

### 3.4 TestRunner (Console App)

| Property | Value |
|---|---|
| **Target Framework** | `net8.0-windows` |
| **Output Type** | Exe |
| **Purpose** | End-to-end integration test harness |

> **Note:** This project targets .NET 8 while the rest target .NET Framework 4.8. There may be cross-targeting compatibility issues with the `ScanSharp.Core` reference.

---

## 4. Architecture & Data Flow

### 4.1 High-Level Pipeline

```
User selects folder/solution
         │
         ▼
┌─────────────────────────────┐
│   SolutionScanner           │
│   .ScanFolderAsync()        │  ← Discovery Phase
│   - Parse .sln file         │
│   - Find .csproj files      │
│   - Collect supported files │
│   - Detect project types    │
└─────────┬───────────────────┘
          │ SolutionModel
          ▼
┌─────────────────────────────┐
│   SolutionScanner           │
│   .ScanAsync()              │  ← Analysis Phase
│   - For each file:          │
│     1. Route to Analyzer    │
│     2. Build FileContext    │
│     3. Execute RuleEngine   │
│   - Build ScanSummary       │
│   - Calculate QualityScore  │
└─────────┬───────────────────┘
          │ ScanResult
          ▼
┌─────────────────────────────┐
│   UI / PDF Export           │
│   - ScanResultsWindow       │
│   - PdfReportGenerator      │
└─────────────────────────────┘
```

### 4.2 Component Diagram

```
┌─────────────────────── ScanSharp.Core ──────────────────────┐
│                                                              │
│  Scanner/                                                    │
│  ├── ISolutionScanner    (interface)                         │
│  ├── SolutionScanner     (orchestrator)                      │
│  ├── ScannerFactory      (composition root)                  │
│  └── FileTypeTokens      (constants)                         │
│                                                              │
│  Analyzer/                                                   │
│  ├── IFileAnalyzer       (interface)                         │
│  ├── CSharpFileAnalyzer  (Roslyn AST + SemanticModel)        │
│  ├── AspxFileAnalyzer    (raw text)                           │
│  ├── JavaScriptFileAnalyzer (raw text)                        │
│  ├── CssFileAnalyzer     (raw text)                           │
│  ├── ConfigFileAnalyzer  (raw text)                           │
│  └── RoslynReferenceProvider (metadata refs)                  │
│                                                              │
│  Rules/                                                      │
│  ├── ICodeReviewRule     (interface)                          │
│  ├── CodeReviewRuleBase  (abstract base)                      │
│  ├── RuleEngine          (execution orchestrator)             │
│  ├── RuleLoader          (reflection + JSON config)           │
│  └── 60 concrete rule classes across 11 subdirs              │
│                                                              │
│  Models/                                                     │
│  ├── CodeIssue, FileContext, ScanResult, ScanSummary         │
│  ├── QualityScore, SolutionModel, ProjectModel               │
│  └── TreeNodeModel                                           │
│                                                              │
│  Report/                                                     │
│  └── PdfReportGenerator  (iTextSharp)                         │
│                                                              │
└──────────────────────────────────────────────────────────────┘

┌─────────────────────── ScanSharp.UI ────────────────────────┐
│  ViewModels/                                                 │
│  ├── MainViewModel       (browse, discover, scan)            │
│  ├── ScanResultsViewModel (filter, snippet, export)          │
│  ├── RuleSettingsViewModel (CRUD rules.json)                 │
│  └── RelayCommand        (ICommand implementation)           │
│                                                              │
│  Views/                                                      │
│  ├── MainWindow          (toolbar, tree, summary, progress)  │
│  ├── ScanResultsWindow   (issues list, detail, code viewer)  │
│  ├── RuleSettingsWindow  (rule CRUD, filter by category)     │
│  ├── HelpWindow          (user guide)                        │
│  └── ResultsView         (reusable results panel)            │
│                                                              │
│  Converters/ (6)                                             │
│  Themes/ (ModernTheme.xaml)                                  │
│  App.xaml (startup, themes, error handling)                   │
└──────────────────────────────────────────────────────────────┘
```

---

## 5. Data Models (Detailed)

### 5.1 `Severity` (Enum)

```
Critical → Security vulnerabilities / must fix immediately
High     → Serious issues with significant impact
Medium   → Should be fixed but does not block release
Low      → Minor code quality / style issues
Info     → Informational suggestions
```

### 5.2 `CodeIssue`

| Property | Type | Description |
|---|---|---|
| `RuleId` | `string` | Rule identifier, e.g. `"CR023"` |
| `FileName` | `string` | File name (no path) |
| `FilePath` | `string` | Absolute file path |
| `ProjectName` | `string` | Project owning the file |
| `MethodName` | `string` | Enclosing method name (empty if N/A) |
| `LineNumber` | `int` | 1-based line number |
| `IssueType` | `string` | Category string constant |
| `Severity` | `Severity` | Issue severity level |
| `Description` | `string` | Human-readable issue description |
| `Recommendation` | `string` | Actionable fix suggestion |
| `CodeSnippet` | `string[]` | 11-line snippet (5 before, issue line, 5 after) |
| `SnippetHighlightLine` | `int` | 0-based index of the issue line in snippet |

### 5.3 `FileContext`

| Property | Type | Description |
|---|---|---|
| `FilePath` | `string` | Absolute path |
| `FileName` | `string` | Filename with extension |
| `ProjectName` | `string` | Owning project |
| `FileType` | `string` | Token: `"cs"`, `"aspx"`, `"js"`, `"css"`, `"config"`, `"xml"` |
| `RawContent` | `string` | Raw file text |
| `Lines` | `string[]` | Split lines |
| `SyntaxTree` | `SyntaxTree` | Roslyn AST (null for non-C#) |
| `SemanticModel` | `SemanticModel` | Roslyn semantic info (null for non-C#) |

### 5.4 `ScanResult`

| Property | Type | Description |
|---|---|---|
| `Solution` | `SolutionModel` | Scanned solution info |
| `Issues` | `List<CodeIssue>` | All detected issues |
| `Errors` | `List<ScanError>` | Errors encountered during scan |
| `Summary` | `ScanSummary` | Aggregated statistics |
| `Score` | `QualityScore` | Quality score and grade |
| `ScanDuration` | `TimeSpan` | Total scan time |
| `ScanDate` | `DateTime` | When the scan ran |

Computed properties: `SecurityIssues`, `PerformanceIssues`, `DocumentationIssues`, `CodeQualityIssues`.

### 5.5 `ScanSummary`

Statistical counters: `TotalProjects`, `TotalFilesScanned`, `TotalIssuesFound`, plus per-file-type counts (`CSharpFiles`, `AspxFiles`, `JavaScriptFiles`, `CssFiles`, `ConfigFiles`, `XmlFiles`) and per-category issue counts (`SecurityIssues`, `PerformanceIssues`, `DocumentationIssues`, `NamingIssues`, `ComplexityIssues`, `DeadCodeIssues`, `AspNetIssues`, `SharePointIssues`, `JavaScriptIssues`, `CssIssues`, `ConfigIssues`).

### 5.6 `QualityScore`

| Property | Type | Description |
|---|---|---|
| `OverallScore` | `double` | 0.0 to 100.0 |
| `ProjectScores` | `Dictionary<string, double>` | Per-project scores |
| `Grade` | `string` (computed) | A (≥90), B (≥80), C (≥70), D (≥60), F (<60) |
| `Label` | `string` (computed) | Excellent, Good, Acceptable, Needs Improvement, Critical |

**Scoring Formula:**
```
penalty   = Σ SeverityWeight(issue) for all issues
normalized = penalty / (totalFiles × 10)
score      = max(0, min(100, 100 - normalized × 100))
```

**Severity Weights:** Critical = 10, High = 6, Medium = 3, Low = 1, Info = 0.

### 5.7 `SolutionModel`

| Property | Type |
|---|---|
| `SolutionName` | `string` |
| `SolutionPath` | `string` |
| `Projects` | `List<ProjectModel>` |
| `TotalFileCount` | `int` (computed) |
| `ScanDate` | `DateTime` |

### 5.8 `ProjectModel`

| Property | Type | Description |
|---|---|---|
| `ProjectName` | `string` | Display name |
| `ProjectPath` | `string` | Path to `.csproj` |
| `ProjectType` | `string` | `"WebForms"`, `"SharePoint"`, `"ClassLibrary"`, `"Unknown"` |
| `Files` | `List<string>` | File paths in project |

### 5.9 `TreeNodeModel`

Used for WPF `TreeView` binding. Implements `INotifyPropertyChanged`.

| Property | Type |
|---|---|
| `Name` | `string` |
| `FullPath` | `string` |
| `Type` | `NodeType` (Solution, Project, Folder, File) |
| `IsChecked` | `bool` |
| `IsExpanded` | `bool` |
| `Children` | `ObservableCollection<TreeNodeModel>` |

### 5.10 `ScanError`

| Property | Type |
|---|---|
| `FilePath` | `string` |
| `ErrorMessage` | `string` |
| `RuleId` | `string` (nullable) |

### 5.11 `ScanProgressReport`

| Property | Type |
|---|---|
| `CurrentProject` | `string` |
| `CurrentFile` | `string` |
| `FilesScanned` | `int` |
| `TotalFiles` | `int` |
| `IssuesDetected` | `int` |

### 5.12 `IssueTypeConstants`

String constants for all 12 issue categories: `Security`, `Performance`, `Documentation`, `CodeQuality`, `Naming`, `Complexity`, `DeadCode`, `AspNet`, `SharePoint`, `JavaScript`, `Css`, `Config`.

---

## 6. Scanner Engine (Detailed)

### 6.1 `ISolutionScanner` Interface

```csharp
Task<SolutionModel> ScanFolderAsync(string rootPath, CancellationToken ct);
Task<ScanResult>    ScanAsync(SolutionModel solution, IProgress<ScanProgressReport> progress, CancellationToken ct);
```

### 6.2 `SolutionScanner` — Discovery Phase

1. Accepts a folder path or `.sln` file
2. If `.sln` exists, parses it line-by-line to extract `.csproj` paths (simple text parsing)
3. Falls back to recursive `*.csproj` search if no .sln or no projects found
4. Falls back to a "virtual project" (entire folder) if no .csproj found
5. For each project:
   - Reads `.csproj` to determine project type (SharePoint vs WebForms vs ClassLibrary)
   - Collects all files with supported extensions recursively
6. Returns a populated `SolutionModel`

**Supported Extensions:**
| Extension | FileType Token |
|---|---|
| `.cs` | `cs` |
| `.aspx`, `.ascx`, `.master` | `aspx` |
| `.js` | `js` |
| `.css` | `css` |
| `.config` | `config` |
| `.xml`, `.feature` | `xml` |

**Project Type Detection:**
- Contains `"Microsoft.SharePoint"` → SharePoint
- Contains `"System.Web"` or `"WebApplication"` → WebForms
- Otherwise → ClassLibrary

### 6.3 `SolutionScanner` — Scan Phase

For each file in each project (sequentially, one at a time):
1. Determine `FileType` from extension
2. Route to the appropriate `IFileAnalyzer`
3. Call `analyzer.BuildContextAsync()` → produces `FileContext`
4. Pass `FileContext` to `RuleEngine.Execute()`
5. Collect all `CodeIssue` results
6. Report progress via `IProgress<ScanProgressReport>`

After all files:
- Build `ScanSummary` (file counts, issue category counts)
- Calculate `QualityScore` (weighted penalty formula)
- Return `ScanResult`

### 6.4 `ScannerFactory`

Composition root that wires everything together:
```
RuleLoader → loads rules from rules.json
RuleEngine → wraps all rules
5 Analyzers → CSharp, Aspx, JS, Css, Config
SolutionScanner → receives RuleEngine + Analyzers
```

---

## 7. File Analyzers (Detailed)

### 7.1 `IFileAnalyzer` Interface

```csharp
string FileType { get; }
Task<FileContext> BuildContextAsync(string filePath, string projectName, CancellationToken ct);
```

### 7.2 `CSharpFileAnalyzer`

1. Reads file content
2. Splits into lines
3. Parses with Roslyn `CSharpSyntaxTree.ParseText()`:
   - Uses `LanguageVersion.Latest`
   - Sets file path for accurate source locations
4. Creates a standalone `CSharpCompilation` for semantic analysis:
   - Uses `RoslynReferenceProvider.GetBasicReferences()` for framework assemblies
   - Won't resolve cross-project symbols but handles local resolution
5. Gets `SemanticModel` from compilation
6. Gracefully handles parse failures — sets SyntaxTree = null, rules still run on text

### 7.3 `RoslynReferenceProvider`

Provides a lazy-cached set of `MetadataReference` for standalone Roslyn compilations:
- `System.Private.CoreLib.dll`
- `System.Runtime.dll`, `System.Console.dll`, `System.Collections.dll`
- `System.Linq.dll`, `System.IO.dll`, `System.Text.RegularExpressions.dll`
- `System.Threading.dll`, `System.Net.Http.dll`, `netstandard.dll`

### 7.4 Text-Based Analyzers (Aspx, JS, CSS, Config)

All follow the same pattern:
1. Read raw file content
2. Split into lines
3. Set `SyntaxTree = null`, `SemanticModel = null`
4. Return `FileContext` with `FileType` set to appropriate token

---

## 8. Rule Engine (Detailed)

### 8.1 `ICodeReviewRule` Interface

```csharp
string RuleId { get; }
string Description { get; }
string Category { get; }
Severity Severity { get; }
bool IsEnabled { get; set; }
List<CodeIssue> Analyze(FileContext context);
bool AppliesTo(string fileType);
```

### 8.2 `CodeReviewRuleBase` (Abstract Base Class)

Provides shared helpers so rules focus only on detection logic:
- `CreateIssue()` — builds a `CodeIssue` with all common fields populated
- `ExtractSnippet(lines, lineNumber)` — extracts 11-line snippet centered on issue line, with line numbers and `>>>` markers
- `IsCodeBehindFile(fileName)` — detects `.aspx.cs`, `.ascx.cs`, `.master.cs`
- `IsSharePointFile(context)` — checks for `"Microsoft.SharePoint"` reference

### 8.3 `RuleEngine`

- Receives the full rule list (enabled + disabled)
- On `Execute(FileContext)`:
  - Filters to `IsEnabled && AppliesTo(context.FileType)`
  - Runs each rule in a try/catch — a failing rule never stops the scan
  - Aggregates all issues

### 8.4 `RuleLoader`

1. Discovers all `ICodeReviewRule` implementations via **reflection** on the assembly
2. Reads `rules.json` and maps `RuleId` → config (enabled/disabled, description, etc.)
3. Rules found in code but not in config → enabled by default
4. Returns sorted list by `RuleId`

---

## 9. Complete Rule Catalog (60 Rules)

### 9.1 Documentation Rules (8)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR001 | `MissingXmlSummaryRule` | Medium | Public methods must contain XML `<summary>` comments |
| CR002 | `MissingParamDocRule` | Medium | Public method parameters must be documented with `<param>` tags |
| CR003 | `MissingReturnsDocRule` | Low | Non-void public methods must include `<returns>` tag |
| CR004 | `MissingClassSummaryRule` | Medium | Classes must contain XML `<summary>` comments |
| CR005 | `MissingInterfaceSummaryRule` | Medium | Interfaces must contain XML `<summary>` comments |
| CR006 | `MissingPropertyDocRule` | Low | Public properties must contain XML documentation |
| CR007 | `MissingServiceDocRule` | Medium | Service/Repository classes must have XML documentation |
| CR008 | `MissingComplexLogicCommentRule` | Low | Complex methods (cyclomatic complexity > 5) must include inline comments |

### 9.2 Dead Code Rules (5)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR009 | `CommentedCodeRule` | Low | Commented-out code blocks must be removed |
| CR010 | `UnusedVariableRule` | Low | Unused local variables must be removed |
| CR011 | `UnusedPrivateMethodRule` | Medium | Unused private methods must be removed |
| CR012 | `EmptyCatchBlockRule` | High | Empty catch blocks are not allowed |
| CR013 | `TodoCommentRule` | Low | TODO comments must not remain in production code |

### 9.3 Naming Rules (5)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR014 | `CamelCaseVariableRule` | Low | Local variables must use camelCase |
| CR015 | `PascalCaseMethodRule` | Low | Methods must use PascalCase |
| CR016 | `PascalCaseClassRule` | Low | Classes must use PascalCase |
| CR017 | `UpperCaseConstantRule` | Low | Constants must use UPPER_SNAKE_CASE |
| CR018 | `BooleanNamingRule` | Low | Boolean variables must use meaningful prefixes (is, has, can, etc.) |

### 9.4 Complexity Rules (4)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR019 | `LongMethodRule` | Medium | Methods must not exceed 50 lines |
| CR020 | `SingleResponsibilityRule` | Medium | Methods must follow single responsibility principle |
| CR021 | `DeepNestingRule` | Medium | Deep nesting (> 4 levels) must be avoided |
| CR022 | `DuplicateLogicRule` | Medium | Duplicate logic must be extracted into shared methods |

### 9.5 Security Rules (7)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR023 | `SqlInjectionRule` | **Critical** | SQL queries must use parameterized queries |
| CR024 | `SqlConcatenationRule` | **Critical** | SQL string concatenation in command execution is forbidden |
| CR025 | `HardcodedCredentialsRule` | **Critical** | Hardcoded credentials must not appear in source code |
| CR026 | `SensitiveDataLoggingRule` | High | Sensitive data must not be written to logs |
| CR027 | `InputValidationRule` | High | User inputs must be validated before use |
| CR028 | `XssPreventionRule` | High | Response.Write output must be HTML-encoded |
| CR029 | `StackTraceExposureRule` | High | Stack traces must not be exposed to end users |

### 9.6 Performance Rules (6)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR030 | `DbCallInLoopRule` | High | Database calls inside loops cause N+1 query problems |
| CR031 | `UnnecessaryObjectCreationRule` | Medium | Unnecessary object creation inside loops wastes memory |
| CR032 | `LargeViewStateRule` | Medium | Large ViewState on data-bound controls degrades performance |
| CR033 | `MissingCacheRule` | Info | Frequently called DB methods should use caching |
| CR034 | `HeavyLinqRule` | Medium | Heavy LINQ chains (> 3 operations) impact performance |
| CR035 | `UnnecessaryDataLoadRule` | Medium | Avoid loading unnecessary data with SELECT * or GetAll() |

### 9.7 ASP.NET WebForms Rules (5)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR036 | `InlineScriptRule` | Medium | Inline `<% %>` code blocks in ASPX must be avoided |
| CR037 | `HardcodedPathRule` | High | Business logic / DB calls must not exist in code-behind |
| CR038 | `UpdatePanelRule` | Medium | ViewState should be disabled on data-bound controls |
| CR039 | `ControlNamingRule` | Medium | Page lifecycle methods must not exceed 30 lines |
| CR040 | `EventUnsubscriptionRule` | Medium | Event handlers must remain lightweight (max 20 lines) |

### 9.8 SharePoint Rules (6)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR041 | `CamlQueryRule` | **Critical** | Direct database access in SharePoint is forbidden |
| CR042 | `GetItemByIdRule` | High | Raw SQL in SharePoint — must use SharePoint APIs instead |
| CR043 | `SharePointDisposeRule` | High | SPSite/SPWeb must be properly disposed |
| CR044 | `ElevatedPrivilegesRule` | High | Large RunWithElevatedPrivileges blocks indicate misuse |
| CR045 | `SharePointPathRule` | Medium | Heavy logic in WebPart render methods degrades performance |
| CR046 | `UnsafeUpdatesRule` | High | Thread.Sleep() in UI/WebPart blocks the main thread |

### 9.9 JavaScript Rules (6)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR047 | `GlobalJsVariableRule` | Medium | Global JS variables pollute the global scope |
| CR048 | `InlineEventHandlerRule` | Medium | Inline JavaScript in markup is forbidden |
| CR049 | `JsConsoleLogRule` | Low | Direct element event binding should use event delegation |
| CR050 | `JsEvalRule` | Low | Unused JS functions must be removed |
| CR051 | `JsMinificationRule` | High | Synchronous AJAX calls block the browser |
| CR052 | `JsStrictModeRule` | Low | Meaningless JS function names are not allowed |

### 9.10 CSS Rules (4)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR053 | `InlineCssRule` | Low | Inline CSS style attributes must be avoided |
| CR054 | `DuplicateCssSelectorRule` | Medium | Duplicate CSS class definitions waste bandwidth |
| CR055 | `CssImportantRule` | Low | Overly complex CSS selectors reduce maintainability |
| CR056 | `CssNamingRule` | Low | Inconsistent CSS naming conventions detected |

### 9.11 Configuration Rules (4)

| Rule ID | Rule Class | Severity | Description |
|---|---|---|---|
| CR057 | `LocalConnectionStringRule` | **Critical** | Plaintext passwords in connection strings are a critical risk |
| CR058 | `CompilationDebugRule` | High | Debug mode must be disabled for production |
| CR059 | `CustomErrorConfigRule` | High | Custom error handling must not be disabled |
| CR060 | `SecureCookiesRule` | **Critical** | Hardcoded machine keys in config create vulnerabilities |

---

## 10. Rule Detection Techniques

Rules use two primary detection approaches:

### 10.1 Roslyn AST Analysis (C# files only)

Used by rules that need structural understanding:
- Walk `SyntaxTree.GetRoot().DescendantNodes()`
- Query specific node types: `MethodDeclarationSyntax`, `ClassDeclarationSyntax`, `BinaryExpressionSyntax`, `InvocationExpressionSyntax`, etc.
- Check `SemanticModel` for type resolution where needed
- Example: `SqlInjectionRule` — finds `AddExpression` where left operand is a SQL string literal

### 10.2 Regex/Text Analysis (All file types)

Used for pattern matching on raw content:
- Line-by-line iteration with `Regex.IsMatch()`
- Keyword searches in `RawContent`
- Example: ASPX inline `<% %>` detection, CSS `!important` detection, Config password patterns

---

## 11. PDF Report Generation

### `PdfReportGenerator` (596 lines)

Uses **iTextSharp 5.5.13.3** to create professional PDF reports.

**Report Structure:**

| Section | Contents |
|---|---|
| **Cover Page** | Project name, scan date, total issues, "CONFIDENTIAL" footer |
| **Scan Summary** | Stat cards (projects, files, issues, duration), category breakdown table with severity columns |
| **Issue Summary Table** | Compact table: Rule, Description, File, Method, Line — all issues sorted by severity |
| **Detailed Issue Report** | Per-issue blocks: Header (Rule ID + severity badge), Info grid, Description, Recommendation, Code snippet |
| **Quality Score** | Large score display, letter grade, per-project breakdown table |

**Design Features:**
- Dark grey + orange color scheme
- Severity color coding: Critical (red), High (orange), Medium (yellow), Low (grey)
- Code snippets with dark background and monospace font
- `SplitLate = false` for performance with large issue sets
- String truncation to prevent layout issues
- Progress reporting via `IProgress<int>` (0–100%)

---

## 12. UI Layer (Detailed)

### 12.1 Application Startup (`App.xaml.cs`)

1. Registers `MSBuildLocator.RegisterDefaults()` for Roslyn SDK discovery
2. Installs global unhandled exception handler → writes `ScanSharp_Error.log`
3. Installs UI thread exception handler → shows error dialog
4. Loads `ModernTheme.xaml` resource dictionary

### 12.2 Theme (`ModernTheme.xaml`)

**Color Palette (Premium Slates & Indigo):**

| Token | Color | Usage |
|---|---|---|
| `ColorBg` | `#020617` (Slate-950) | Background |
| `ColorSurface` | `#0f172a` (Slate-900) | Surface |
| `ColorBorder` | `#1e293b` (Slate-800) | Borders |
| `ColorPrimary` | `#6366f1` (Indigo-500) | Primary actions |
| `ColorPrimaryHover` | `#818cf8` | Hover state |
| `ColorTextPrimary` | `#f8fafc` | Primary text |
| `ColorTextSecondary` | `#94a3b8` | Secondary text |
| `ColorSuccess` | `#22c55e` | Success indicators |
| `ColorWarning` | `#f59e0b` | Warnings |
| `ColorDanger` | `#ef4444` | Errors |

**Custom Styles:**
- `GlassCard` — glassmorphism border with low-opacity background and drop shadow
- `SidebarButton` — transparent button with hover/active states
- `PrimaryButton` — Indigo-500 button with hover and disabled states
- Custom `ScrollBar` — minimal 8px wide with rounded thumb

**Font:** `Segoe UI, Segoe UI Variable Display, Inter, Roboto`

### 12.3 Main Window

- Two-panel layout: Left (300px) solution navigation + Right (flex) dashboard
- **Toolbar:** ScanSharp brand, Rule Settings button, Help button, Close button
- **Left Panel:** Browse button, drag/drop zone, hierarchical project tree with checkboxes
- **Right Panel (3 states):**
  1. **No folder:** Placeholder with icon + instructions
  2. **Folder loaded:** Pre-scan summary card (projects, files by type, estimated time) + START SCAN button
  3. **Scanning:** Progress bar + status text
- Window supports drag-to-move via `MouseDown → DragMove()`
- Window size: 1200×720, MinSize: 1100×700

### 12.4 Scan Results Window

- Category filter dropdown (All Issues, Security, Performance, etc.)
- Issues list sorted by severity (descending)
- Issue detail panel with code snippet viewer
- Code snippet lines with line numbers and highlighted issue line
- **Export PDF** button → `SaveFileDialog` → `PdfReportGenerator`
- **New Scan** button → opens new MainWindow and closes results

### 12.5 Rule Settings Window

- Rule list with DataGrid (RuleId, Category, Severity, Description, Enabled)
- Category filter dropdown
- Commands: Enable All, Disable All, Reset Default, Add Rule, Remove Rule, Save, Cancel
- Reads/writes `rules.json` directly

### 12.6 Help Window

- User guide / documentation window (7.5KB XAML)

### 12.7 WPF Value Converters (6)

| Converter | Purpose |
|---|---|
| `BooleanToVisibilityConverter` | Bool → Visible/Collapsed (supports Inverse) |
| `MappingConverter` | Generic value mapping |
| `NullToVisibilityConverter` | Null → Collapsed |
| `ProgressToVisibilityConverter` | Progress-based visibility |
| `SeverityToColorConverter` | Severity enum → SolidColorBrush |
| `ValueToVisibilityConverter` | Value-based visibility |

---

## 13. Configuration

### `rules.json`

Located at: `resources/rules.json` (19 KB, 485 lines)

Contains 60 rule configurations. Each rule entry:

```json
{
  "RuleId": "CR023",
  "Category": "Security",
  "Severity": "Critical",
  "Description": "SQL queries must use parameterized queries",
  "Recommendation": "Replace string-concatenated SQL with parameterized queries...",
  "Enabled": true
}
```

- **All 60 rules are enabled by default**
- The UI allows toggling rules on/off and saving back to this file
- `RuleLoader` reads this at startup and merges with discovered rule classes
- Rules in code but missing from JSON are auto-enabled

---

## 14. TestRunner (E2E Harness)

**Location:** `TestRunner/Program.cs`

Console application that:
1. Targets `E:\Projects\Prism\PRISM_V2` (hardcoded path)
2. Creates scanner via `ScannerFactory.CreateDefault()`
3. Calls `scanner.DiscoverAsync()` (note: uses `DiscoverAsync` instead of `ScanFolderAsync` — possible API mismatch)
4. Prints discovery results
5. Runs full scan with console progress
6. Prints top 10 issues

> **Issue:** References `scanner.DiscoverAsync()` which doesn't exist on `ISolutionScanner` — may need to be updated to `ScanFolderAsync()`.

---

## 15. Build Status & Known Issues

### Build Logs

- `build_errors.log` — empty (no errors)
- `full_build.log` — 5.7 KB build log
- `error_only.log` — 530 bytes (UTF-16LE encoded)
- `sln_build_errors.log` — empty

### Known Issues / Technical Debt

| # | Issue | Details |
|---|---|---|
| 1 | **TestRunner targets .NET 8** | `TestRunner.csproj` targets `net8.0-windows` while all other projects target `net48`. This may cause cross-targeting issues. |
| 2 | **TestRunner API mismatch** | `Program.cs` calls `scanner.DiscoverAsync()` but `ISolutionScanner` only defines `ScanFolderAsync()`. |
| 3 | **No unit tests** | `ScanSharp.Tests` has empty `Rules/` and `Scanner/` directories — no tests written yet. |
| 4 | **External image URLs in XAML** | `MainWindow.xaml` references Flaticon URLs for tree node icons — requires internet connectivity. Should bundle local assets. |
| 5 | **Controls directory empty** | `ScanSharp.UI/Controls/` exists but is empty — possibly planned for custom controls. |
| 6 | **WPF temp files** | Two `*_wpftmp.csproj` files in `ScanSharp.UI/` — should be gitignored/cleaned. |
| 7 | **Hardcoded test path** | `TestRunner` has hardcoded `E:\Projects\Prism\PRISM_V2` path. |
| 8 | **Severity mismatch** | `rules.json` defines CR033 as `"Info"` severity but the enum value may not parse correctly (the `Severity` enum doesn't include `Info` in JSON config handling). |

---

## 16. Dependency Map

```
ScanSharp.Core
  └── NuGet: Microsoft.CodeAnalysis.CSharp (3.11.0)
  └── NuGet: Microsoft.CodeAnalysis.Workspaces.MSBuild (3.11.0)
  └── NuGet: iTextSharp (5.5.13.3)
  └── NuGet: Newtonsoft.Json (13.0.3)
  └── NuGet: Microsoft.Build.Locator (1.4.1)

ScanSharp.UI
  └── ProjectRef: ScanSharp.Core
  └── NuGet: (same as Core)
  └── Framework: System, System.Core, System.Xml.Linq, System.Data,
                 System.Net.Http, System.Xml, WindowsBase,
                 PresentationCore, PresentationFramework

ScanSharp.Tests
  └── ProjectRef: ScanSharp.Core
  └── NuGet: Microsoft.NET.Test.Sdk (17.8.0)
  └── NuGet: xunit (2.4.2)
  └── NuGet: xunit.runner.visualstudio (2.4.5)
  └── NuGet: Microsoft.CodeAnalysis.CSharp (3.11.0)
  └── NuGet: Newtonsoft.Json (13.0.3)

TestRunner
  └── ProjectRef: ScanSharp.Core
```

---

## 17. File Inventory (All 82 C# Source Files)

### ScanSharp.Core — Analyzer (7 files)
1. `AspxFileAnalyzer.cs`
2. `CSharpFileAnalyzer.cs`
3. `ConfigFileAnalyzer.cs`
4. `CssFileAnalyzer.cs`
5. `IFileAnalyzer.cs`
6. `JavaScriptFileAnalyzer.cs`
7. `RoslynReferenceProvider.cs`

### ScanSharp.Core — Models (8 files)
8. `CodeIssue.cs`
9. `FileContext.cs`
10. `ProjectModel.cs`
11. `QualityScore.cs`
12. `ScanResult.cs`
13. `ScanSummary.cs`
14. `SolutionModel.cs`
15. `TreeNodeModel.cs`

### ScanSharp.Core — Scanner (4 files)
16. `FileTypeTokens.cs`
17. `ISolutionScanner.cs`
18. `ScannerFactory.cs`
19. `SolutionScanner.cs`

### ScanSharp.Core — Report (1 file)
20. `PdfReportGenerator.cs`

### ScanSharp.Core — Rules Infrastructure (4 files)
21. `ICodeReviewRule.cs`
22. `CodeReviewRuleBase.cs`
23. `RuleEngine.cs`
24. `RuleLoader.cs`

### ScanSharp.Core — Rules/Documentation (8 files)
25–32. `MissingXmlSummaryRule.cs`, `MissingParamDocRule.cs`, `MissingReturnsDocRule.cs`, `MissingClassSummaryRule.cs`, `MissingInterfaceSummaryRule.cs`, `MissingPropertyDocRule.cs`, `MissingServiceDocRule.cs`, `MissingComplexLogicCommentRule.cs`

### ScanSharp.Core — Rules/DeadCode (5 files)
33–37. `CommentedCodeRule.cs`, `UnusedVariableRule.cs`, `UnusedPrivateMethodRule.cs`, `EmptyCatchBlockRule.cs`, `TodoCommentRule.cs`

### ScanSharp.Core — Rules/Naming (5 files)
38–42. `CamelCaseVariableRule.cs`, `PascalCaseMethodRule.cs`, `PascalCaseClassRule.cs`, `UpperCaseConstantRule.cs`, `BooleanNamingRule.cs`

### ScanSharp.Core — Rules/Complexity (4 files)
43–46. `LongMethodRule.cs`, `SingleResponsibilityRule.cs`, `DeepNestingRule.cs`, `DuplicateLogicRule.cs`

### ScanSharp.Core — Rules/Security (7 files)
47–53. `SqlInjectionRule.cs`, `SqlConcatenationRule.cs`, `HardcodedCredentialsRule.cs`, `SensitiveDataLoggingRule.cs`, `InputValidationRule.cs`, `XssPreventionRule.cs`, `StackTraceExposureRule.cs`

### ScanSharp.Core — Rules/Performance (6 files)
54–59. `DbCallInLoopRule.cs`, `UnnecessaryObjectCreationRule.cs`, `LargeViewStateRule.cs`, `MissingCacheRule.cs`, `HeavyLinqRule.cs`, `UnnecessaryDataLoadRule.cs`

### ScanSharp.Core — Rules/AspNet (5 files)
60–64. `InlineScriptRule.cs`, `HardcodedPathRule.cs`, `UpdatePanelRule.cs`, `ControlNamingRule.cs`, `EventUnsubscriptionRule.cs`

### ScanSharp.Core — Rules/SharePoint (6 files)
65–70. `CamlQueryRule.cs`, `GetItemByIdRule.cs`, `SharePointDisposeRule.cs`, `ElevatedPrivilegesRule.cs`, `SharePointPathRule.cs`, `UnsafeUpdatesRule.cs`

### ScanSharp.Core — Rules/JavaScript (6 files)
71–76. `GlobalJsVariableRule.cs`, `InlineEventHandlerRule.cs`, `JsConsoleLogRule.cs`, `JsEvalRule.cs`, `JsMinificationRule.cs`, `JsStrictModeRule.cs`

### ScanSharp.Core — Rules/Css (4 files)
77–80. `InlineCssRule.cs`, `DuplicateCssSelectorRule.cs`, `CssImportantRule.cs`, `CssNamingRule.cs`

### ScanSharp.Core — Rules/Config (4 files)
81–84 (adjusted). `LocalConnectionStringRule.cs`, `CompilationDebugRule.cs`, `CustomErrorConfigRule.cs`, `SecureCookiesRule.cs`

### ScanSharp.UI (12 C# files)
- `App.xaml.cs`
- `Views/MainWindow.xaml.cs`, `Views/ScanResultsWindow.xaml.cs`, `Views/RuleSettingsWindow.xaml.cs`, `Views/HelpWindow.xaml.cs`, `Views/ResultsView.xaml.cs`
- `ViewModels/MainViewModel.cs`, `ViewModels/ScanResultsViewModel.cs`, `ViewModels/RuleSettingsViewModel.cs`
- `Converters/BooleanToVisibilityConverter.cs`, `Converters/SeverityToColorConverter.cs`, `Converters/NullToVisibilityConverter.cs`, + 3 more

### TestRunner (1 file)
- `Program.cs`

---

## 18. Design Patterns Used

| Pattern | Where |
|---|---|
| **MVVM** | ViewModels bind to Views via `DataContext`, no code-behind logic |
| **Strategy** | `IFileAnalyzer` implementations for each file type |
| **Template Method** | `CodeReviewRuleBase.CreateIssue()` + `Analyze()` |
| **Factory** | `ScannerFactory.CreateDefault()` |
| **Observer** | `IProgress<T>` for scan progress reporting |
| **Composition Root** | `ScannerFactory` wires all dependencies |
| **Command** | `RelayCommand` for WPF ICommand binding |
| **Reflection-Based Discovery** | `RuleLoader` finds rules via assembly scanning |

---

## 19. Summary Statistics

| Metric | Value |
|---|---|
| Total C# source files | 82 |
| Total XAML files | 10 |
| Total code review rules | 60 |
| Rule categories | 12 |
| File types analyzed | 6 (cs, aspx, js, css, config, xml) |
| NuGet packages | 7 unique |
| Projects in solution | 4 |
| Target framework | .NET Framework 4.8 (C# 7.3) |
| UI framework | WPF + WinForms |
| Test framework | xUnit 2.4.2 |
| PDF library | iTextSharp 5.5.13.3 |
| Roslyn version | 3.11.0 |
