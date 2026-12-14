# ScanSharp Features & Rule Categories

## Static Code Analysis Rules (`ScanSharp.Core/Rules/` & `resources/rules.json`)

- **ASP.NET (`AspNet/`)**: WebForms & ASP.NET best practices.
- **Async (`Async/`)**: Async/await anti-patterns and blocking calls.
- **Code Quality (`CodeQuality/`)**: Maintainability and code smells.
- **Complexity (`Complexity/`)**: Cyclomatic complexity and nesting depth.
- **Configuration (`Config/`)**: `web.config` and `app.config` security/settings.
- **CSS (`Css/`)**: Stylesheet rules.
- **Dead Code (`DeadCode/`)**: Unused members and unreachable code.
- **Dispose (`Dispose/`)**: `IDisposable` and resource management.
- **Documentation (`Documentation/`)**: XML documentation coverage.
- **Exception Handling (`ExceptionHandling/`)**: Catch blocks and exception patterns.
- **JavaScript (`JavaScript/`)**: Client-side JS rules and third-party vendor library audits (`LibraryDetector`).
- **Naming (`Naming/`)**: .NET naming conventions.
- **Performance (`Performance/`)**: Allocation and execution hot-paths.
- **Security (`Security/`)**: Common security vulnerabilities.
- **SOLID (`Solid/`)**: Object-oriented design principles.
- **SharePoint (`SharePoint/` & `resources/sp2016-se-rules.json`)**: 50 rules for SharePoint 2016 → Subscription Edition (SE) migration readiness, including `.wsp` CAB extraction (`WspCabExtractor`).

## SQL Server & T-SQL Rules (`ScanSharp.Core/SqlRules/` & `resources/sql-rules.json`)

- T-SQL AST analysis using `Microsoft.SqlServer.TransactSql.ScriptDom`.
- Schema and table relationship discovery (`TableRelationshipService`).

## Reporting & Visualization

- **Excel Reports (`.xlsx`)**: Detailed findings, rule inventory, and SharePoint migration readiness workbooks.
- **PDF Reports (`.pdf`)**: Executive and technical summaries with source context and remediation guidance.
- **Dependency Graphs**: Cytoscape.js + Dagre assets in `ScanSharp.UI/Resources/html/`.
