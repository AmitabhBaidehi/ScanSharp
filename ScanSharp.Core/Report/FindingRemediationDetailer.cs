using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Generates deep, finding-specific technical remediation guidance, extracts CAML filter fields / row limits,
    /// analyzes disposal ownership models, evaluates session state topologies, and generates developer verification checklists.
    /// Phase 3.1: Taint-based CAML branching (R5), field-specific query remediation (R6),
    /// ownership/disposal-aware memory remediation (R7), context-specific elevation remediation (R8).
    /// </summary>
    public static class FindingRemediationDetailer
    {
        private static readonly Regex RegexFieldRef = new Regex(@"<FieldRef\s+Name=['""]([^'""]+)['""]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexRowLimit = new Regex(@"<RowLimit[^>]*>(\d+)</RowLimit>|\.RowLimit\s*=\s*(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexViewFields = new Regex(@"<ViewFields[^>]*>|\.ViewFields\s*=", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexOrderBy = new Regex(@"<OrderBy[^>]*>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexUsingBlock = new Regex(@"using\s*\(\s*(SPSite|SPWeb)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexDisposeCall = new Regex(@"\.(Dispose|Close)\s*\(", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexTryFinally = new Regex(@"(try\s*\{|finally\s*\{)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexUserInput = new Regex(@"(Request(\.|\s*\[)|QueryString|Form\s*\[|Params\s*\[|\.Text\b|\.SelectedValue\b|\.SelectedItem|\.Value\b|TextBox|DropDownList|HiddenField|HttpContext\.Current\.Request|GetParameter\()", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexSanitization = new Regex(@"(SecurityElement\.Escape|HtmlEncode|UrlEncode|XmlConvert\.Encode|SPEncode|int\.Parse|int\.TryParse|Convert\.ToInt|Guid\.Parse|Guid\.TryParse|double\.Parse|long\.Parse|\(int\)|\(Guid\)|Type=['""]Integer['""]|Type=['""]Counter['""]|\bint\s+[a-zA-Z0-9_]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex RegexDynamicVar = new Regex(@"(\+\s*[a-zA-Z_@][a-zA-Z0-9_]*|[a-zA-Z_@][a-zA-Z0-9_]*\s*\+|string\.Format|\$""|StringBuilder|\bConvert\.ToString|\.ToString\(\))", RegexOptions.Compiled);

        /// <summary>
        /// Phase 3.1 R6: Analyzes a CAML query code snippet and extracts filter fields, row limits, OrderBy, and view field status.
        /// Remediation names actual filter fields, file name, and line.
        /// </summary>
        public static (string FilterFields, string RowLimit, string ViewFields, string OrderBy, string SpecificRemediation) AnalyzeCamlQuery(
            string snippet, string evidence, string sourceWindow = null, string fileName = null, int lineNumber = 0)
        {
            string text = $"{(snippet ?? "")} {(evidence ?? "")} {(sourceWindow ?? "")}";
            string fileTag = !string.IsNullOrEmpty(fileName) ? $" in '{fileName}'" : "";
            string lineTag = lineNumber > 0 ? $" at Line {lineNumber}" : "";

            var fieldMatches = RegexFieldRef.Matches(text);
            var fields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in fieldMatches)
            {
                if (m.Groups[1].Success) fields.Add(m.Groups[1].Value);
            }

            string filterFields = fields.Count > 0 ? string.Join(", ", fields) : "None detected (or dynamic expression)";

            var rowLimitMatch = RegexRowLimit.Match(text);
            string rowLimit = rowLimitMatch.Success ? (rowLimitMatch.Groups[1].Success ? rowLimitMatch.Groups[1].Value : rowLimitMatch.Groups[2].Value) : "Not detected (Unbounded)";

            bool hasViewFields = RegexViewFields.IsMatch(text);
            string viewFields = hasViewFields ? "Specified (Scoped)" : "Not detected (All fields)";

            bool hasOrderBy = RegexOrderBy.IsMatch(text);
            string orderBy = hasOrderBy ? "Specified" : "Not detected";

            string remediation;
            if (fields.Count > 0)
            {
                var fieldList = new List<string>(fields);
                var fieldVerifications = new List<string>();
                foreach (var f in fieldList)
                {
                    fieldVerifications.Add($"Verify '{f}' is indexed in the target list");
                }
                string fieldAdvice = string.Join("; ", fieldVerifications);
                remediation = $"Query{fileTag}{lineTag} uses filter field(s) [{filterFields}]. {fieldAdvice}. Index status: Unknown — target SharePoint farm verification required.";

                if (rowLimit == "Not detected (Unbounded)")
                {
                    remediation += " Add explicit RowLimit (e.g. query.RowLimit = 500) to prevent unbounded result sets.";
                }
                if (!hasViewFields)
                {
                    remediation += " Add ViewFields to restrict retrieved columns and reduce query cost.";
                }
            }
            else
            {
                remediation = $"Query{fileTag}{lineTag}: No selective filter fields were identified statically. Ensure target list query specifies indexed column filters. Index status: Unknown — target SharePoint farm verification required. Add explicit RowLimit and ViewFields before executing in SharePoint Subscription Edition.";
            }

            return (filterFields, rowLimit, viewFields, orderBy, remediation);
        }

        /// <summary>
        /// Phase 3.1 R5: Analyzes SPM012 CAML injection / dynamic query location with full taint state branching.
        /// Taint states: TrustedConstant | UserControlled | Sanitized | DerivedFromUserInput | Unknown.
        /// </summary>
        public static (string Source, string Taint, string Sink, string SpecificRemediation) AnalyzeCamlTaint(
            string snippet, string subtype, string evidence, string sourceWindow = null, string scopeContext = null, int lineNumber = 0)
        {
            string directLine = snippet ?? "";
            string directContext = $"{directLine} {(evidence ?? "")}";
            string combined = $"{directContext} {(sourceWindow ?? "")} {(scopeContext ?? "")}";
            string sink = combined.IndexOf("ViewXml", StringComparison.OrdinalIgnoreCase) >= 0 ? "CamlQuery.ViewXml" : "SPQuery.Query";
            string lineTag = lineNumber > 0 ? $" at Line {lineNumber}" : "";

            bool isExplicitConstant = subtype == "TrustedConstantCaml" ||
                (directContext.IndexOf("const ", StringComparison.OrdinalIgnoreCase) >= 0 && directContext.IndexOf("string.Format", StringComparison.OrdinalIgnoreCase) < 0) ||
                (!RegexDynamicVar.IsMatch(directLine) && !ContainsDynamicExpression(directLine) && directLine.IndexOf("\"", StringComparison.Ordinal) >= 0);

            bool isExplicitSanitized = subtype == "SanitizedCamlInput" || RegexSanitization.IsMatch(directContext) ||
                (RegexSanitization.IsMatch(combined) && (directLine.IndexOf("safe", StringComparison.OrdinalIgnoreCase) >= 0 || directLine.IndexOf("clean", StringComparison.OrdinalIgnoreCase) >= 0 || directLine.IndexOf("encoded", StringComparison.OrdinalIgnoreCase) >= 0 || directContext.IndexOf("escaped", StringComparison.OrdinalIgnoreCase) >= 0));

            bool isExplicitUser = subtype == "UserControlledCamlTaint" || RegexUserInput.IsMatch(directContext) ||
                (RegexUserInput.IsMatch(combined) && (directLine.IndexOf("userInput", StringComparison.OrdinalIgnoreCase) >= 0 || directLine.IndexOf("query", StringComparison.OrdinalIgnoreCase) >= 0 || directLine.IndexOf("search", StringComparison.OrdinalIgnoreCase) >= 0 || directContext.IndexOf("userInput", StringComparison.OrdinalIgnoreCase) >= 0));

            bool hasDynamicVar = RegexDynamicVar.IsMatch(directLine) || ContainsDynamicExpression(directLine) || subtype == "DerivedInputCamlTaint";

            // 1. UserControlled (Direct user input flowing into query)
            if (isExplicitUser)
            {
                return ("HTTP Request / UI Control Input (Request.QueryString / TextBox.Text)", "UserControlled", sink,
                    $"Confirmed CAML injection hazard{lineTag}: Attacker-controlled input flows into CAML query markup. Validate input format strictly against allowlist/regex and encode XML special characters using 'System.Security.SecurityElement.Escape(input)' or refactor to strongly typed CamlBuilder.");
            }

            // 2. Sanitized / Type-Safe
            if (isExplicitSanitized)
            {
                return ("Sanitized / Type-Safe Input", "Sanitized", sink,
                    $"[Defense-in-Depth Review] Sanitized/type-safe parameter detected{lineTag}: Input is strongly typed (numeric integer/Guid) or escaped via SecurityElement.Escape() prior to CAML concatenation. No active XML injection vulnerability is present; maintain input typing or adopt CamlBuilder for long-term maintainability.");
            }

            // 3. TrustedConstant (Pure string literal without variable concatenation)
            if (isExplicitConstant && !hasDynamicVar)
            {
                return ("Constant String Literal (No dynamic concatenation)", "TrustedConstant", sink,
                    $"Constant CAML query{lineTag}: Query is constructed from static string literals without dynamic variable interpolation. No runtime injection risk detected; consider refactoring to CamlBuilder for maintainability.");
            }

            // 4. DerivedFromUserInput (Dynamic method parameter, loop variable, or local variable)
            if (hasDynamicVar || RegexDynamicVar.IsMatch(combined) || subtype == "DerivedInputCamlTaint")
            {
                return ("Method Parameter / Transformed Variable", "DerivedFromUserInput", sink,
                    $"Dynamic CAML construction with method parameter/variable{lineTag}. Input is derived from an external method argument or local variable. Ensure variable is validated/typed (e.g. int.TryParse) and encoded with 'SecurityElement.Escape()' for text strings.");
            }

            // 5. Unknown (Unresolved static data flow)
            return ("Dynamic Expression (Unresolved Data Flow)", "Unknown", sink,
                $"Dynamic CAML construction detected{lineTag}. Dynamic CAML construction detected with variable interpolation, but attacker-controlled input was not established by static analysis. Verify variable origin manually and consider using CamlBuilder or SecurityElement.Escape() for safe XML formatting.");
        }

        private static bool ContainsDynamicExpression(string text)
        {
            return text.IndexOf("string.Format", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("$\"", StringComparison.Ordinal) >= 0 ||
                   text.IndexOf("StringBuilder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (text.IndexOf("\" +", StringComparison.Ordinal) >= 0 || text.IndexOf("+ \"", StringComparison.Ordinal) >= 0);
        }

        /// <summary>
        /// Phase 3.1 R7: Analyzes SPM030 disposal pattern with full ownership and disposal status detection.
        /// Returns ObjectType, CreationLine, Ownership, DisposalStatus, and context-specific remediation.
        /// </summary>
        public static (string ObjectType, string CreationLine, string Ownership, string DisposalStatus, string SpecificRemediation, bool ShowBeforeAfter) AnalyzeDisposal(
            string snippet, string subtype, string fileName = null, int lineNumber = 0, string detectedExpr = null)
        {
            string text = snippet ?? "";
            string objType = text.IndexOf("SPWeb", StringComparison.OrdinalIgnoreCase) >= 0 ? "SPWeb" : "SPSite";
            string creation = text.IndexOf("OpenWeb", StringComparison.OrdinalIgnoreCase) >= 0 ? "site.OpenWeb()" : (!string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : "new SPSite(...)");
            string fileTag = !string.IsNullOrEmpty(fileName) ? $" in '{fileName}'" : "";
            string lineTag = lineNumber > 0 ? $" at Line {lineNumber}" : "";

            // Detect disposal status from snippet
            string disposalStatus;
            if (RegexUsingBlock.IsMatch(text))
                disposalStatus = "Using";
            else if (RegexDisposeCall.IsMatch(text))
                disposalStatus = "Dispose";
            else if (RegexTryFinally.IsMatch(text))
                disposalStatus = "Try-Finally";
            else
                disposalStatus = "Not detected";

            if (subtype == "FactoryReturnReview")
            {
                return (objType, creation, "Factory", "Caller responsibility", 
                    $"The SharePoint '{objType}' object created via '{creation}'{fileTag}{lineTag} is returned to the caller. Ownership transfers to caller — caller must wrap returned instance in 'using' or invoke .Dispose().",
                    false);
            }

            if (subtype == "FieldLifetimeReview")
            {
                return (objType, creation, "Field", "Class-level cleanup required",
                    $"The SharePoint '{objType}' object created via '{creation}'{fileTag}{lineTag} is stored in a class field. Containing class must implement IDisposable and dispose in Dispose(bool disposing).",
                    false);
            }

            // Local scope — using pattern IS the correct fix
            return (objType, creation, "Local", disposalStatus,
                $"'{objType}' instantiated via '{creation}'{fileTag}{lineTag} in local scope without deterministic disposal (status: {disposalStatus}). Wrap in 'using ({objType} instance = {creation})' block to guarantee deterministic memory release in w3wp.exe.",
                disposalStatus == "Not detected");
        }

        /// <summary>
        /// Phase 3.1 R8: Analyzes SPM010 elevation context with actual operation extraction.
        /// </summary>
        public static (string ElevatedDelegate, string AmbientContext, string NewSiteCreated, string ElevatedOperation, string SpecificRemediation) AnalyzeElevation(
            string snippet, string subtype, string fileName = null, int lineNumber = 0)
        {
            string text = snippet ?? "";
            string operation = ExtractElevatedOperation(text);
            string fileTag = !string.IsNullOrEmpty(fileName) ? $" in '{fileName}'" : "";
            string lineTag = lineNumber > 0 ? $" at Line {lineNumber}" : "";

            bool isAmbientLeak = subtype == "AmbientContextLeak" || text.IndexOf("SPContext.Current", StringComparison.OrdinalIgnoreCase) >= 0;
            bool hasNewSite = text.IndexOf("new SPSite", StringComparison.OrdinalIgnoreCase) >= 0;
            bool hasUserInput = text.IndexOf("Request.", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                text.IndexOf("Request[", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isAmbientLeak)
            {
                string remediation = $"CRITICAL{fileTag}{lineTag}: SPContext.Current is accessed directly inside RunWithElevatedPrivileges delegate. The ambient context still runs under the original user identity — elevation has NO effect. Construct a new elevated SPSite instance: 'using (SPSite site = new SPSite(SPContext.Current.Site.ID)) {{ ... }}'.";
                if (!string.IsNullOrEmpty(operation))
                {
                    remediation += $" The elevated block performs: {operation} — verify this operation requires system-level access.";
                }
                return ("SPSecurity.RunWithElevatedPrivileges", "SPContext.Current accessed directly inside delegate", "No (Ambient context reused)", operation, remediation);
            }

            if (subtype == "UntrustedInputInElevation" || hasUserInput)
            {
                string remediation = $"SECURITY RISK{fileTag}{lineTag}: User-controlled input (Request parameters) is used inside an elevated privilege block. Validate and sanitize ALL input before use in elevated context. Verify authorization prior to elevation (DoesUserHavePermissions).";
                if (!string.IsNullOrEmpty(operation))
                {
                    remediation += $" The elevated block performs: {operation}.";
                }
                return ("SPSecurity.RunWithElevatedPrivileges", "User input present in elevated context", hasNewSite ? "Yes" : "Not detected", operation, remediation);
            }

            if (hasNewSite)
            {
                string remediation = $"Elevated privilege block{fileTag}{lineTag} constructs a new SPSite instance (correct pattern). Review authorization checks: Ensure user permissions are validated prior to elevation (DoesUserHavePermissions). Limit elevated actions strictly to administrative operations.";
                if (!string.IsNullOrEmpty(operation))
                {
                    remediation += $" The elevated block performs: {operation} — confirm this requires system credentials.";
                }
                return ("SPSecurity.RunWithElevatedPrivileges", "None (New elevated instance constructed)", "Yes (Elevated SPSite created)", operation, remediation);
            }

            // Generic elevation review
            string genericRemediation = $"Review authorization checks{fileTag}{lineTag}: Ensure user permissions are validated prior to elevation (DoesUserHavePermissions). Limit elevated actions strictly to administrative operations.";
            if (!string.IsNullOrEmpty(operation))
            {
                genericRemediation += $" The elevated block performs: {operation}.";
            }
            return ("SPSecurity.RunWithElevatedPrivileges", "Review required", "Not detected", operation, genericRemediation);
        }

        private static string ExtractElevatedOperation(string text)
        {
            var operations = new List<string>();
            if (text.IndexOf(".Update(", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("List/Item Update");
            if (text.IndexOf(".Add(", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("Item/List Add");
            if (text.IndexOf(".Delete(", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("Delete Operation");
            if (text.IndexOf("GetItems", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("List Query (GetItems)");
            if (text.IndexOf("SPQuery", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("CAML Query");
            if (text.IndexOf(".Properties[", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("Property Bag Access");
            if (text.IndexOf("SPRoleAssignment", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("Permission Assignment");
            if (text.IndexOf("BreakRoleInheritance", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("Permission Inheritance Break");
            if (text.IndexOf("SPFile", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("File Operation");
            if (text.IndexOf("SPFolder", StringComparison.OrdinalIgnoreCase) >= 0) operations.Add("Folder Operation");

            return operations.Count > 0 ? string.Join(", ", operations) : null;
        }

        /// <summary>
        /// Analyzes SPM063 session state context and provides environment-aware recommendation.
        /// </summary>
        public static string AnalyzeSessionState(string snippet, string fileName = null, int lineNumber = 0)
        {
            string fileTag = !string.IsNullOrEmpty(fileName) ? $" in '{fileName}'" : "";
            string lineTag = lineNumber > 0 ? $" at Line {lineNumber}" : "";
            return $"ASP.NET in-proc Session State (HttpContext.Current.Session) detected{fileTag}{lineTag}. Review whether the target SharePoint SE farm uses a single server, sticky sessions via ARR/NLB, or a multi-server farm without session affinity. If sticky sessions are configured, in-proc session may function without architectural changes; otherwise, evaluate migrating session state to ASP.NET State Server, SQL Server Session State, or stateless bearer tokens before adopting distributed cache.";
        }

        public static string GenerateSpm076Remediation(string detectedExpr, string fileName, int line, string subtype)
        {
            string libName = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : (!string.IsNullOrWhiteSpace(subtype) ? subtype : "legacy export utility");
            if (libName.IndexOf("fileSaver", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("FileSaver", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Replace legacy '{libName}' with modern ES6 'file-saver' npm package or native browser 'URL.createObjectURL(new Blob(...))' export pattern.";
            }
            if (libName.IndexOf("jszip", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("JSZip", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Upgrade legacy '{libName}' to JSZip v3.10+ (Promise-based API) to ensure modern browser compatibility in SharePoint SE.";
            }
            if (libName.IndexOf("table2excel", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("Table2Excel", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Replace obsolete '{libName}' plugin with standard SheetJS ('xlsx') library or modern OpenXML server-side export for reliable Excel generation in SharePoint SE.";
            }
            if (libName.IndexOf("wordexport", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("WordExport", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Replace legacy '{libName}' script with server-side OpenXML SDK document generation or modern client-side docx generator.";
            }
            return $"Modernize '{fileName}' at Line {line}: Replace legacy client-side export utility '{libName}' with supported modern JavaScript/TypeScript module in SharePoint SE.";
        }

        public static string GenerateSpm077Remediation(string detectedExpr, string fileName, int line, string subtype)
        {
            string plugin = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : (!string.IsNullOrWhiteSpace(subtype) ? subtype : "jQuery plugin");
            if (plugin.IndexOf("sumoselect", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("SumoSelect", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Replace legacy '{plugin}' with modern accessible multi-select component (e.g. Choices.js, Tom Select, or Fluent UI React Dropdown) for SharePoint SE.";
            }
            if (plugin.IndexOf("jquery-ui", StringComparison.OrdinalIgnoreCase) >= 0 || plugin.IndexOf("jqueryui", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("JQueryUI", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Replace legacy '{plugin}' with native HTML5 dialogs, CSS-grid layouts, or modern Fluent UI controls to ensure full responsiveness in SharePoint SE.";
            }
            if (plugin.IndexOf("alphanum", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("Alphanum", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Replace legacy '{plugin}' with native HTML5 pattern validation (regex / inputMode) or modern input mask library in '{fileName}'.";
            }
            if (plugin.IndexOf("validate", StringComparison.OrdinalIgnoreCase) >= 0 || (subtype ?? "").Equals("JQueryValidation", StringComparison.OrdinalIgnoreCase))
            {
                return $"Modernize '{fileName}' at Line {line}: Upgrade '{plugin}' to modern validation library or ASP.NET Unobtrusive Validation compatible with jQuery 3.x+ in '{fileName}'.";
            }
            return $"Modernize '{fileName}' at Line {line}: Replace legacy UI plugin '{plugin}' with supported modern web component in SharePoint SE.";
        }

        public static string GenerateSpm053Remediation(string detectedExpr, string fileName, int line)
        {
            string targetPath = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : "/_layouts/15/";
            return $"Replace hardcoded path '{targetPath}' in '{fileName}' at Line {line} with dynamic SPUrl token (e.g. '<% $SPUrl:~sitecollection{targetPath} %>' in ASPX) or 'SPUtility.GetServerRelativeUrlFromUrl()' in C# to guarantee Managed Path and Web Application portability in SharePoint SE.";
        }

        public static string GenerateSpm020Remediation(string detectedExpr, string fileName, int line)
        {
            string jqVer = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : "legacy jQuery";
            return $"Upgrade '{jqVer}' in '{fileName}' at Line {line} to jQuery 3.x+ and audit dependent UI plugins for removed 1.x APIs (e.g. .live(), .bind(), .delegate()).";
        }

        public static string GenerateSpm021Remediation(string detectedExpr, string fileName, int line)
        {
            string cssClass = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : "legacy SharePoint 2016 CSS class / layout";
            return $"Modernize '{cssClass}' in '{fileName}' at Line {line}: Replace legacy master-page table classes with modern responsive CSS flexbox/grid layout compatible with SharePoint SE modern UI.";
        }

        public static string GenerateSpm042Remediation(string detectedExpr, string fileName, int line)
        {
            string configTarget = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : "SPWebConfigModification entry";
            return $"Audit '{configTarget}' in '{fileName}' at Line {line}: Verify web.config modifications target supported .NET 4.8 runtime bindings and clean up obsolete SharePoint 2016 assembly redirects.";
        }

        public static string GenerateSpm078Remediation(string detectedExpr, string fileName, int line)
        {
            string apiName = !string.IsNullOrWhiteSpace(detectedExpr) ? detectedExpr : "unmanaged JavaScript API / global variable";
            return $"Refactor '{apiName}' in '{fileName}' at Line {line}: Replace undocumented legacy JSOM/DOM references with official SharePoint JavaScript Client Object Model or modern REST / Microsoft Graph endpoints.";
        }

        /// <summary>
        /// Phase 3.1 R9: Subgroups SPM076 client export libraries by technology.
        /// SPM076 subgroups: JSZip, FileSaver, ExcellentExport, Table2Excel, DataTablesExport.
        /// </summary>
        public static string ClassifySubgroup(string ruleId, string subtype, string snippet)
        {
            if (ruleId.Equals("SPM076", StringComparison.OrdinalIgnoreCase))
            {
                string s = (snippet ?? "").ToLowerInvariant();
                if (s.Contains("table2excel")) return "Table2Excel";
                if (s.Contains("jszip")) return "JSZip";
                if (s.Contains("filesaver")) return "FileSaver";
                if (s.Contains("excellentexport")) return "ExcellentExport";
                if (s.Contains("buttons.html5") || s.Contains("datatables.buttons") || s.Contains("datatables.net")) return "DataTablesExport";
                return "ExportJS";
            }

            if (ruleId.Equals("SPM077", StringComparison.OrdinalIgnoreCase))
            {
                string s = (snippet ?? "").ToLowerInvariant();
                if (s.Contains("jquery-ui") || s.Contains("jqueryui")) return "JQueryUI";
                if (s.Contains("sumoselect")) return "SumoSelect";
                if (s.Contains("alphanum")) return "Alphanum";
                if (s.Contains("wordexport")) return "WordExport";
                if (s.Contains("validate") || s.Contains("validation")) return "JQueryValidation";
                if (s.Contains("sp.helper")) return "SPHelper";
                return "JQueryPlugins";
            }

            return subtype;
        }

        /// <summary>
        /// Phase 3.1 R11: Returns actionable, finding-specific developer verification checklists per rule group.
        /// </summary>
        public static List<string> GetVerificationChecklist(string ruleId, string subtype)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM010":
                    return new List<string>
                    {
                        "1. Verify that user authorization checks (e.g. DoesUserHavePermissions) occur prior to elevation.",
                        "2. Confirm delegate creates a new SPSite using the site GUID rather than referencing ambient SPContext.Current.",
                        "3. Validate that elevated SPSite and SPWeb instances are properly disposed within using statements.",
                        "4. Test execution under non-privileged test account and confirm expected security boundaries hold.",
                        "5. Review audit logs to verify elevated operations execute with correct system credentials."
                    };
                case "SPM012":
                    return new List<string>
                    {
                        "1. Identify all dynamic inputs contributing to CAML query construction.",
                        "2. Test with XML special characters (&, <, >, ', \") and confirm no XML parsing errors or query corruption.",
                        "3. Test with malicious input (e.g. CAML injection payloads) and confirm query behavior is unchanged.",
                        "4. Verify no raw user input (Request.QueryString/Form) reaches CAML without SecurityElement.Escape().",
                        "5. Execute query against test list to confirm expected items are retrieved securely."
                    };
                case "SPM030":
                    return new List<string>
                    {
                        "1. Verify all locally owned SPSite/SPWeb instances have deterministic disposal via 'using' blocks.",
                        "2. Verify factory methods transferring ownership document caller disposal obligations.",
                        "3. Confirm classes storing SPSite/SPWeb in fields implement IDisposable with proper Dispose(bool) pattern.",
                        "4. Exercise the affected method repeatedly (1,000+ iterations) under load testing.",
                        "5. Monitor w3wp.exe Private Bytes in Performance Monitor — confirm memory is reclaimed between iterations."
                    };
                case "SPM032":
                    return new List<string>
                    {
                        "1. Identify the target SharePoint list in the staging/production farm.",
                        "2. Check the current item count using PowerShell: (Get-SPList).ItemCount.",
                        "3. Confirm that all fields used in <Where> clauses are configured as Indexed Columns in list settings.",
                        "4. Test query execution against a list with > 5,000 items and verify no SPQueryThrottledException occurs.",
                        "5. Confirm RowLimit is explicitly set and ViewFields restricts retrieved columns."
                    };
                case "SPM063":
                    return new List<string>
                    {
                        "1. Audit all references to HttpContext.Current.Session across the codebase.",
                        "2. Review target farm infrastructure (single-server vs ARR/NLB load-balanced cluster).",
                        "3. If multi-server farm is used, determine if sticky sessions (session affinity) are enabled at load balancer.",
                        "4. If stateless migration is preferred, refactor session state to distributed cache, SQL session state, or JWT claims.",
                        "5. Test authentication and session timeout across server failover scenarios."
                    };
                case "SPM020":
                    return new List<string>
                    {
                        "1. Identify all pages and WebParts consuming this jQuery version.",
                        "2. Identify dependent plugins (e.g. jQuery UI, jQuery Validate, DataTables) and their version requirements.",
                        "3. Upgrade to jQuery 3.x+ in an isolated test environment.",
                        "4. Exercise all affected interactive UI components (dialogs, grids, date pickers).",
                        "5. Open browser Developer Tools Console and verify zero JavaScript errors or deprecated API warnings."
                    };
                case "SPM075":
                case "SPM076":
                case "SPM077":
                case "SPM078":
                    return new List<string>
                    {
                        "1. Identify all pages and custom WebParts consuming this client-side library.",
                        "2. Create an isolated Git feature branch for client-side script modernization.",
                        "3. Upgrade library to supported version (or replace with modern SPFx / vanilla TypeScript).",
                        "4. Test all interactive UI components (dialogs, grids, date pickers, exports) across modern browsers.",
                        "5. Open browser Developer Tools Console and verify zero JavaScript errors or deprecated API warnings."
                    };
                case "SPM070":
                    return new List<string>
                    {
                        "1. Inspect all XmlDocument instantiation and Load() call sites.",
                        "2. Explicitly set 'doc.XmlResolver = null;' prior to calling Load() or LoadXml().",
                        "3. Alternatively migrate to XmlReader with 'DtdProcessing.Prohibit' and secure XmlReaderSettings.",
                        "4. Submit test XML payloads containing external DTD entity declarations.",
                        "5. Verify parser securely rejects external entities without reading host filesystem."
                    };
                case "SPM018":
                    return new List<string>
                    {
                        "1. Open all Visual Studio project (.csproj) files in the solution.",
                        "2. Update <TargetFrameworkVersion> to v4.8 in all build configurations.",
                        "3. Update SharePoint assembly references to point to SharePoint Subscription Edition (v16.0.0.0+).",
                        "4. Rebuild full solution in Visual Studio 2022 to confirm zero compilation errors.",
                        "5. Execute automated unit test suite against .NET 4.8 runtime."
                    };
                case "SPM081":
                    return new List<string>
                    {
                        "1. Identify all .bdcm model files, External Content Types (ECTs), and LobSystem definitions.",
                        "2. Catalog backend LOB systems (SQL Server, SAP, WCF/OData services) connected via BDC.",
                        "3. Design modern REST/OData API endpoints or Azure Integration Services connectors.",
                        "4. Replace BDC External Lists with SPFx web parts consuming REST APIs or Power Apps.",
                        "5. Decommission legacy BDC Service Application instances and verify data access parity."
                    };
                default:
                    return new List<string>
                    {
                        "1. Review affected source code files and verify against SharePoint SE compatibility guidance.",
                        "2. Apply recommended remediation pattern in isolated development environment.",
                        "3. Compile project against .NET 4.8 and SharePoint SE reference assemblies.",
                        "4. Execute automated unit and integration tests.",
                        "5. Deploy WSP package to staging SharePoint SE farm and perform functional acceptance testing."
                    };
            }
        }

        /// <summary>
        /// Generates finding-specific remediation for SPM081 Business Connectivity Services / BDC model references.
        /// </summary>
        public static string GenerateSpm081Remediation(string detectedExpr, string fileName, int lineNumber)
        {
            string cleanFile = System.IO.Path.GetFileName(fileName ?? "source file");
            string lineTag = lineNumber > 0 ? $" at Line {lineNumber}" : "";
            string bdcTarget = !string.IsNullOrWhiteSpace(detectedExpr) ? $"'{detectedExpr}'" : "BDC / BCS External Content Type definition";

            return $"Business Connectivity Services (BCS) reference {bdcTarget} detected in '{cleanFile}'{lineTag}. SharePoint SE cloud/hybrid modernization deprecates legacy BDC ECT connectors. Replace legacy LobSystem/BDC models with modern REST/OData services, Azure API Management, or Power Platform Custom Connectors with Microsoft Graph integration.";
        }
    }
}
