using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScanSharp.Core.Report
{
    /// <summary>
    /// Groups and deduplicates SharePoint SE migration findings for clear, developer-friendly reporting.
    /// Preserves 100% of individual occurrences while eliminating repetitive explanations.
    /// Extracts uninvented source code windows with marker highlights and produces finding-specific remediation.
    /// </summary>
    public class SPMigrationReportGrouper
    {
        private static readonly HashSet<string> CanonicalMigrationBlockerRuleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SPM001", "SPM004", "SPM011", "SPM016", "SPM017", "SPM022", "SPM023", "SPM037", "SPM055", "SPM060"
        };

        public SPMigrationGroupedReportModel BuildGroupedReport(SPMigrationAnalysisResult analysis, IProgress<int> progress = null)
        {
            if (analysis == null) throw new ArgumentNullException(nameof(analysis));

            progress?.Report(2);
            var rawIssues = analysis.Issues ?? new List<CodeIssue>();
            int rawCount = rawIssues.Count;

            // 1. Build Related Findings Index (FilePath + LineNumber -> HashSet of RuleIds)
            var locationRuleMap = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var issue in rawIssues)
            {
                string locKey = GetLocationKey(issue.FilePath ?? issue.FileName, issue.LineNumber);
                if (!string.IsNullOrEmpty(locKey))
                {
                    if (!locationRuleMap.TryGetValue(locKey, out var ruleSet))
                    {
                        ruleSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        locationRuleMap[locKey] = ruleSet;
                    }
                    if (!string.IsNullOrWhiteSpace(issue.RuleId))
                    {
                        ruleSet.Add(issue.RuleId);
                    }
                }
            }

            // 2. Exact Deduplication & Deep Context Extraction
            // Key: RuleId + FilePath + MethodName + LineNumber + Subtype
            var dedupMap = new Dictionary<string, SPMigrationFindingOccurrence>(StringComparer.OrdinalIgnoreCase);
            var detailedOccurrences = new List<SPMigrationFindingOccurrence>();
            int occurrenceIndex = 1;
            int issueCounter = 0;

            foreach (var issue in rawIssues)
            {
                issueCounter++;
                if (issueCounter % 20 == 0 || issueCounter == rawCount)
                {
                    int pct = 2 + (int)((double)issueCounter / Math.Max(1, rawCount) * 23.0);
                    progress?.Report(pct);
                }

                string filePath = issue.FilePath ?? issue.FileName ?? string.Empty;
                string fileName = !string.IsNullOrEmpty(filePath) ? Path.GetFileName(filePath) : (issue.FileName ?? "Unknown");
                string rawSubtype = issue.FindingSubtype ?? string.Empty;
                string rawSnippetText = (issue.CodeSnippet != null && issue.CodeSnippet.Length > 0) ? string.Join("\n", issue.CodeSnippet) : string.Empty;
                string method = issue.MethodName ?? string.Empty;
                int line = issue.LineNumber;
                string ruleId = issue.RuleId ?? "SPM000";

                // Subgroup SPM076 / SPM077 by technology
                string subtype = FindingRemediationDetailer.ClassifySubgroup(ruleId, rawSubtype, rawSnippetText);

                string dedupKey = $"{ruleId}|{filePath}|{method}|{line}|{subtype}";

                if (dedupMap.TryGetValue(dedupKey, out var existing))
                {
                    existing.DuplicateCount++;
                }
                else
                {
                    string locKey = GetLocationKey(filePath, line);
                    var related = new List<string>();
                    if (locationRuleMap.TryGetValue(locKey, out var allRulesAtLoc))
                    {
                        related = allRulesAtLoc.Where(r => !r.Equals(ruleId, StringComparison.OrdinalIgnoreCase)).OrderBy(r => r).ToList();
                    }

                    string projectName = ExtractProjectName(filePath, fileName);

                    // Phase 3.1 R1/R2: Extract source code window with verbatim expression and unavailable reason
                    string issueExprHint = !string.IsNullOrWhiteSpace(issue.EvidenceNotes) ? issue.EvidenceNotes : null;
                    var sourceWindow = SourceContextExtractor.ExtractSourceWindow(filePath, line, rawSnippetText,
                        out string detectedExpr, out string unavailableReason, issueExprHint);
                    if (string.IsNullOrWhiteSpace(detectedExpr) && !string.IsNullOrWhiteSpace(issue.EvidenceNotes))
                    {
                        detectedExpr = issue.EvidenceNotes;
                    }

                    string effectiveSnippet = rawSnippetText;
                    if (string.IsNullOrWhiteSpace(effectiveSnippet) && sourceWindow != null && sourceWindow.Length > 0)
                    {
                        foreach (var swLine in sourceWindow)
                        {
                            if (swLine.Contains(">>>"))
                            {
                                effectiveSnippet = swLine.Replace(">>>", "").Trim();
                                break;
                            }
                        }
                    }

                    // Phase 3.1 R3: Meaningful structural scope (never empty "()")
                    string contextScope = SourceContextExtractor.DeriveContextScope(filePath, effectiveSnippet, issue.ClassName, method);

                    // Finding-Specific Remediation & Analysis
                    string specificRemediation = issue.SuggestedFix ?? issue.Recommendation ?? string.Empty;
                    string taintSource = null;
                    string taintState = null;
                    string camlSink = null;
                    string camlFilters = null;
                    string camlRowLimit = null;
                    string camlViewFields = null;
                    string camlOrderBy = null;
                    string disposalOwnership = null;
                    string disposalStatus = null;
                    string disposalObjectType = null;
                    string disposalCreationCode = null;
                    string elevatedOperation = null;

                    string sourceWindowText = sourceWindow != null ? string.Join("\n", sourceWindow) : null;

                    switch (ruleId.ToUpperInvariant())
                    {
                        case "SPM012":
                            var camlTaint = FindingRemediationDetailer.AnalyzeCamlTaint(effectiveSnippet, subtype, issue.EvidenceNotes, sourceWindowText, contextScope, line);
                            taintSource = camlTaint.Source;
                            taintState = camlTaint.Taint;
                            camlSink = camlTaint.Sink;
                            specificRemediation = camlTaint.SpecificRemediation;
                            break;

                        case "SPM032":
                            var camlQuery = FindingRemediationDetailer.AnalyzeCamlQuery(effectiveSnippet, issue.EvidenceNotes, sourceWindowText, fileName, line);
                            camlFilters = camlQuery.FilterFields;
                            camlRowLimit = camlQuery.RowLimit;
                            camlViewFields = camlQuery.ViewFields;
                            camlOrderBy = camlQuery.OrderBy;
                            specificRemediation = camlQuery.SpecificRemediation;
                            break;

                        case "SPM030":
                            var disp = FindingRemediationDetailer.AnalyzeDisposal(effectiveSnippet, subtype, fileName, line, detectedExpr);
                            disposalOwnership = disp.Ownership;
                            disposalStatus = disp.DisposalStatus;
                            disposalObjectType = disp.ObjectType;
                            disposalCreationCode = disp.CreationLine;
                            specificRemediation = disp.SpecificRemediation;
                            break;

                        case "SPM010":
                            var elev = FindingRemediationDetailer.AnalyzeElevation(effectiveSnippet, subtype, fileName, line);
                            elevatedOperation = elev.ElevatedOperation;
                            specificRemediation = elev.SpecificRemediation;
                            break;

                        case "SPM053":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm053Remediation(detectedExpr, fileName, line);
                            break;

                        case "SPM076":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm076Remediation(detectedExpr, fileName, line, subtype);
                            break;

                        case "SPM077":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm077Remediation(detectedExpr, fileName, line, subtype);
                            break;

                        case "SPM020":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm020Remediation(detectedExpr, fileName, line);
                            break;

                        case "SPM021":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm021Remediation(detectedExpr, fileName, line);
                            break;

                        case "SPM042":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm042Remediation(detectedExpr, fileName, line);
                            break;

                        case "SPM078":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm078Remediation(detectedExpr, fileName, line);
                            break;

                        case "SPM081":
                            specificRemediation = FindingRemediationDetailer.GenerateSpm081Remediation(detectedExpr, fileName, line);
                            break;

                        case "SPM063":
                            specificRemediation = FindingRemediationDetailer.AnalyzeSessionState(rawSnippetText, fileName, line);
                            break;
                    }

                    var effectiveSeverity = issue.Severity;
                    var effectiveConfidence = !string.IsNullOrWhiteSpace(issue.Confidence) ? issue.Confidence : "High";
                    var effectiveSecurityImpact = issue.OperationalImpact == "Security Risk" ? "High Security Risk" : (issue.Severity == Severity.Critical ? "Security Review Required" : "Informational");

                    if (ruleId.Equals("SPM012", StringComparison.OrdinalIgnoreCase))
                    {
                        if (taintState == "Sanitized" || taintState == "TrustedConstant")
                        {
                            effectiveSeverity = Severity.Low;
                            effectiveConfidence = "Low (Defense-in-Depth)";
                            effectiveSecurityImpact = "Defense-in-Depth Review (Safe)";
                        }
                        else if (taintState == "UserControlled")
                        {
                            effectiveSeverity = Severity.Critical;
                            effectiveConfidence = "Confirmed";
                            effectiveSecurityImpact = "Critical CAML Injection Hazard";
                        }
                        else if (taintState == "DerivedFromUserInput")
                        {
                            effectiveSeverity = Severity.High;
                            effectiveConfidence = "Potential";
                            effectiveSecurityImpact = "Dynamic Variable Input Review";
                        }
                    }

                    var occ = new SPMigrationFindingOccurrence
                    {
                        OccurrenceIndex = occurrenceIndex++,
                        RuleId = ruleId,
                        FindingSubtype = subtype,
                        ProjectName = projectName,
                        FilePath = filePath,
                        FileName = fileName,
                        ClassName = issue.ClassName ?? string.Empty,
                        MethodName = method,
                        SourceContextScope = contextScope,
                        LineNumber = line,
                        ColumnNumber = issue.ColumnNumber,
                        Severity = effectiveSeverity,
                        Confidence = effectiveConfidence,
                        OperationalImpact = issue.OperationalImpact ?? string.Empty,
                        MigrationImpact = issue.MigrationImpact ?? string.Empty,
                        SecurityImpact = effectiveSecurityImpact,
                        DetectedExpression = detectedExpr,
                        SourceSnippet = rawSnippetText,
                        SourceWindow = sourceWindow,
                        SourceUnavailableReason = unavailableReason,
                        EvidenceNotes = issue.EvidenceNotes ?? string.Empty,
                        SuggestedFix = issue.SuggestedFix ?? string.Empty,
                        FindingSpecificRemediation = specificRemediation,
                        TaintSource = taintSource,
                        TaintState = taintState,
                        CamlSink = camlSink,
                        CamlFilterFields = camlFilters,
                        CamlRowLimit = camlRowLimit,
                        CamlViewFields = camlViewFields,
                        CamlOrderBy = camlOrderBy,
                        DisposalOwnership = disposalOwnership,
                        DisposalStatus = disposalStatus,
                        DisposalObjectType = disposalObjectType,
                        DisposalCreationCode = disposalCreationCode,
                        ElevatedOperation = elevatedOperation,
                        RelatedFindings = related,
                        DuplicateCount = 1
                    };

                    dedupMap[dedupKey] = occ;
                    detailedOccurrences.Add(occ);
                }
            }

            // 3. Grouping: Group occurrences by RuleId + Subtype
            var groupDictionary = new Dictionary<string, SPMigrationFindingGroup>(StringComparer.OrdinalIgnoreCase);

            foreach (var occ in detailedOccurrences)
            {
                string ruleId = occ.RuleId;
                string subtype = occ.FindingSubtype;
                string groupKey = $"{ruleId}_{subtype}";

                if (!groupDictionary.TryGetValue(groupKey, out var group))
                {
                    var sampleRaw = rawIssues.FirstOrDefault(i => i.RuleId == ruleId && (i.FindingSubtype ?? string.Empty) == subtype)
                                    ?? rawIssues.FirstOrDefault(i => i.RuleId == ruleId)
                                    ?? new CodeIssue { RuleId = ruleId, Title = ruleId };

                    string cleanSubtype = !string.IsNullOrEmpty(subtype) ? subtype : "Standard";
                    string groupId = $"GRP-{ruleId}-{cleanSubtype}";

                    group = new SPMigrationFindingGroup
                    {
                        GroupId = groupId,
                        RuleId = ruleId,
                        RuleTitle = sampleRaw.Title ?? ruleId,
                        FindingSubtype = subtype,
                        Category = !string.IsNullOrWhiteSpace(sampleRaw.IssueType) ? sampleRaw.IssueType : "SharePoint",
                        Severity = occ.Severity,
                        OfficialReference = sampleRaw.OfficialReference ?? string.Empty,
                        OfficialReferenceUrl = sampleRaw.OfficialReferenceUrl ?? string.Empty,
                        RootCause = GenerateRootCause(ruleId, subtype, sampleRaw),
                        WhyItMatters = GenerateWhyItMatters(ruleId, subtype, sampleRaw),
                        MigrationImpact = sampleRaw.MigrationImpact ?? sampleRaw.OperationalImpact ?? "Modernization",
                        SecurityImpact = sampleRaw.OperationalImpact == "Security Risk" ? "Critical / High Security Audit" : "Standard Compliance",
                        RecommendedFix = GenerateRecommendedFix(ruleId, subtype, sampleRaw),
                        BeforeCodeSnippet = GenerateBeforeSnippet(ruleId, subtype),
                        AfterCodeSnippet = GenerateAfterSnippet(ruleId, subtype),
                        VerificationGuidance = GenerateVerificationGuidance(ruleId, subtype),
                        VerificationChecklist = FindingRemediationDetailer.GetVerificationChecklist(ruleId, subtype)
                    };

                    groupDictionary[groupKey] = group;
                }

                group.Occurrences.Add(occ);
                occ.GroupId = group.GroupId;
            }

            // 4. Calculate Group Aggregates and Priorities
            var groups = groupDictionary.Values.ToList();
            foreach (var g in groups)
            {
                g.ConfirmedCount = g.Occurrences.Where(o => o.Confidence.Equals("Confirmed", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount);
                g.HighConfidenceCount = g.Occurrences.Where(o => o.Confidence.Equals("High", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount);
                g.PotentialCount = g.Occurrences.Where(o => o.Confidence.Equals("Potential", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount);
                g.ReviewCount = g.Occurrences.Where(o => o.Confidence.Equals("Review", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount);
                g.InformationalCount = g.Occurrences.Where(o => o.Confidence.Equals("Informational", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount);

                g.TotalRawFindingsCount = g.Occurrences.Sum(o => o.DuplicateCount);
                g.ExactDuplicatesDeduplicated = g.TotalRawFindingsCount - g.Occurrences.Count;
                g.AffectedFileCount = g.Occurrences.Select(o => o.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                g.AffectedProjectCount = g.Occurrences.Select(o => o.ProjectName).Distinct(StringComparer.OrdinalIgnoreCase).Count();

                // Primary Confidence is the highest confidence among occurrences
                if (g.ConfirmedCount > 0) g.PrimaryConfidence = "Confirmed";
                else if (g.HighConfidenceCount > 0) g.PrimaryConfidence = "High";
                else if (g.PotentialCount > 0) g.PrimaryConfidence = "Potential";
                else if (g.ReviewCount > 0) g.PrimaryConfidence = "Review";
                else g.PrimaryConfidence = "Informational";

                // Priority Classification
                g.Priority = DeterminePriority(g);
                g.PriorityLabel = FormatPriorityLabel(g.Priority);
            }

            // Sort Groups by Priority -> Severity -> Total Count Descending
            groups = groups
                .OrderBy(g => (int)g.Priority)
                .ThenByDescending(g => (int)g.Severity)
                .ThenByDescending(g => g.TotalRawFindingsCount)
                .ToList();

            // 5. Build Project Summaries
            var projectSummaries = detailedOccurrences
                .GroupBy(o => o.ProjectName, StringComparer.OrdinalIgnoreCase)
                .Select(pg => new ProjectRemediationSummary
                {
                    ProjectName = pg.Key,
                    TotalFindings = pg.Sum(o => o.DuplicateCount),
                    ConfirmedFindings = pg.Where(o => o.Confidence.Equals("Confirmed", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount),
                    HighConfidenceFindings = pg.Where(o => o.Confidence.Equals("High", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount),
                    PotentialFindings = pg.Where(o => o.Confidence.Equals("Potential", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount),
                    ReviewFindings = pg.Where(o => o.Confidence.Equals("Review", StringComparison.OrdinalIgnoreCase)).Sum(o => o.DuplicateCount),
                    ModernizationFindings = pg.Where(o => (o.OperationalImpact ?? "").IndexOf("Modernization", StringComparison.OrdinalIgnoreCase) >= 0).Sum(o => o.DuplicateCount),
                    TopAffectedRules = pg.GroupBy(o => o.RuleId).OrderByDescending(rg => rg.Sum(o => o.DuplicateCount)).Take(5).Select(rg => $"{rg.Key} ({rg.Sum(o => o.DuplicateCount)})").ToList(),
                    EstimatedEffortHours = CalculateProjectEffort(pg),
                    AffectedFilesCount = pg.Select(o => o.FilePath).Distinct(StringComparer.OrdinalIgnoreCase).Count()
                })
                .OrderByDescending(p => p.TotalFindings)
                .ToList();

            // 6. Build File Summaries
            var fileSummaries = detailedOccurrences
                .GroupBy(o => o.FilePath, StringComparer.OrdinalIgnoreCase)
                .Select(fg => new FileRemediationSummary
                {
                    FilePath = fg.Key,
                    FileName = Path.GetFileName(fg.Key),
                    ProjectName = fg.First().ProjectName,
                    TotalFindings = fg.Sum(o => o.DuplicateCount),
                    RulesPresent = fg.Select(o => o.RuleId).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(r => r).ToList(),
                    HighestPriority = fg.Min(o => groups.First(g => g.GroupId == o.GroupId).Priority),
                    Occurrences = fg.OrderBy(o => o.LineNumber).ToList()
                })
                .OrderBy(f => (int)f.HighestPriority)
                .ThenByDescending(f => f.TotalFindings)
                .ToList();

            // 7. Count Reconciliation Check
            int detailedTotal = detailedOccurrences.Sum(o => o.DuplicateCount);
            int groupsTotal = groups.Sum(g => g.Occurrences.Sum(o => o.DuplicateCount));
            bool isReconciled = (rawCount == detailedTotal) && (detailedTotal == groupsTotal);

            if (!isReconciled)
            {
                throw new InvalidOperationException(
                    $"Report Count Reconciliation Failed! Raw Scanner Issues = {rawCount}, Detailed Findings Sum = {detailedTotal}, Groups Sum = {groupsTotal}. Generation aborted to prevent finding loss.");
            }

            return new SPMigrationGroupedReportModel
            {
                SourceAnalysis = analysis,
                Groups = groups,
                DetailedOccurrences = detailedOccurrences,
                ProjectSummaries = projectSummaries,
                FileSummaries = fileSummaries,
                RawScannerFindingsCount = rawCount,
                DetailedFindingsCount = detailedTotal,
                TotalDeduplicatedCount = rawCount - detailedOccurrences.Count,
                IsCountReconciled = isReconciled,
                ReconciliationNotes = $"Verified 100% count integrity: {rawCount} raw scanner findings mapped into {groups.Count} remediation groups ({detailedOccurrences.Count} unique source locations, {rawCount - detailedOccurrences.Count} duplicate occurrences deduplicated)."
            };
        }

        private static string GetLocationKey(string filePath, int line)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return string.Empty;
            return $"{Path.GetFileName(filePath).ToLowerInvariant()}:{line}";
        }

        private static string ExtractProjectName(string filePath, string fileName)
        {
            if (string.IsNullOrWhiteSpace(filePath)) return "PW.SafetyBoard.Core";
            string[] parts = filePath.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) ||
                    parts[i].IndexOf("SafetyBoard", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return parts[i].Replace(".csproj", "");
                }
            }
            if (parts.Length >= 2) return parts[parts.Length - 2];
            return "SolutionModule";
        }

        private static RemediationPriority DeterminePriority(SPMigrationFindingGroup group)
        {
            if (CanonicalMigrationBlockerRuleIds.Contains(group.RuleId) ||
                (group.MigrationImpact ?? "").IndexOf("Migration Blocker", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return RemediationPriority.P0_MigrationBlocker;
            }

            if ((group.Severity == Severity.Critical || group.Severity == Severity.High) &&
                (group.PrimaryConfidence == "Confirmed" ||
                 group.FindingSubtype == "AmbientContextLeak" ||
                 group.FindingSubtype == "UntrustedInputInElevation" ||
                 group.RuleId == "SPM069" ||
                 group.RuleId == "SPM070"))
            {
                return RemediationPriority.P1_ConfirmedSecurityRisk;
            }

            if (group.PrimaryConfidence == "High" &&
                (group.Severity == Severity.Critical || group.Severity == Severity.High || group.Severity == Severity.Medium))
            {
                return RemediationPriority.P2_HighConfidenceFix;
            }

            if (group.PrimaryConfidence == "Potential" || group.PrimaryConfidence == "Review")
            {
                return RemediationPriority.P3_PotentialReview;
            }

            return RemediationPriority.P4_Modernization;
        }

        private static string FormatPriorityLabel(RemediationPriority priority)
        {
            switch (priority)
            {
                case RemediationPriority.P0_MigrationBlocker: return "P0 — Migration Blocker";
                case RemediationPriority.P1_ConfirmedSecurityRisk: return "P1 — Confirmed Critical / High Risk";
                case RemediationPriority.P2_HighConfidenceFix: return "P2 — High-Confidence Developer Fix";
                case RemediationPriority.P3_PotentialReview: return "P3 — Potential / Review";
                case RemediationPriority.P4_Modernization: return "P4 — Modernization";
                default: return "P3 — Review";
            }
        }

        private static double CalculateProjectEffort(IEnumerable<SPMigrationFindingOccurrence> occurrences)
        {
            double total = 0.0;
            var byRule = occurrences.GroupBy(o => o.RuleId);
            foreach (var rg in byRule)
            {
                int count = rg.Sum(o => o.DuplicateCount);
                if (SPMigrationScoreEngine.RuleEffortProfiles.TryGetValue(rg.Key, out var profile))
                {
                    total += profile.BaseHours + (count * profile.PerViolationHours);
                }
                else
                {
                    total += 2.0 + (count * 0.5);
                }
            }
            return Math.Round(total, 1);
        }

        private static string GenerateRootCause(string ruleId, string subtype, CodeIssue sample)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM010":
                    if (subtype == "AmbientContextLeak") return "SPSecurity.RunWithElevatedPrivileges delegate body references ambient SPContext.Current rather than creating a new elevated SPSite instance, defeating elevation and causing inconsistent security contexts.";
                    if (subtype == "AmbiguousElevation") return "SPSecurity.RunWithElevatedPrivileges delegate performs actions without clear localized SPSite/SPWeb instantiation, requiring human audit.";
                    return "SPSecurity.RunWithElevatedPrivileges executes code under SHAREPOINT\\system; requires verification that user authorization was checked before elevation.";
                case "SPM012":
                    if (subtype == "UserControlledCamlTaint") return "Dynamic string concatenation in CAML queries using unescaped HTTP Request or user input parameters, creating confirmed CAML injection hazards.";
                    if (subtype == "DerivedInputCamlTaint") return "CAML query constructed from variables derived from external parameters without XML value encoding.";
                    return "Dynamic string concatenation in CAML queries using runtime variables. XML special characters or malformed strings can corrupt query syntax.";
                case "SPM030":
                    if (subtype == "SPSiteUndisposed") return "SPSite instance created via 'new SPSite(...)' without an enclosing using block or explicit deterministic .Dispose() call.";
                    if (subtype == "SPWebUndisposed") return "SPWeb instance opened via .OpenWeb() without an enclosing using block or explicit deterministic .Dispose() call.";
                    if (subtype == "FactoryReturnReview") return "SPSite/SPWeb instance returned from factory method; ownership is transferred to the caller and requires deterministic cleanup at the calling site.";
                    if (subtype == "FieldLifetimeReview") return "SPSite/SPWeb object stored in class field or property; containing class must implement IDisposable.";
                    return "SharePoint unmanaged COM disposable object created without deterministic disposal.";
                case "SPM032":
                    if (subtype == "ScopedCamlQuery") return "CAML query includes RowLimit/ViewFields scoping but targets list fields that must be verified as indexed columns in SharePoint SE.";
                    if (subtype == "UnboundedCamlQuery") return "CAML query constructed without explicit RowLimit or ViewFields, risking List View Threshold (5,000 items) throttling exceptions.";
                    return "CAML query constructed without verified indexed column filters or row limits.";
                case "SPM053":
                    return "Hardcoded '/_layouts/15/' virtual directory asset URLs in scripts, CSS, or markup.";
                case "SPM063":
                    return "In-process ASP.NET Session State (HttpContext.Current.Session) accessed in executable code. In multi-server SharePoint SE farms, session data is not shared across front-ends unless sticky sessions or state providers are used.";
                case "SPM070":
                    return "XmlDocument created and loaded without disabling DtdProcessing or setting XmlResolver = null, exposing XML External Entity (XXE) injection vulnerabilities.";
                case "SPM076":
                    return $"Legacy client-side export library ({subtype}) relies on direct DOM table scraping and deprecated browser Blob/ActiveX APIs.";
                case "SPM077":
                    return $"Legacy client-side UI plugin ({subtype}) has known compatibility limitations with modern browsers and SharePoint modern experience.";
                default:
                    return sample.Description ?? "Legacy SharePoint 2016 API or pattern requiring modern SharePoint Subscription Edition refactoring.";
            }
        }

        private static string GenerateWhyItMatters(string ruleId, string subtype, CodeIssue sample)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM010":
                    return "Improper elevation of privilege can allow unauthorized tenants or end-users to read or modify sensitive enterprise content, or cause security boundary failures in SharePoint Subscription Edition.";
                case "SPM012":
                    return "Unsanitized CAML values allow attackers to manipulate query filters, access unauthorized list items, or cause unhandled XML parsing exceptions that crash WebParts.";
                case "SPM030":
                    return "Undisposed SPSite/SPWeb COM wrappers accumulate in w3wp.exe process memory, leading to severe memory leaks, high server RAM usage, and frequent IIS worker process recycles.";
                case "SPM032":
                    return "In SharePoint SE, queries against lists exceeding 5,000 items without indexed column filters will be blocked by the List View Threshold, resulting in runtime SPQueryThrottledException errors.";
                case "SPM053":
                    return "Hardcoded layouts URLs break when tenant base URLs, virtual directories, or modern SharePoint SE asset layouts change.";
                case "SPM063":
                    return "In load-balanced SharePoint SE farms without sticky sessions, users will experience dropped session data and intermittent state corruption across page requests.";
                case "SPM070":
                    return "Unsafe XML parsing allows malicious XML payloads to read arbitrary server files, conduct server-side request forgery (SSRF), or cause denial of service.";
                case "SPM076":
                    return "Direct HTML table-to-Excel plugins corrupt formatting in modern Excel and fail under Strict-MIME / Content Security Policy headers.";
                case "SPM077":
                    return "Deprecated jQuery UI / validation components cause JavaScript runtime errors and CSS collision in modern SharePoint layouts.";
                default:
                    return sample.MigrationImpact ?? "May cause compilation errors, runtime failures, or security non-compliance during migration to SharePoint Subscription Edition.";
            }
        }

        private static string GenerateRecommendedFix(string ruleId, string subtype, CodeIssue sample)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM010":
                    return "Audit permission checks before elevation. Construct a new SPSite inside the delegate using the site GUID rather than referencing ambient SPContext.Current.";
                case "SPM012":
                    return "Validate input format, escape text values using 'SecurityElement.Escape(value)' or use strongly typed CamlBuilder to avoid XML/CAML query manipulation.";
                case "SPM030":
                    return "Wrap SPSite and SPWeb instances in nested 'using' blocks to guarantee deterministic cleanup and unmanaged COM memory release.";
                case "SPM032":
                    return "Configure indexed columns for all <Where> filter fields, and add explicit 'query.RowLimit = 500;' and 'query.ViewFields' to prevent query throttling.";
                case "SPM053":
                    return "Replace hardcoded '/_layouts/15/' strings with dynamic SPUtility.ConcatUrls(SPContext.Current.Web.Url, \"_layouts/15/...\") or SPFx asset references.";
                case "SPM063":
                    return "Review target farm architecture. If multi-server load balancing is used without ARR sticky sessions, migrate session state to ASP.NET State Server, SQL Server Session State, or stateless tokens.";
                case "SPM070":
                    return "Set 'doc.XmlResolver = null;' before calling Load() on XmlDocument, or migrate to XmlReader with DtdProcessing.Prohibit.";
                case "SPM076":
                    return $"Migrate '{subtype}' export calls to server-side OpenXML/EPPlus document generation or modern SPFx Excel export libraries.";
                case "SPM077":
                    return $"Upgrade '{subtype}' to modern supported versions or replace with vanilla TypeScript/React controls.";
                default:
                    return sample.Recommendation ?? "Review affected code and apply modern SharePoint Subscription Edition patterns.";
            }
        }

        private static string GenerateBeforeSnippet(string ruleId, string subtype)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM030":
                    // Phase 3.1 R10: Only show BEFORE/AFTER when 'using' is actually the correct fix (local scope)
                    if (subtype == "FactoryReturnReview" || subtype == "FieldLifetimeReview")
                        return null; // using pattern is WRONG for these ownership models
                    return "SPSite site = new SPSite(url);\nSPWeb web = site.OpenWeb();\n// Operations performed without disposal";
                case "SPM070":
                    return "XmlDocument doc = new XmlDocument();\ndoc.Load(xmlStream);";
                case "SPM053":
                    return "string iconUrl = \"/_layouts/15/images/custom_icon.png\";";
                case "SPM010":
                    if (subtype == "AmbientContextLeak")
                        return "SPSecurity.RunWithElevatedPrivileges(delegate() {\n    SPWeb web = SPContext.Current.Web; // Ambient context leak\n});";
                    return null; // Other elevation subtypes are context-dependent — no deterministic BEFORE
                case "SPM012":
                    return "string query = \"<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>\" + userInput + \"</Value></Eq></Where>\";";
                default:
                    return null;
            }
        }

        private static string GenerateAfterSnippet(string ruleId, string subtype)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM030":
                    // Phase 3.1 R10: Only show BEFORE/AFTER when 'using' is actually the correct fix (local scope)
                    if (subtype == "FactoryReturnReview" || subtype == "FieldLifetimeReview")
                        return null;
                    return "using (SPSite site = new SPSite(url))\n{\n    using (SPWeb web = site.OpenWeb())\n    {\n        // Operations safely scoped to using block\n    }\n}";
                case "SPM070":
                    return "XmlDocument doc = new XmlDocument();\ndoc.XmlResolver = null;\ndoc.Load(xmlStream);";
                case "SPM053":
                    return "string iconUrl = SPUtility.ConcatUrls(SPContext.Current.Web.Url, \"_layouts/15/images/custom_icon.png\");";
                case "SPM010":
                    if (subtype == "AmbientContextLeak")
                        return "Guid siteId = SPContext.Current.Site.ID;\nSPSecurity.RunWithElevatedPrivileges(delegate() {\n    using (SPSite site = new SPSite(siteId))\n    {\n        using (SPWeb web = site.OpenWeb()) { /* Safe elevated work */ }\n    }\n});";
                    return null; // Other elevation subtypes are context-dependent
                case "SPM012":
                    return "string safeValue = System.Security.SecurityElement.Escape(userInput);\nstring query = string.Format(\"<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>{0}</Value></Eq></Where>\", safeValue);";
                default:
                    return null;
            }
        }

        private static string GenerateVerificationGuidance(string ruleId, string subtype)
        {
            switch (ruleId.ToUpperInvariant())
            {
                case "SPM010":
                    return "Verify that permission checks (e.g. DoesUserHavePermissions) occur prior to elevation, and ensure a new SPSite is constructed using the elevated token.";
                case "SPM012":
                    return "Run test queries containing XML special characters (e.g. '&', '<', '>') and confirm queries execute correctly without XML parsing errors.";
                case "SPM030":
                    return "Execute repeated repository calls under load testing and monitor w3wp.exe Private Bytes to confirm memory is reclaimed deterministically.";
                case "SPM032":
                    return "Check the target list item count in SharePoint SE and verify via PowerShell (Get-SPList) that all filter fields have indexed columns enabled.";
                case "SPM063":
                    return "Test user authentication across load-balanced web front ends and verify session persistence under server failover.";
                case "SPM070":
                    return "Submit XML payloads containing DOCTYPE entity declarations and confirm parser throws an exception or ignores external entities safely.";
                default:
                    return "Compile project against .NET 4.8 / SharePoint SE assemblies and execute unit/integration test suite.";
            }
        }
    }
}
