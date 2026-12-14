# ScanSharp Architecture

## Solution Projects

| Project | Type | Target | Purpose |
| :--- | :--- | :--- | :--- |
| `ScanSharp.Core` | Class Library | `net48` (`x64`) | Scanners, Roslyn/T-SQL analyzers, rule engines, services, and Excel/PDF report builders |
| `ScanSharp.UI` | WPF Application | `net48` (`x64`) | Desktop UI (Views, ViewModels, Themes, Cytoscape.js/Dagre graph assets) |
| `ScanSharp.Tests` | xUnit Test Suite | `net48` (`x64`) | Automated unit and integration tests (353 tests) |

## Core Layers (`ScanSharp.Core`)

- **Scanner (`ScanSharp.Core/Scanner/`)**:
  - `SolutionScanner` / `ISolutionScanner`: Orchestrates solution and directory traversal.
  - `SPMigrationScanner` / `ISPMigrationScanner`: Dedicated SharePoint 2016 → Subscription Edition (SE) scanner.
  - `ScannerFactory`: Creates configured scanner instances.
- **Analyzer (`ScanSharp.Core/Analyzer/`)**:
  - `CSharpFileAnalyzer` & `RoslynReferenceProvider`: Roslyn (`Microsoft.CodeAnalysis.CSharp` 3.11.0) syntax/semantic analysis.
  - `AspxFileAnalyzer`, `JavaScriptFileAnalyzer`, `CssFileAnalyzer`, `ConfigFileAnalyzer`, `GenericTextFileAnalyzer`.
  - `LibraryDetector`: Detects third-party JavaScript vendor libraries.
  - `CodeContextClassifier`: Classifies code context for accurate rule evaluation.
- **Database (`ScanSharp.Core/Database/`)**:
  - `TSqlParserFactory`: T-SQL parsing via `Microsoft.SqlServer.TransactSql.ScriptDom` 180.37.3.
  - `SqlConnectionService`, `ConnectionProfileService`, `TableRelationshipService`.
- **Services (`ScanSharp.Core/Services/`)**:
  - `CodebaseInsightsService`, `DesignExtractorService`, `DuplicateCodeDetectorService`.
  - `SPMigrationRuleService`, `SPMigrationScoreEngine`, `WspCabExtractor`.
  - `CacheService`, `ScanCache`, `TutorialSettingsService`.
- **Report (`ScanSharp.Core/Report/`)**:
  - `ExcelReportGenerator`, `SPMigrationExcelReportBuilder`, `RuleInventoryExcelService` (EPPlus).
  - `PdfReportGenerator`, `SPMigrationPdfReportBuilder` (iTextSharp).
  - `FindingRemediationDetailer`, `SourceContextExtractor`.
