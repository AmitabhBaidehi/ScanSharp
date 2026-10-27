using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;

namespace ScanSharp.Core.Rules
{
    public class GenericRegexRule : CodeReviewRuleBase
    {
        private string _id = "GENERIC";
        private string _desc = "Generic Regex Rule";
        private string _cat = IssueTypeConstants.CodeQuality;

        public override string RuleId => _id;
        public override string Description => _desc;
        public override string Category => _cat;
        public override Severity Severity => DefaultSeverity;

        public string Pattern { get; set; } = string.Empty;
        public Severity DefaultSeverity { get; set; } = Severity.Low;
        public string Message { get; set; } = string.Empty;
        public List<string> TargetFileTypes { get; set; } = new List<string>();
        public double BaseEffortHours { get; set; } = 4.0;
        public double EffortPerViolationHours { get; set; } = 0.5;

        public void SetId(string id) => _id = id;
        public void SetDescription(string d) => _desc = d;
        public void SetCategory(string c) => _cat = c;

        public override bool AppliesTo(string fileType)
        {
            if (TargetFileTypes == null || TargetFileTypes.Count == 0 || TargetFileTypes.Contains("*"))
                return true;

            return TargetFileTypes.Any(t => string.Equals(t, fileType, StringComparison.OrdinalIgnoreCase));
        }

        private string _title = string.Empty;
        public override string Title => !string.IsNullOrEmpty(_title) ? _title : _desc;
        public void SetTitle(string title) => _title = title;
        public string Confidence { get; set; } = "High";
        public string MigrationImpact { get; set; } = string.Empty;
        private string _officialRef = string.Empty;
        public override string OfficialReference => _officialRef;
        public void SetOfficialReference(string r) => _officialRef = r ?? string.Empty;

        private string _officialUrl = string.Empty;
        public override string OfficialReferenceUrl => _officialUrl;
        public void SetOfficialReferenceUrl(string u) => _officialUrl = u ?? string.Empty;

        private string _platformStatus = "Supported";
        public override string PlatformStatus => _platformStatus;
        public void SetPlatformStatus(string s) => _platformStatus = !string.IsNullOrWhiteSpace(s) ? s : "Supported";

        private string _operationalImpact = "Modernization";
        public override string OperationalImpact => _operationalImpact;
        public void SetOperationalImpact(string o) => _operationalImpact = !string.IsNullOrWhiteSpace(o) ? o : "Modernization";

        public string EvidenceNotes { get; set; } = string.Empty;

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (string.IsNullOrWhiteSpace(Pattern) || string.IsNullOrWhiteSpace(context.RawContent))
                return issues;

            try
            {
                var regex = new Regex(Pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
                var matches = regex.Matches(context.RawContent);

                bool patternTargetsComments = Pattern.IndexOf("TODO", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              Pattern.IndexOf("FIXME", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              Pattern.IndexOf("HACK", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              Pattern.IndexOf("NOTE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                              Pattern.IndexOf("//", StringComparison.Ordinal) >= 0 ||
                                              Pattern.IndexOf("/*", StringComparison.Ordinal) >= 0 ||
                                              Pattern.IndexOf("<!--", StringComparison.Ordinal) >= 0;

                foreach (Match match in matches)
                {
                    // Ignore matches occurring inside comments or documentation trivia unless pattern specifically targets comments
                    if (!patternTargetsComments)
                    {
                        if (CodeContextClassifier.IsComment(context, match.Index))
                        {
                            continue;
                        }

                        int lineNum = GetLineNumber(context.RawContent, match.Index);
                        if (CodeContextClassifier.IsCommentOnlyLine(context, lineNum))
                        {
                            continue;
                        }
                    }

                    int lineNumber = GetLineNumber(context.RawContent, match.Index);
                    var issue = CreateIssue(context, lineNumber, "", Message ?? Description);
                    issue.Title = !string.IsNullOrEmpty(Title) ? Title : Description;
                    issue.Confidence = !string.IsNullOrEmpty(Confidence) ? Confidence : (RuleId == "SPM012" ? "Potential" : "High");
                    issue.DetectionType = "Pattern-Regex";
                    issue.MigrationImpact = MigrationImpact;
                    issue.OfficialReference = OfficialReference;
                    issue.OfficialReferenceUrl = OfficialReferenceUrl;
                    issue.PlatformStatus = PlatformStatus;
                    issue.OperationalImpact = OperationalImpact;
                    issue.EvidenceNotes = !string.IsNullOrEmpty(EvidenceNotes) ? EvidenceNotes : $"Pattern '{match.Value}' detected at index {match.Index}.";

                    // Calculate column number
                    int lastNewline = context.RawContent.LastIndexOf('\n', Math.Max(0, match.Index - 1));
                    issue.ColumnNumber = lastNewline >= 0 ? (match.Index - lastNewline) : (match.Index + 1);

                    issues.Add(issue);
                }
            }
            catch
            {
                // Regex timeout / syntax error fail-safe
            }

            return issues;
        }

        private int GetLineNumber(string content, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < content.Length; i++)
            {
                if (content[i] == '\n') line++;
            }
            return line;
        }
    }
}
