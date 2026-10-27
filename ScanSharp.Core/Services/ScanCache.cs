using ScanSharp.Core.Models;
using System;
using System.Collections.Generic;

namespace ScanSharp.Core.Services
{
    [Serializable]
    public class ScanCache
    {
        public string SolutionPath { get; set; }
        public DateTime LastScanDate { get; set; }
        public string RcFileHash { get; set; }
        public string RulesHash { get; set; }
        public Dictionary<string, FileCacheEntry> FileEntries { get; set; } = new Dictionary<string, FileCacheEntry>();
    }

    [Serializable]
    public class FileCacheEntry
    {
        public string FilePath { get; set; }
        public string Hash { get; set; }
        public List<CodeIssue> CachedIssues { get; set; } = new List<CodeIssue>();
    }
}
