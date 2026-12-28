# ScanSharp

**Discover. Understand. Document.**

ScanSharp is a WPF desktop static code analysis, SharePoint migration readiness, and SQL Server inspection tool built on **.NET Framework 4.8** (`net48`, `x64`, C# 7.3) and **Roslyn** (`Microsoft.CodeAnalysis.CSharp` 3.11.0).

---

## Problem Statement & Vision

Legacy enterprise .NET, ASP.NET WebForms, SharePoint, and SQL Server codebases often accumulate technical debt, undocumented dependencies, security risks, and migration blockers. ScanSharp provides a fast, offline-first desktop analyzer that:

- **Discovers** solutions, projects, third-party libraries, database schemas, and SharePoint `.wsp` packages.
- **Understands** code quality, security, complexity, async/dispose patterns, and T-SQL/schema relationships using Roslyn and `Microsoft.SqlServer.TransactSql.ScriptDom`.
- **Documents** findings into structured **Excel (`.xlsx`)** and **PDF (`.pdf`)** reports, remediation guides, and interactive dependency graphs.

---

## Key Features (Verified Against Source Code)

- **Multi-Language Static Analysis**:
  - **C# (`CSharpFileAnalyzer`)**: Roslyn-based analysis across rules in `Async`, `CodeQuality`, `Complexity`, `DeadCode`, `Dispose`, `Documentation`, `ExceptionHandling`, `Naming`, `Performance`, `Security`, `Solid`, and `SharePoint`.
  - **ASP.NET / WebForms (`AspxFileAnalyzer`)**: `.aspx`, `.ascx`, `.master` markup and code-behind analysis.
  - **JavaScript & CSS (`JavaScriptFileAnalyzer`, `CssFileAnalyzer`)**: Client-side code and third-party vendor library detection (`LibraryDetector`, including Highcharts, DataTables, Bootstrap, Select2, Moment.js, etc.).
  - **Configuration (`ConfigFileAnalyzer`)**: `web.config` / `app.config` security and configuration checks.
- **SharePoint 2016 → Subscription Edition (SE) Migration Module**:
  - Dedicated `SPMigrationScanner`, `SPMigrationRuleService`, `SPMigrationScoreEngine`, and `WspCabExtractor` (via `WixToolset.Dtf.Compression.Cab`) with 50 rules defined in `resources/sp2016-se-rules.json`.
- **SQL Server & T-SQL Analysis**:
  - `SqlConnectionService`, `ConnectionProfileService`, `TableRelationshipService`, and `TSqlParserFactory` (`Microsoft.SqlServer.TransactSql.ScriptDom`) with rules in `resources/sql-rules.json`.
- **Codebase Insights & Design Extraction**:
  - `CodebaseInsightsService`, `DesignExtractorService`, and `DuplicateCodeDetectorService`.
  - Interactive graph visualization assets (`cytoscape.min.js`, `dagre.min.js`, `cytoscape-dagre.min.js`) in `ScanSharp.UI/Resources/html/`.
- **Reporting & Remediation**:
  - **Excel**: `ExcelReportGenerator` (EPPlus), `SPMigrationExcelReportBuilder`, `RuleInventoryExcelService`.
  - **PDF**: `PdfReportGenerator` (iTextSharp), `SPMigrationPdfReportBuilder`.
  - **Context & Remediation**: `FindingRemediationDetailer`, `SourceContextExtractor`.

---

## Supported Languages, Frameworks & Project Types

| Category | Supported Targets | Analyzer / Engine |
| :--- | :--- | :--- |
| **C# / .NET** | .NET Framework 4.8 solutions & projects | `CSharpFileAnalyzer` (Roslyn 3.11.0) |
| **ASP.NET** | WebForms (`.aspx`, `.ascx`, `.master`) | `AspxFileAnalyzer` |
| **Web Frontend** | JavaScript, CSS, vendor libraries | `JavaScriptFileAnalyzer`, `CssFileAnalyzer`, `LibraryDetector` |
| **Configuration** | `web.config`, `app.config`, XML configs | `ConfigFileAnalyzer` |
| **SharePoint** | SP 2016 → SE solutions & `.wsp` CABs | `SPMigrationScanner`, `WspCabExtractor` |
| **SQL Server** | T-SQL scripts & live DB connections | `TSqlParserFactory`, `SqlConnectionService` |

---

## Technical Architecture

```mermaid
flowchart TD
    UI["ScanSharp.UI (WPF Desktop)"] --> Core["ScanSharp.Core"]
    Core --> Scanners["Scanner Layer<br/>SolutionScanner / SPMigrationScanner"]
    Core --> Analyzers["Analyzer Layer<br/>Roslyn C#, ASPX, JS, CSS, Config"]
    Core --> DB["Database Layer<br/>TSqlParserFactory / SqlConnectionService"]
    Core --> Services["Services Layer<br/>Insights, DesignExtractor, DuplicateDetector, Cache"]
    Scanners --> Rules["Rule Engines<br/>rules.json, sql-rules.json, sp2016-se-rules.json"]
    Analyzers --> Rules
    DB --> Rules
    Rules --> Reports["Report Generators<br/>Excel (EPPlus) & PDF (iTextSharp)"]
```

### Analysis & Reporting Workflow

```mermaid
sequenceDiagram
    participant User
    participant UI as ScanSharp.UI
    participant Scanner as SolutionScanner / SPMigrationScanner
    participant Analyzer as File Analyzers & Rule Engines
    participant Report as Excel / PDF Generators

    User->>UI: Select Solution / Folder / WSP / DB Profile
    UI->>Scanner: Start Scan
    Scanner->>Analyzer: Dispatch files by type (C#, ASPX, JS, CSS, Config, SQL)
    Analyzer-->>Scanner: Findings, Metrics & Insights
    Scanner-->>UI: Scan Results & Score
    User->>UI: Export Report
    UI->>Report: Generate .xlsx / .pdf
    Report-->>User: Formatted Report with Remediation Details
```

---

## Solution Structure

```text
ScanSharp/
├── ScanSharp.sln
├── ScanSharp.Core/          # Core scanning, Roslyn/T-SQL analyzers, rules, services, reports
├── ScanSharp.UI/            # WPF desktop application (Views, ViewModels, Themes, Cytoscape HTML)
├── ScanSharp.Tests/         # xUnit automated test suite (353 tests)
├── resources/               # Rule definitions (rules.json, sql-rules.json, sp2016-se-rules.json)
├── docs/                    # Technical documentation (ARCHITECTURE, FEATURES, DEVELOPMENT)
└── installer/               # Installer packaging scripts
```

---

## Prerequisites & Technology Stack

- **OS**: Windows (WPF + .NET Framework 4.8)
- **Target Framework**: `.NET Framework 4.8` (`net48`), `x64`, `LangVersion 7.3`
- **SDK / Build**: .NET SDK / MSBuild with .NET Framework 4.8 targeting pack
- **Key Packages**:
  - `Microsoft.CodeAnalysis.CSharp` & `Workspaces.MSBuild` `3.11.0`
  - `Microsoft.SqlServer.TransactSql.ScriptDom` `180.37.3`
  - `EPPlus` `4.5.3.3` & `iTextSharp` `5.5.13.3`
  - `Newtonsoft.Json` `13.0.3`
  - `WixToolset.Dtf.Compression.Cab` `5.0.2`
  - `xunit` `2.4.2`

---

## Build & Execution

```powershell
# Clone repository
git clone https://github.com/AmitabhBaidehi/ScanSharp.git
cd ScanSharp

# Restore and build the full solution
dotnet build ScanSharp.sln

# Run the WPF desktop application
dotnet run --project ScanSharp.UI/ScanSharp.UI.csproj
```

---

## Testing

```powershell
# Run all automated tests
dotnet test ScanSharp.sln --no-build
```

Verified baseline: **353 passed, 0 failed, 0 skipped** (`ScanSharp.Tests.dll`, `net48`).

---

## Documentation

- [Architecture Overview](docs/ARCHITECTURE.md)
- [Features & Rule Categories](docs/FEATURES.md)
- [Development & Testing Guide](docs/DEVELOPMENT.md)
- [Changelog](CHANGELOG.md)

---

## Security & Privacy Considerations

- ScanSharp performs static analysis **locally** on your machine; source code is not uploaded to external services.
- Do not commit `.scansharp.cache`, database connection strings, or generated `.xlsx`/`.pdf` reports containing proprietary source snippets.

---

## Contributing

1. Create a feature branch from `master`.
2. Ensure `dotnet build ScanSharp.sln` succeeds with 0 errors.
3. Ensure `dotnet test ScanSharp.sln --no-build` passes all tests.
4. Submit a Pull Request with a clear summary of changes.

---

## Suggested GitHub Topics

`dotnet`, `csharp`, `wpf`, `roslyn`, `static-analysis`, `code-quality`, `sharepoint`, `sql-server`, `t-sql`, `scriptdom`, `epplus`, `itextsharp`, `security-analysis`

## License

> **License Pending:** No `LICENSE` file is currently present in this repository.
