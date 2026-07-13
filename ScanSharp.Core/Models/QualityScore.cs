using System.Collections.Generic;

namespace ScanSharp.Core.Models
{
    /// <summary>
    /// Holds the calculated quality score for the scanned solution, broken down
    /// by project and expressed as a letter grade and descriptive label.
    /// The overall score is a weighted average across all issues by severity.
    /// </summary>
    public class QualityScore
    {
        /// <summary>
        /// Gets or sets the overall solution quality score from 0.0 to 100.0.
        /// Calculated as: 100 - (weighted issue penalty / total file count).
        /// </summary>
        public double OverallScore { get; set; }

        /// <summary>Gets or sets the per-project scores keyed by project name.</summary>
        public Dictionary<string, double> ProjectScores { get; set; } = new Dictionary<string, double>();

        /// <summary>
        /// Gets the letter grade corresponding to the overall score.
        /// A=90+, B=80+, C=70+, D=60+, F=below 60.
        /// </summary>
        public string Grade
        {
            get
            {
                if (OverallScore >= 90) return "A";
                if (OverallScore >= 80) return "B";
                if (OverallScore >= 70) return "C";
                if (OverallScore >= 60) return "D";
                return "F";
            }
        }

        /// <summary>
        /// Gets a human-readable label describing the quality level.
        /// </summary>
        public string Label
        {
            get
            {
                if (OverallScore >= 90) return "Excellent";
                if (OverallScore >= 80) return "Good";
                if (OverallScore >= 70) return "Acceptable";
                if (OverallScore >= 60) return "Needs Improvement";
                return "Critical";
            }
        }
    }
}
