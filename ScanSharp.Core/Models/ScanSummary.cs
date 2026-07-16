namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Contains all aggregated statistical counts from a completed scan,
    /// used for the pre-scan summary display and the PDF report summary page.
    /// </summary>
    public class ScanSummary
    {
        /// <summary>Gets or sets the overall solution quality letter grade (A-F).</summary>
        public string OverallGrade { get; set; } = "F";
        /// <summary>Gets or sets the numeric overall solution quality score (0-100).</summary>
        public double OverallScore { get; set; }
        public int TotalProjects { get; set; }

        /// <summary>Gets or sets the total number of files that were scanned.</summary>
        public int TotalFilesScanned { get; set; }

        /// <summary>Gets or sets the total number of issues found across all rules.</summary>
        public int TotalIssuesFound { get; set; }

        /// <summary>Gets or sets the count of C# source files (.cs, .aspx.cs, etc.).</summary>
        public int CSharpFiles { get; set; }

        /// <summary>Gets or sets the count of ASP.NET markup files (.aspx, .ascx, .master).</summary>
        public int AspxFiles { get; set; }

        /// <summary>Gets or sets the count of JavaScript files.</summary>
        public int JavaScriptFiles { get; set; }

        /// <summary>Gets or sets the count of CSS files.</summary>
        public int CssFiles { get; set; }

        /// <summary>Gets or sets the count of configuration files (web.config, *.config).</summary>
        public int ConfigFiles { get; set; }

        /// <summary>Gets or sets the count of XML files (.xml, .feature, .elements.xml).</summary>
        public int XmlFiles { get; set; }

        /// <summary>Gets or sets the number of security issues detected.</summary>
        public int SecurityIssues { get; set; }

        /// <summary>Gets or sets the number of performance issues detected.</summary>
        public int PerformanceIssues { get; set; }

        /// <summary>Gets or sets the number of documentation issues detected.</summary>
        public int DocumentationIssues { get; set; }

        /// <summary>Gets or sets the number of naming convention issues detected.</summary>
        public int NamingIssues { get; set; }

        /// <summary>Gets or sets the number of method/class complexity issues detected.</summary>
        public int ComplexityIssues { get; set; }

        /// <summary>Gets or sets the number of dead code issues detected.</summary>
        public int DeadCodeIssues { get; set; }

        /// <summary>Gets or sets the number of ASP.NET WebForms specific issues detected.</summary>
        public int AspNetIssues { get; set; }

        /// <summary>Gets or sets the number of SharePoint specific issues detected.</summary>
        public int SharePointIssues { get; set; }

        /// <summary>Gets or sets the number of JavaScript issues detected.</summary>
        public int JavaScriptIssues { get; set; }

        /// <summary>Gets or sets the number of CSS issues detected.</summary>
        public int CssIssues { get; set; }

        /// <summary>Gets or sets the number of configuration file issues detected.</summary>
        public int ConfigIssues { get; set; }

        /// <summary>Gets or sets the count of suppressed violations.</summary>
        public int SuppressedCount { get; set; }

        /// <summary>Gets or sets the number of distinct duplicate code groups detected.</summary>
        public int DuplicateGroupsCount { get; set; }

        /// <summary>Gets or sets the total number of method locations that are duplicates.</summary>
        public int TotalDuplicateMethodsCount { get; set; }
    }
}
