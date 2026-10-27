# ScanSharp v2.1 Release Notes

**Release Date:** August 21, 2026  
**Product Version:** ScanSharp Enterprise v2.1.0  
**Target Platform:** .NET Framework 4.8 / x64 Architecture  
**Focus Area:** SharePoint 2016 to SharePoint Subscription Edition (SE) / Cloud Modernization & Enterprise Code Quality Audit

---

## 🌟 1. Executive Summary

ScanSharp v2.1 represents a major milestone upgrade, transforming the platform into a premier **SharePoint 2016 to SharePoint Subscription Edition (SE) Migration & Security Intelligence Engine**. 

This release introduces an 81-rule migration audit ruleset (including dedicated Business Connectivity Services / BDC modernization detection), deep Roslyn AST semantic analyzers, advanced CAML taint dataflow tracking, context-aware remediation text generation, an enterprise 9-sheet Excel workbook export engine, and a deadlock-free PDF report pipeline with real-time visual progress.

---

## 🚀 2. Major Features & Architecture Upgrades

### 🔍 2.1. Complete 81-Rule SharePoint Migration Engine
* **Expanded Migration Ruleset (`SPM001` - `SPM081`)**: Covers API deprecations, full-trust server-side code hazards, memory leaks, client-side modernization, workflow interop, branding, authentication, Business Connectivity Services (BCS/BDC), and security vulnerabilities.
* **Category Coverage**:
  1. **API Deprecation**: 2010 Workflow (`SPM001`), InfoPath (`SPM002`), Legacy SOAP (`SPM003`), Excel Services (`SPM004`), PerformancePoint (`SPM007`), Access Services (`SPM008`), Duet SAP (`SPM060`).
  2. **Security & Vulnerabilities**: RunWithElevatedPrivileges (`SPM010`), Direct SQL Content DB access (`SPM011`), CAML Injection (`SPM012`), Farm Credentials (`SPM013`), MachineKey ViewState (`SPM014`), Insecure Deserialization (`SPM069`), XXE injection (`SPM070`), Reflected XSS (`SPM071`).
  3. **Full-Trust & Memory Governance**: Unmanaged `SPSite`/`SPWeb` leaks (`SPM030`), Unindexed CAML queries (`SPM032`), Event Receivers (`SPM033`), WebPartPages (`SPM034`), `SPContext.Current.Web` disposal anti-patterns (`SPM035`), Undisposed CSOM `ClientContext` (`SPM072`), CSOM retry/throttling (`SPM074`).
  4. **Client-Side & Frontend Modernization**: Legacy jQuery 1.x/2.x (`SPM020`), Deprecated JSOM (`SPM021`), ActiveX controls (`SPM023`), Synchronous CSOM (`SPM025`), Vulnerable libraries (`SPM066`), FileSaver/JSZip/Table2Excel exports (`SPM076`), SumoSelect/jQuery UI plugins (`SPM077`), Moment.js (`SPM078`), Knockout.js (`SPM079`), Require.js/SPA loaders (`SPM080`).
  5. **Branding, Architecture & BCS**: MasterPage templates (`SPM031`), Core CSS (`SPM042`), Hardcoded `/_layouts/15/` paths (`SPM053`), AppFabric cache (`SPM051`), Custom Field Types (`SPM056`), `SPPersistedObject` (`SPM057`), Session State modules (`SPM063`), **Business Connectivity Services / BDC Model Modernization (`SPM081`)**.

---

### 💼 2.2. Business Connectivity Services (BCS) / BDC Integration (`SPM081`)
* **Dedicated BCS / BDC Migration Rule (`SPM081`)**:
  * Scans `.bdcm` BDC XML model files, `LobSystem`, `LobSystemInstance`, and `Entity` definitions.
  * Detects C# usages of `Microsoft.BusinessData.*`, `Microsoft.SharePoint.BusinessData.*`, and `SPBusinessDataField`.
  * Provides actionable remediation guidance to migrate legacy BDC External Content Types (ECTs) and External Lists to modern REST/OData endpoints, Azure API Management, or Power Platform Custom Connectors with Microsoft Graph integration.

---

### 🛡️ 2.3. CAML Taint Analysis & Dataflow Engine (SPM012)
* **Precise 4-Tier Dataflow Classification**:
  * **`UserControlled`**: Direct `Request.QueryString`, `Request.Form`, or UI input flowing into CAML queries -> Classified as **Severity: Critical**, **Confidence: Confirmed**.
  * **`DerivedFromUserInput`**: Method arguments, collection items, and local variables -> Classified as **Severity: High**, **Confidence: Potential**.
  * **`Sanitized`**: Strongly-typed numeric/integer/GUID parameters (`int`, `Guid`, `Type='Integer'`, `Convert.ToInt32`) or escaped strings via `SecurityElement.Escape()` -> Downgraded to **Severity: Low**, **Confidence: Low (Defense-in-Depth)**.
  * **`TrustedConstant`**: Pure XML literals without dynamic variable concatenation -> Suppressed / Safe.
* **Defense-in-Depth Alignment**: Sanitized findings now explicitly include a defense-in-depth note confirming that no active XML injection vulnerability is present, eliminating conflicting severity messaging.

---

### 📝 2.4. Finding-Specific Remediation & Contextual Extraction
* **100% Remediation Diversity**: Dynamic per-finding remediation text generation for `SPM076`, `SPM077`, `SPM053`, `SPM020`, `SPM021`, `SPM042`, `SPM078`, `SPM081`, referencing exact file names, detected library signatures, and line numbers instead of static group comments.
* **`SourceContextExtractor` In-Memory Caching**:
  * Added `ConcurrentDictionary<string, string[]> FileLinesCache` so each physical source file is read only once from disk.
  * Snippet extraction across 1,000+ findings now completes in under **750 ms**.
* **Complete Source Window in Detailed Findings**:
  * Added Column 19 (`SourceSnippet`) to Sheet 6 ("Detailed Findings") in the Excel workbook.
  * Populated with verbatim 11-line extracted context (5 lines before, target line with `>>>` marker, 5 lines after) with **100.00% fill rate**.

---

### 📊 2.5. Reporting Pipeline & Export Overhaul
* **9-Sheet Enterprise Excel Workbook (`SPMigrationExcelReportBuilder`)**:
  1. *Executive Summary*: Migration readiness grade (A-F), LOC, density per 1,000 LOC, effort estimates.
  2. *Priority Action Plan*: Risk-weighted remediation priority matrix.
  3. *Grouped Findings*: Aggregated issue clusters with root cause and remediation.
  4. *API Deprecations*: Modernization targets and NuGet/SPFx replacements.
  5. *Security Findings*: Taint-classified vulnerability audit.
  6. *Detailed Findings*: All occurrences with line numbers, code snippets, taint states, and specific remediations.
  7. *Category Breakdown*: Effort distribution across functional areas.
  8. *Rule Reference*: Complete 81-rule inventory and documentation links.
  9. *Project Inventory*: Scanned file types, LOC, and project composition.
* **PDF Export Engine & STA Deadlock Fix (`SPMigrationPdfReportBuilder`)**:
  * Fixed COM `ContextSwitchDeadlock` on WPF STA UI threads during long PDF rendering by offloading execution to background worker threads with message pumping.
  * Added modern progress dialog with animated circular spinner, percentage tracking, and engaging technology quotes.

---

## 🔧 3. Bug Fixes & Improvements

1. **SPM036 Client Runtime Regex Bug**:
   * Fixed regex pattern from `(?i)Microsoft\.SharePoint\.Client\.Runtime.*Version=15\.` to `(?i)Microsoft\.SharePoint\.Client\.Runtime.*Version=[\"']?15\.` to properly match quoted XML attributes in `App.config` and `.csproj` files.
2. **SPM012 Classifier Fallback**:
   * Fixed bug where dynamic variables with `"DynamicCamlConstruction"` subtype erroneously fell into `Unknown` instead of `DerivedFromUserInput`.
3. **`.bdcm` File Support in Discovery**:
   * Added `.bdcm` file extension mapping to `SolutionScanner` XML text analyzers so BDC models are scanned automatically.
4. **Standalone JS File Scanning**:
   * Verified that `SolutionScanner` and `JavaScriptFileAnalyzer` scan pure standalone `.js` utility files without skipping.
5. **File Locking & Clean Builds**:
   * Cleaned build outputs and resolved file access locks on `ScanSharp.Core.dll`.

---

## 📈 4. Real Benchmark & Validation Metrics (SafetyBoard2016)

* **Codebase Profile**: 470 files, 36,464 LOC.
* **Total Wall-Clock Scan Time**: **11.42 seconds** (Discovery: 0.1s, Scan & Rule Engine: 6.49s, Snippet Extraction: 0.72s, Excel Generation: 2.68s).
* **Detailed Findings Fill Rate**: **976 / 976 rows (100.00%)** with verbatim source context.
* **Remediation Uniqueness**:
  * `SPM076`: 90 / 90 unique (100.0%)
  * `SPM077`: 27 / 27 unique (100.0%)
  * `SPM053`: 221 / 221 unique (100.0%)
  * `SPM030`: 77 / 77 unique (100.0%)
  * `SPM032`: 174 / 174 unique (100.0%)
  * `SPM010`: 144 / 144 unique (100.0%)
  * `SPM012`: 145 / 152 unique (95.4%)
* **Automated Unit Tests**: **17 / 17 Phase 3.1 Tests Passed**, **349+ Total Suite Tests Passed**.

---

## 👥 Contributors & Verification
* **Engineering Team**: ScanSharp Core & Migration Tooling
* **Validation Suite**: `ScanSharp.Tests` x64 (.NET Framework 4.8)
