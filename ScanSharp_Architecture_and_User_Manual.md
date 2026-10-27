# 🚀 ScanSharp: Architecture, Workflow & Complete User Manual (185 Enterprise Rules)
> **Comprehensive Enterprise Guide for Developers, Lead Architects, QA Engineers, and Security Auditors.**

---

## 📌 Executive Summary & Purpose

**ScanSharp** is an enterprise-grade, high-performance static code analysis, security auditing, Software Composition Analysis (SCA), and SQL database review platform built for **.NET Framework 4.8 / C#** and **SQL Server (T-SQL)** codebases.

Whether you are a **Developer** looking to catch security vulnerabilities before code review, an **Enterprise Architect** auditing legacy ASP.NET or SharePoint applications, a **Database Administrator (DBA)** reviewing stored procedures, or a **QA/Security Lead** tracking vulnerability metrics, ScanSharp provides an intuitive WPF interface backed by powerful AST parsing engines (**Microsoft Roslyn** & **Microsoft T-SQL ScriptDom**).

---

## 📐 Architecture & System Overview

ScanSharp uses a multi-layered, decoupled architecture designed for high throughput, thread safety, and offline independence.

```mermaid
graph TD
    UI["🖥️ ScanSharp.UI - WPF MVVM Desktop Interface"] --> Core["⚙️ ScanSharp.Core - Analysis & Rule Engine"]
    Core --> Roslyn["🌳 Microsoft Roslyn C# AST Parser"]
    Core --> ScriptDom["🛢️ Microsoft T-SQL ScriptDom Parser"]
    Core --> Rules["📜 185 Enterprise Rules JSON Repository"]
    Core --> Reports["📄 Report Generator Engine - EPPlus Excel & iTextSharp PDF"]
    UI --> AppData["📂 %AppData%/ScanSharp Profiles & Session Cache"]
```

### 1. **ScanSharp.UI (Presentation Layer)**
* **Framework**: WPF (Windows Presentation Foundation) with MVVM (Model-View-ViewModel) architecture.
* **Design Aesthetic**: Premium glassmorphism dark/light slate theme with animated progress rings, live notifications, hover tooltips, and interactive dialogs.

### 2. **ScanSharp.Core (Engine Layer)**
* **Roslyn C# AST Engine**: Analyzes C# source code (`.cs`), ASP.NET WebForms (`.aspx`), JavaScript (`.js`), CSS (`.css`), and Config files (`web.config`).
* **T-SQL ScriptDom Engine**: Parses SQL Stored Procedures, Views, Functions, and Triggers into strongly-typed Abstract Syntax Trees to catch SQL Injection, Non-Sargable WHERE clauses, Deprecated Data Types, and Missing Transactions.
* **Rule Engine**: Evaluates **185 active enterprise rules** against file tokens and syntax nodes with parallel task execution.

---

## 🔄 End-to-End System Workflow

```mermaid
sequenceDiagram
    autonumber
    actor User as 👤 User / QA / Dev
    participant UI as 🖥️ Main Window
    participant Modal as 📋 Pre-Scan Category Modal
    participant Scanner as ⚙️ SolutionScanner Engine
    participant Dash as 📊 Live Dashboard
    participant Report as 📥 Report Generator

    User->>UI: Select Folder / File or Connect Database
    User->>UI: Click "🚀 START SCAN"
    UI->>Modal: Open Category Selection & Mode Dialog
    User->>Modal: Select Categories (e.g. Security, Performance) & Hover for Tooltips
    User->>Modal: Click "CONFIRM & START SCAN"
    Modal->>Scanner: Trigger Async Scanning Process
    Scanner->>Scanner: Parse Code (Roslyn / ScriptDom) & Evaluate 185 Rules
    Scanner->>Dash: Stream Live Progress & Discovered Issues
    Scanner->>Dash: Calculate Dynamic Mode Quality Score (A+ to F)
    User->>Dash: Inspect Issues, View Code Snippets & AI Fix Recommendations
    User->>Dash: Click "Export PDF" or "Export Excel"
    Dash->>Report: Generate Comprehensive Professional Audit Report
```

---

## 🖥️ Screen-by-Screen User Manual

ScanSharp consists of 5 primary interactive windows:

### 1. **Main Window (Source Code & Solution Scan)**
* **Purpose**: Primary workspace to load C# solutions (`.sln`), project folders, or individual files for analysis.
* **Key Features**:
  * **File Selection Bar**: Browse or drag-and-drop code directories.
  * **Category Filter Grid**: Interactive checkboxes with rich hover tooltips listing contained rule IDs & titles.
  * **Pre-Scan Confirmation Modal**: Pops up when clicking **`START SCAN`** to confirm active scan categories and preview live mode rating rules (Security & Perf vs Coding Standards).

### 2. **Database Connection Window (SQL Review)**
* **Purpose**: Dedicated workspace to scan live SQL Server databases or `.sql` script files.
* **Key Features**:
  * **Windows & SQL Authentication**: Connect securely to local or remote SQL Server instances.
  * **Schema Inspector**: Fetches all Stored Procedures, Views, Functions, and Triggers automatically.
  * **SQL Category Selection**: Filter by `SQL Safety`, `Security`, `Performance`, and `Reliability`.

### 3. **Live Audit Dashboard Window**
* **Purpose**: Real-time results dashboard displaying overall quality rating score, issue breakdown, and detailed remediation guidance.
* **Key Features**:
  * **Dynamic Quality Grade Badge (A+ to F)**: Live rating score calculated based on active scan mode.
  * **Interactive Severity Filter Cards**: Filter by `Critical`, `High`, `Medium`, `Low`, and `Info`.
  * **Code Snippet Viewer**: Shows exact file line numbers, violating code context, and copy-paste ready fix code.
  * **One-Click Export**: Export directly to PDF or Excel.

### 4. **Rule Settings & Inventory Management Window**
* **Purpose**: Central command center to view, edit, enable/disable, import, or export all 185 rules.
* **Key Features**:
  * **🔍 Live Search Bar**: Real-time filtering by Rule ID (e.g., `CR104`), Keyword (`HttpClient`), or Category.
  * **Built-in Predefined Profiles Dropdown**: Switch between 7 predefined enterprise profiles in one click.
  * **Rule Definition Editor**: Edit Rule Type, Severity, Title, Description, and Fix Examples.
  * **📊 Excel Import/Export**: Export rules to Excel for offline QA review, update statuses, and re-import into ScanSharp seamlessly.

### 5. **Help & Documentation Window**
* **Purpose**: In-app knowledge base explaining scoring rules, OWASP security guidelines, and user FAQs.

---

## 📜 Complete Rule Inventory & Classification (185 Rules)

ScanSharp comes equipped with **185 pre-configured enterprise rules**:

### 🔹 Code Rules Breakdown (145 Rules: `CR001` - `CR148`)
| Category | Count | Key Focus Areas & Examples |
| :--- | :---: | :--- |
| **Security & SCA** | 30 | SQL Injection (`CR023`), Hardcoded Secrets (`CR025`), Weak Crypto (`CR098`), Insecure Deserialization (`CR099`), RCE ViewState (`CR100`), Path Traversal (`CR119`), CORS (`CR120`), JWT (`CR123`), Security Headers (`CR136`), Cookie Flags (`CR137`), TLS 1.2+ (`CR138`), NuGet SCA (`CR140`). |
| **Performance** | 28 | N+1 Queries (`CR030`), `HttpClient` Singleton (`CR103`), EF Core `.AsNoTracking()` (`CR104`), `.Any()` vs `.Count()` (`CR105`), `ReadOnlySpan` Slicing (`CR106`), `TryGetValue` (`CR109`). |
| **CodeQuality** | 26 | Exception handling (`CR069`, `CR070`), `var` usage (`CR065`), Object initializers (`CR066`), `WebClient`/`WebRequest` deprecation (`CR131`), Non-generic `ArrayList` (`CR132`), `nameof()` (`CR117`), Structured Logging (`CR147`), Nullable Context (`CR146`). |
| **Complexity** | 12 | Methods > 50 lines (`CR019`), Nesting > 4 levels (`CR021`), God Class > 20 methods (`CR074`), Large Parameter List > 5 (`CR075`), Nested Ternary (`CR115`). |
| **Naming** | 10 | camelCase variables (`CR014`), PascalCase methods (`CR015`), `UPPER_SNAKE` constants (`CR017`), `I` Interface prefix (`CR063`), `_camelCase` private fields (`CR061`). |
| **Reliability** | 11 | `async void` outside event handlers (`CR079`), Blocking `.Result` / `.Wait()` (`CR081`), Unhandled Task Exceptions (`CR124`), `Thread.Abort()` (`CR133`), `CancellationToken` propagation (`CR145`). |
| **AspNet & SharePoint**| 15 | Business logic in WebForms code-behind (`CR037`), `SPSite`/`SPWeb` disposal (`CR043`), CAML Injection (`CR101`), WCAG a11y Image alt text (`CR142`), Form label association (`CR143`), `html lang` (`CR144`). |
| **Config, JS & CSS** | 17 | Plaintext connection passwords (`CR057`), Debug mode enabled (`CR058`), EOL .NET 4.0-4.5 (`CR135`), Legacy jQuery < 3.5.0 XSS CVE (`CR126`), `eval()` code injection (`CR127`), Deprecated JS `document.write()` (`CR128`), Sensitive LocalStorage (`CR129`). |

### 🔹 SQL Rules Breakdown (40 Rules: `SR001` - `SR040`)
| Category | Count | Key Focus Areas & Examples |
| :--- | :---: | :--- |
| **Performance** | 16 | `SELECT *` (`SR001`), CURSOR loops (`SR003`), Scalar UDF in JOIN (`SR007`), Non-Sargable WHERE (`SR014`), Temp Table Primary Key (`SR018`), Multi-statement TVF penalty (`SR019`), String Truncation Hazard (`SR033`), Index Stats (`SR035`). |
| **Security** | 8 | Unparameterized Dynamic SQL (`SR004`), `EXECUTE AS OWNER` (`SR005`), Dangerous Extended Procs `xp_cmdshell` (`SR013`), Temp Table Permission checks (`SR030`), Hardcoded Script Passwords (`SR037`), `GRANT ALL` hazard (`SR040`). |
| **SQL Safety & Standards**| 10 | Schema prefix `dbo.` (`SR022`), Keywords UPPERCASE (`SR023`), Column alias `AS` (`SR024`), Avoid `sp_` prefix (`SR025`), `ISNULL` vs `COALESCE` (`SR027`), Deprecated `TEXT`/`NTEXT`/`IMAGE` types (`SR031`), Old-style `*=` outer joins (`SR032`). |
| **Reliability** | 6 | Missing TRY/CATCH (`SR002`), UPDATE/DELETE without WHERE (`SR010`), Missing Multi-table Transactions (`SR026`), `SET XACT_ABORT ON` (`SR034`), DDL Existence Guard (`SR039`). |

---

## 🧮 Dynamic Quality Scoring Rating System

ScanSharp evaluates application quality on a scale of **0.0% to 100.0%**, mapped to enterprise letter grades:

$$\text{Grade} = \begin{cases} 
\mathbf{A+} & \ge 95\% \\
\mathbf{A} & \ge 90\% \\
\mathbf{B} & \ge 80\% \\
\mathbf{C} & \ge 70\% \\
\mathbf{D} & \ge 60\% \\
\mathbf{F} & < 60\% 
\end{cases}$$

### ⚖️ Mode-Based Severity Weighting Matrix
ScanSharp dynamically adjusts penalty weights based on user-selected scan categories:

| Severity | Security & Performance Optimization Mode | Coding Standards & Clean Code Mode | Full Enterprise Comprehensive Mode |
| :--- | :---: | :---: | :---: |
| **Critical** | **5.0** penalty pts | 0.0 penalty pts | **5.0** penalty pts |
| **High** | **2.5** penalty pts | 0.0 penalty pts | **2.5** penalty pts |
| **Medium** | **0.0** (Excluded) | **1.0** penalty pt | **1.0** penalty pt |
| **Low** | **0.0** (Excluded) | **0.3** penalty pts | **0.3** penalty pts |

> 💡 **Why this matters**: During Security or Performance scans, low-impact style issues (like missing XML comments or variable camelCase naming) carry **0 penalty** so that your quality rating reflects real security risks without noise!

---

## ⚙️ Predefined Built-in Profiles System

ScanSharp provides **7 ready-to-use predefined enterprise profiles**:

1. 🛢️ **Database & SQL Review**: Enables all 40 SQL rules + C# SQL Injection rules.
2. 🏛️ **SharePoint Enterprise**: Focuses on SharePoint memory disposal, CAML security, WebForms code-behind logic, and WCAG a11y.
3. 🛡️ **Security & Vulnerability Audit**: Enables all OWASP Top 10 security, JS CVEs, Security Headers, Cookie Flags, TLS 1.2+, SCA, and config rules.
4. ⚡ **Performance & Memory Optimization**: Focuses on N+1 DB queries, `HttpClient` leaks, EF Core `.AsNoTracking()`, LINQ/Span optimizations, and memory allocations.
5. 🚀 **Code Optimization**: Focuses on EF Core `.AsNoTracking()`, Span slicing, `TryGetValue`, and Async yielding.
6. 🧹 **Coding Standards & Clean Code**: Enables Naming conventions, Complexity thresholds, CodeQuality, Deprecated APIs, and XML Docs rules.
7. 🌐 **Full Enterprise Audit**: Enables all 185 rules simultaneously.

Users can also customize rule statuses and click **`Save As...`** to create custom team profiles.

---

## 📊 Exporting & Reporting Capabilities

1. **📄 iTextSharp PDF Report**: Generates an executive summary complete with grade badge, pie chart breakdowns, severity metrics, and full violation listings with code snippets.
2. **📈 EPPlus Excel Workbook**: Creates a multi-sheet spreadsheet with styled headers, autofilters, issue counts per file/rule, and color-coded severities.
3. **🔄 Bidirectional Rule Inventory Sync**: Export all 185 rules to Excel, edit statuses or parameters in Excel, and click **`Import Excel`** in ScanSharp to update active rule configurations instantly!

---

## 🏁 Conclusion & Quick Start Commands

To launch ScanSharp or build from source:

```powershell
# Run Unit Tests (109 Tests)
dotnet test ScanSharp.sln

# Build Release Binaries
dotnet build ScanSharp.sln -c Release -p:Platform=x64

# Generate Setup Installer
& "C:\Users\abaid\AppData\Local\Programs\Inno Setup 6\ISCC.exe" installer\ScanSharp.iss
```

The compiled setup installer is located at **`dist/ScanSharp_Setup_x64.exe`**.
