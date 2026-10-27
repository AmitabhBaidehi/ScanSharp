using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Model holding computed SharePoint SE Migration Analysis results, readiness grade,
    /// normalized score, refactoring effort estimate, and issue breakdown.
    /// </summary>
    public class SPMigrationAnalysisResult
    {
        /// <summary>Primary confidence-adjusted readiness score (0-100%).</summary>
        public double ScorePercentage { get; set; }

        /// <summary>Raw severity-only readiness score before confidence weighting (0-100%).</summary>
        public double RawScorePercentage { get; set; }

        /// <summary>Total raw penalty points based purely on severity weights.</summary>
        public double RawPenaltyPoints { get; set; }

        /// <summary>Total confidence-adjusted penalty points (SeverityWeight * ConfidenceMultiplier).</summary>
        public double ConfidenceAdjustedPenaltyPoints { get; set; }

        public string Grade { get; set; }
        public string GradeDescription { get; set; }
        public bool IsMigrationBlocked { get; set; }
        public int MigrationBlockerCount { get; set; }
        public int TotalLOCScanned { get; set; }
        public int TotalFilesScanned { get; set; }
        public int TotalViolations { get; set; }
        public int CriticalCount { get; set; }
        public int HighCount { get; set; }
        public int MediumCount { get; set; }
        public int LowCount { get; set; }

        public int ConfirmedCount { get; set; }
        public int HighConfidenceCount { get; set; }
        public int PotentialCount { get; set; }
        public int ReviewCount { get; set; }
        public int InformationalConfidenceCount { get; set; }

        public int ConfirmedSecurityCount { get; set; }
        public int HighRiskCount { get; set; }
        public int ModernizationCount { get; set; }

        public double TotalEstimatedEffortHours { get; set; }
        public int AffectedFilesCount { get; set; }
        public double AffectedFilesPercentage { get; set; }
        public int TotalProjects { get; set; }
        public List<ProjectModel> Projects { get; set; } = new List<ProjectModel>();
        public List<RuleExecutionTelemetry> RuleTelemetry { get; set; } = new List<RuleExecutionTelemetry>();
        public int CSharpFiles { get; set; }
        public int AspxFiles { get; set; }
        public int JavaScriptFiles { get; set; }
        public int CssFiles { get; set; }
        public int ConfigFiles { get; set; }
        public int XmlFiles { get; set; }
        public List<CodeIssue> Issues { get; set; } = new List<CodeIssue>();
    }

    /// <summary>
    /// Engine for calculating SharePoint 2016 to SE Migration Readiness score,
    /// letter grade, issue density per 1,000 LOC, confidence-adjusted scoring, and effort estimates.
    /// </summary>
    public class SPMigrationScoreEngine
    {
        public static readonly Dictionary<string, (double BaseHours, double PerViolationHours)> RuleEffortProfiles =
            new Dictionary<string, (double, double)>(StringComparer.OrdinalIgnoreCase)
            {
                { "SPM001", (16.0, 2.0) }, // 2010 Workflow
                { "SPM002", (12.0, 1.5) }, // InfoPath
                { "SPM003", (4.0, 0.5) },  // SOAP
                { "SPM004", (8.0, 1.0) },  // Excel Services
                { "SPM005", (24.0, 3.0) }, // ACS Retirement
                { "SPM006", (6.0, 0.5) },  // STSADM
                { "SPM007", (20.0, 2.5) }, // PerformancePoint
                { "SPM008", (12.0, 1.5) }, // Access Services
                { "SPM009", (6.0, 1.0) },  // C2WTS
                { "SPM010", (10.0, 1.5) }, // RunWithElevatedPrivileges
                { "SPM011", (16.0, 2.0) }, // Direct Content DB SQL Query
                { "SPM012", (4.0, 0.5) },  // CAML Injection
                { "SPM013", (2.0, 0.25) }, // Hardcoded Secrets
                { "SPM014", (2.0, 0.25) }, // MachineKey ViewState
                { "SPM015", (4.0, 0.5) },  // Crawl Account Over-Permission
                { "SPM016", (16.0, 1.0) }, // EOL OS
                { "SPM017", (24.0, 3.0) }, // Sandboxed Solution WSP Code
                { "SPM018", (2.0, 0.25) }, // .NET Framework < 4.8
                { "SPM019", (4.0, 0.5) },  // Content DB compat < 150
                { "SPM020", (4.0, 0.5) },  // Legacy jQuery
                { "SPM021", (4.0, 0.5) },  // Deprecated JSOM
                { "SPM022", (24.0, 3.0) }, // Silverlight CSOM
                { "SPM023", (16.0, 2.0) }, // ActiveX Controls
                { "SPM024", (4.0, 0.5) },  // CEWP Inline Script
                { "SPM025", (2.0, 0.25) }, // Sync ExecuteQuery
                { "SPM026", (2.0, 0.25) }, // Hardcoded _vti_bin in JS
                { "SPM027", (2.0, 0.25) }, // Missing GAC Binding Redirect
                { "SPM028", (2.0, 0.25) }, // Hardcoded ISAPI/14|15 paths
                { "SPM029", (6.0, 1.0) },  // SPJobDefinition scheduling
                { "SPM030", (8.0, 1.0) },  // Unmanaged SPSite Memory Leak
                { "SPM031", (8.0, 1.0) },  // Legacy MasterPage
                { "SPM032", (4.0, 0.5) },  // Unindexed CAML > 5000
                { "SPM033", (6.0, 1.0) },  // Sync ItemAdding Receiver
                { "SPM034", (4.0, 0.5) },  // WebPartPages namespace
                { "SPM035", (2.0, 0.25) }, // SPContext Disposal Anti-Pattern
                { "SPM036", (2.0, 0.25) }, // CSOM Runtime pre-16.1
                { "SPM037", (16.0, 2.0) }, // Designer 2013 Workflow .xaml
                { "SPM038", (12.0, 1.5) }, // Nintex 2013 Workflow
                { "SPM039", (12.0, 1.5) }, // K2 Workflow
                { "SPM040", (16.0, 2.0) }, // Classic NTLM Auth
                { "SPM041", (6.0, 1.0) },  // MasterPage layout
                { "SPM042", (2.0, 0.25) }, // Legacy corev15.css
                { "SPM043", (2.0, 0.25) }, // Composed Looks engine
                { "SPM044", (4.0, 0.5) },  // TLS 1.0/1.1
                { "SPM045", (4.0, 0.5) },  // Anonymous Access
                { "SPM046", (12.0, 1.5) }, // Custom Login Plaintext Secrets
                { "SPM047", (2.0, 0.25) }, // ULS Log Secret Exposure
                { "SPM048", (2.0, 0.25) }, // PowerShell Snapin vs Module
                { "SPM049", (6.0, 1.0) },  // SPFx < 1.5.1
                { "SPM050", (4.0, 0.5) }   // EOL Third-Party Addin
            };

        /// <summary>
        /// Computes SharePoint SE Migration Readiness score, letter grade, and effort estimates.
        /// </summary>
        public SPMigrationAnalysisResult Calculate(List<CodeIssue> issues, int totalFilesScanned, int totalLOCScanned)
        {
            issues = issues ?? new List<CodeIssue>();
            totalFilesScanned = Math.Max(1, totalFilesScanned);
            totalLOCScanned = Math.Max(100, totalLOCScanned);

            int criticalCount = issues.Count(i => i.Severity == Severity.Critical);
            int highCount     = issues.Count(i => i.Severity == Severity.High);
            int mediumCount   = issues.Count(i => i.Severity == Severity.Medium);
            int lowCount      = issues.Count(i => i.Severity == Severity.Low || i.Severity == Severity.Info);

            int confirmedCount = 0;
            int highConfidenceCount = 0;
            int potentialCount = 0;
            int reviewCount = 0;
            int infoConfidenceCount = 0;
            int migrationBlockerCount = 0;

            double rawPenaltyPoints = 0.0;
            double adjustedPenaltyPoints = 0.0;

            foreach (var issue in issues)
            {
                // Base Severity Weight
                double baseWeight;
                switch (issue.Severity)
                {
                    case Severity.Critical:
                        baseWeight = 10.0;
                        break;
                    case Severity.High:
                        baseWeight = 5.0;
                        break;
                    case Severity.Medium:
                        baseWeight = 2.0;
                        break;
                    default:
                        baseWeight = 0.5;
                        break;
                }

                // Confidence Multiplier
                double confMultiplier;
                string conf = issue.Confidence ?? string.Empty;

                if (conf.Equals("Confirmed", StringComparison.OrdinalIgnoreCase))
                {
                    confMultiplier = 1.00;
                    confirmedCount++;
                }
                else if (conf.Equals("High", StringComparison.OrdinalIgnoreCase))
                {
                    confMultiplier = 0.80;
                    highConfidenceCount++;
                }
                else if (conf.Equals("Potential", StringComparison.OrdinalIgnoreCase))
                {
                    confMultiplier = 0.40;
                    potentialCount++;
                }
                else if (conf.Equals("Review", StringComparison.OrdinalIgnoreCase))
                {
                    confMultiplier = 0.20;
                    reviewCount++;
                }
                else if (conf.Equals("Informational", StringComparison.OrdinalIgnoreCase))
                {
                    confMultiplier = 0.00;
                    infoConfidenceCount++;
                }
                else
                {
                    confMultiplier = 1.00;
                    confirmedCount++;
                }

                rawPenaltyPoints += baseWeight;
                adjustedPenaltyPoints += (baseWeight * confMultiplier);

                // Migration Blocker determination
                string impact = issue.OperationalImpact ?? string.Empty;
                bool isBlocker = impact.IndexOf("Migration Blocker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 impact.IndexOf("MigrationBlocker", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 IsCanonicalMigrationBlockerRule(issue.RuleId);

                if (isBlocker)
                {
                    migrationBlockerCount++;
                }
            }

            int confirmedSecurityCount = issues.Count(i => i.Confidence == "Confirmed" && (i.MigrationImpact == "Security Risk" || i.OperationalImpact == "Security Risk" || i.IssueType == "Security" || i.RuleId == "SPM010" || i.RuleId == "SPM011" || i.RuleId == "SPM012" || i.RuleId == "SPM013" || i.RuleId == "SPM014" || i.RuleId == "SPM069" || i.RuleId == "SPM070"));
            int highRiskCount = criticalCount + highCount;
            int modernizationCount = issues.Count(i => (i.OperationalImpact != null && i.OperationalImpact.IndexOf("Modernization", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                                       (i.MigrationImpact != null && i.MigrationImpact.IndexOf("Modernization", StringComparison.OrdinalIgnoreCase) >= 0) ||
                                                       i.IssueType == "Client-Side" || i.IssueType == "UI / Branding" || i.IssueType == "Code Quality" || i.IssueType == "Architecture");

            // Raw Severity Density and Score
            double rawDensityPer1kLOC = (rawPenaltyPoints / totalLOCScanned) * 1000.0;
            double rawScore = Math.Max(0.0, Math.Min(100.0, 100.0 - (rawDensityPer1kLOC * 1.5)));

            // Confidence-Adjusted Density and Score
            double adjustedDensityPer1kLOC = (adjustedPenaltyPoints / totalLOCScanned) * 1000.0;
            double adjustedScore = Math.Max(0.0, Math.Min(100.0, 100.0 - (adjustedDensityPer1kLOC * 1.5)));

            bool isBlocked = migrationBlockerCount >= 1 || adjustedScore < 60.0;

            string grade;
            string gradeDescription;

            if (migrationBlockerCount >= 1)
            {
                grade = "F";
                gradeDescription = $"MIGRATION BLOCKED — {migrationBlockerCount} SharePoint SE migration blocker finding(s) present.";
            }
            else if (adjustedScore >= 95.0)
            {
                grade = "A+";
                gradeDescription = $"Confidence-Adjusted Static Migration Readiness Indicator: {Math.Round(adjustedScore, 1)}% (Grade A+). Solution meets SharePoint Subscription Edition compatibility requirements.";
            }
            else if (adjustedScore >= 80.0)
            {
                grade = "B";
                gradeDescription = $"Confidence-Adjusted Static Migration Readiness Indicator: {Math.Round(adjustedScore, 1)}% (Grade B). Review {reviewCount} items pending human review and {potentialCount} potential findings.";
            }
            else if (adjustedScore >= 60.0)
            {
                grade = "C-D";
                gradeDescription = $"Confidence-Adjusted Static Migration Readiness Indicator: {Math.Round(adjustedScore, 1)}% (Grade C-D). Significant legacy code or CSOM modernization required.";
            }
            else
            {
                grade = "F";
                gradeDescription = $"Confidence-Adjusted Static Migration Readiness Indicator: {Math.Round(adjustedScore, 1)}% (Grade F). High density of compatibility hazards; extensive refactoring needed.";
            }

            // Calculate Dynamic Effort Hours per Rule
            double totalEffortHours = 0.0;
            var issuesByRule = issues.GroupBy(i => i.RuleId, StringComparer.OrdinalIgnoreCase);

            foreach (var group in issuesByRule)
            {
                string ruleId = group.Key;
                int count = group.Count();

                if (RuleEffortProfiles.TryGetValue(ruleId, out var profile))
                {
                    totalEffortHours += profile.BaseHours + (count * profile.PerViolationHours);
                }
                else
                {
                    totalEffortHours += 4.0 + (count * 0.5);
                }
            }

            int affectedFilesCount = issues
                .Select(i => !string.IsNullOrWhiteSpace(i.FilePath) ? i.FilePath : i.FileName)
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count();

            double affectedFilesPercentage = totalFilesScanned > 0
                ? Math.Round((double)affectedFilesCount / totalFilesScanned * 100.0, 1)
                : 0.0;

            return new SPMigrationAnalysisResult
            {
                ScorePercentage = Math.Round(adjustedScore, 1),
                RawScorePercentage = Math.Round(rawScore, 1),
                RawPenaltyPoints = Math.Round(rawPenaltyPoints, 1),
                ConfidenceAdjustedPenaltyPoints = Math.Round(adjustedPenaltyPoints, 1),
                Grade = grade,
                GradeDescription = gradeDescription,
                IsMigrationBlocked = isBlocked,
                MigrationBlockerCount = migrationBlockerCount,
                TotalFilesScanned = totalFilesScanned,
                TotalLOCScanned = totalLOCScanned,
                TotalViolations = issues.Count,
                CriticalCount = criticalCount,
                HighCount = highCount,
                MediumCount = mediumCount,
                LowCount = lowCount,
                ConfirmedCount = confirmedCount,
                HighConfidenceCount = highConfidenceCount,
                PotentialCount = potentialCount,
                ReviewCount = reviewCount,
                InformationalConfidenceCount = infoConfidenceCount,
                ConfirmedSecurityCount = confirmedSecurityCount,
                HighRiskCount = highRiskCount,
                ModernizationCount = modernizationCount,
                TotalEstimatedEffortHours = Math.Round(totalEffortHours, 1),
                AffectedFilesCount = affectedFilesCount,
                AffectedFilesPercentage = affectedFilesPercentage,
                Issues = issues
            };
        }

        private static bool IsCanonicalMigrationBlockerRule(string ruleId)
        {
            if (string.IsNullOrWhiteSpace(ruleId)) return false;

            switch (ruleId.ToUpperInvariant())
            {
                case "SPM001": // 2010 Workflow
                case "SPM004": // Excel Services Server OM
                case "SPM011": // Direct Content DB
                case "SPM016": // EOL OS / SQL
                case "SPM017": // Sandboxed Solutions
                case "SPM022": // Silverlight
                case "SPM023": // ActiveX Controls
                case "SPM037": // 2013 Workflow .xaml
                case "SPM055": // Workflow Interop Service
                case "SPM060": // Duet Enterprise / SAP
                    return true;
                default:
                    return false;
            }
        }
    }
}
