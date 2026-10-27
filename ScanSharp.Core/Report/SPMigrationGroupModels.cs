using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Report
{
    public enum RemediationPriority
    {
        P0_MigrationBlocker = 0,
        P1_ConfirmedSecurityRisk = 1,
        P2_HighConfidenceFix = 2,
        P3_PotentialReview = 3,
        P4_Modernization = 4
    }

    public class SPMigrationFindingOccurrence
    {
        public int OccurrenceIndex { get; set; }
        public string RuleId { get; set; }
        public string GroupId { get; set; }
        public string FindingSubtype { get; set; }
        public string ProjectName { get; set; }
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string ClassName { get; set; }
        public string MethodName { get; set; }
        public string SourceContextScope { get; set; }
        public int LineNumber { get; set; }
        public int ColumnNumber { get; set; }
        public Severity Severity { get; set; }
        public string Confidence { get; set; }
        public string OperationalImpact { get; set; }
        public string MigrationImpact { get; set; }
        public string SecurityImpact { get; set; }
        public string DetectedExpression { get; set; }
        public string SourceSnippet { get; set; }
        public string[] SourceWindow { get; set; } = new string[0];
        public string EvidenceNotes { get; set; }
        public string SuggestedFix { get; set; }
        public string FindingSpecificRemediation { get; set; }

        // CAML Taint & Injection Context (SPM012)
        public string TaintSource { get; set; }
        public string TaintState { get; set; }
        public string CamlSink { get; set; }

        // CAML Query Optimization Context (SPM032)
        public string CamlFilterFields { get; set; }
        public string CamlRowLimit { get; set; }
        public string CamlViewFields { get; set; }
        public string CamlOrderBy { get; set; }

        // Unmanaged Memory Ownership Context (SPM030)
        public string DisposalOwnership { get; set; }
        public string DisposalStatus { get; set; }
        public string DisposalObjectType { get; set; }
        public string DisposalCreationCode { get; set; }

        // Elevated Privileges Context (SPM010)
        public string ElevatedOperation { get; set; }

        // Source Grounding
        public string SourceUnavailableReason { get; set; }

        public List<string> RelatedFindings { get; set; } = new List<string>();
        public int DuplicateCount { get; set; } = 1;
    }

    public class SPMigrationFindingGroup
    {
        public string GroupId { get; set; }
        public string RuleId { get; set; }
        public string RuleTitle { get; set; }
        public string FindingSubtype { get; set; }
        public string Category { get; set; }
        public Severity Severity { get; set; }
        public string PrimaryConfidence { get; set; }
        public RemediationPriority Priority { get; set; }
        public string PriorityLabel { get; set; }

        public int ConfirmedCount { get; set; }
        public int HighConfidenceCount { get; set; }
        public int PotentialCount { get; set; }
        public int ReviewCount { get; set; }
        public int InformationalCount { get; set; }

        public int TotalOccurrencesCount => Occurrences.Count;
        public int TotalRawFindingsCount { get; set; }
        public int ExactDuplicatesDeduplicated { get; set; }
        public int AffectedFileCount { get; set; }
        public int AffectedProjectCount { get; set; }

        public string RootCause { get; set; }
        public string WhyItMatters { get; set; }
        public string MigrationImpact { get; set; }
        public string SecurityImpact { get; set; }
        public string RecommendedFix { get; set; }
        public string BeforeCodeSnippet { get; set; }
        public string AfterCodeSnippet { get; set; }
        public string OfficialReference { get; set; }
        public string OfficialReferenceUrl { get; set; }
        public string VerificationGuidance { get; set; }
        public List<string> VerificationChecklist { get; set; } = new List<string>();

        public List<SPMigrationFindingOccurrence> Occurrences { get; set; } = new List<SPMigrationFindingOccurrence>();
    }

    public class FileRemediationSummary
    {
        public string FilePath { get; set; }
        public string FileName { get; set; }
        public string ProjectName { get; set; }
        public int TotalFindings { get; set; }
        public List<string> RulesPresent { get; set; } = new List<string>();
        public RemediationPriority HighestPriority { get; set; }
        public List<SPMigrationFindingOccurrence> Occurrences { get; set; } = new List<SPMigrationFindingOccurrence>();
    }

    public class ProjectRemediationSummary
    {
        public string ProjectName { get; set; }
        public int TotalFindings { get; set; }
        public int ConfirmedFindings { get; set; }
        public int HighConfidenceFindings { get; set; }
        public int PotentialFindings { get; set; }
        public int ReviewFindings { get; set; }
        public int ModernizationFindings { get; set; }
        public List<string> TopAffectedRules { get; set; } = new List<string>();
        public double EstimatedEffortHours { get; set; }
        public int AffectedFilesCount { get; set; }
    }

    public class SPMigrationGroupedReportModel
    {
        public SPMigrationAnalysisResult SourceAnalysis { get; set; }
        public List<SPMigrationFindingGroup> Groups { get; set; } = new List<SPMigrationFindingGroup>();
        public List<SPMigrationFindingOccurrence> DetailedOccurrences { get; set; } = new List<SPMigrationFindingOccurrence>();
        public List<ProjectRemediationSummary> ProjectSummaries { get; set; } = new List<ProjectRemediationSummary>();
        public List<FileRemediationSummary> FileSummaries { get; set; } = new List<FileRemediationSummary>();

        public int RawScannerFindingsCount { get; set; }
        public int DetailedFindingsCount { get; set; }
        public int TotalDeduplicatedCount { get; set; }
        public int TotalGroupsCount => Groups.Count;

        public bool IsCountReconciled { get; set; }
        public string ReconciliationNotes { get; set; }
    }
}
