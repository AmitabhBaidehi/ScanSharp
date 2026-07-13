using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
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

        public void SetId(string id) => _id = id;
        public void SetDescription(string d) => _desc = d;
        public void SetCategory(string c) => _cat = c;

        public override bool AppliesTo(string fileType) => true;

        public override List<CodeIssue> Analyze(FileContext context)
        {
            var issues = new List<CodeIssue>();
            if (string.IsNullOrWhiteSpace(Pattern)) return issues;

            var regex = new Regex(Pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline);
            var matches = regex.Matches(context.RawContent);

            foreach (Match match in matches)
            {
                int lineNumber = GetLineNumber(context.RawContent, match.Index);
                issues.Add(CreateIssue(context, lineNumber, "", Message ?? Description));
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
