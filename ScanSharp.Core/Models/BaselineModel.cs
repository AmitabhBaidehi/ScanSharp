using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    [Serializable]
    public class BaselineModel
    {
        public DateTime CapturedDate { get; set; }
        public string SolutionPath { get; set; } = string.Empty;
        public List<BaselineIssue> Issues { get; set; } = new List<BaselineIssue>();
    }

    [Serializable]
    public class BaselineIssue
    {
        public string FilePath { get; set; } = string.Empty;
        public string RuleId { get; set; } = string.Empty;
        public string MethodName { get; set; } = string.Empty;
        public int LineNumber { get; set; }
    }
}
