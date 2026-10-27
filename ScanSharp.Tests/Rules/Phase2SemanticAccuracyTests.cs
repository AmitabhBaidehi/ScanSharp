using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Rules.SharePoint;
using ScanSharp.Core.Scanner;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    /// <summary>
    /// Phase 2 Semantic Accuracy & SharePoint SE Knowledge Validation Test Suite.
    /// Tests Roslyn AST analysis, XML configuration analysis, taint tracking,
    /// and false-positive suppression across SPM010, SPM011, SPM012, SPM014,
    /// SPM020, SPM021, SPM025, SPM032, SPM040, SPM069, SPM070.
    /// </summary>
    public class Phase2SemanticAccuracyTests
    {
        private FileContext CreateCSharpContext(string code, string fileName = "Sample.cs")
        {
            var syntaxTree = CSharpSyntaxTree.ParseText(code, new CSharpParseOptions(LanguageVersion.Latest), path: fileName);
            return new FileContext
            {
                FilePath = "C:\\Project\\" + fileName,
                FileName = fileName,
                ProjectName = "SampleProject",
                FileType = FileTypeTokens.CSharp,
                RawContent = code,
                Lines = code.Split(new[] { "\r\n", "\n", "\r" }, System.StringSplitOptions.None),
                SyntaxTree = syntaxTree
            };
        }

        private FileContext CreateConfigContext(string content, string fileName = "web.config")
        {
            return new FileContext
            {
                FilePath = "C:\\Project\\" + fileName,
                FileName = fileName,
                ProjectName = "SampleProject",
                FileType = FileTypeTokens.Config,
                RawContent = content,
                Lines = content.Split(new[] { "\r\n", "\n", "\r" }, System.StringSplitOptions.None)
            };
        }

        private FileContext CreateJsContext(string content, string fileName = "app.js")
        {
            return new FileContext
            {
                FilePath = "C:\\Project\\" + fileName,
                FileName = fileName,
                ProjectName = "SampleProject",
                FileType = FileTypeTokens.Js,
                RawContent = content,
                Lines = content.Split(new[] { "\r\n", "\n", "\r" }, System.StringSplitOptions.None)
            };
        }

        #region SPM010 — Elevation of Privilege Pattern

        [Fact]
        public void SPM010_AmbientContextLeak_FlaggedAsCriticalConfirmed()
        {
            string code = @"
using Microsoft.SharePoint;
public class SecurityHelper {
    public void Execute() {
        SPSecurity.RunWithElevatedPrivileges(delegate() {
            SPWeb web = SPContext.Current.Web;
            var list = web.Lists[""Documents""];
        });
    }
}";
            var rule = new SPM010ElevationOfPrivilegeRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM010", issues[0].RuleId);
            Assert.Equal(Severity.Critical, issues[0].Severity);
            Assert.Equal("Confirmed", issues[0].Confidence);
            Assert.Equal("AmbientContextLeak", issues[0].FindingSubtype);
        }

        [Fact]
        public void SPM010_UntrustedInputInElevation_FlaggedAsCriticalConfirmed()
        {
            string code = @"
using System.Web;
using Microsoft.SharePoint;
public class ElevationPage : System.Web.UI.Page {
    public void ProcessInput() {
        SPSecurity.RunWithElevatedPrivileges(() => {
            string param = Request.QueryString[""id""];
            DoSomething(param);
        });
    }
}";
            var rule = new SPM010ElevationOfPrivilegeRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal(Severity.Critical, issues[0].Severity);
            Assert.Equal("Confirmed", issues[0].Confidence);
            Assert.Equal("UntrustedInputInElevation", issues[0].FindingSubtype);
        }

        [Fact]
        public void SPM010_ProperSPSiteCreation_FlaggedAsHighReview()
        {
            string code = @"
using Microsoft.SharePoint;
public class ElevationHelper {
    public void Execute(string siteUrl) {
        SPSecurity.RunWithElevatedPrivileges(delegate() {
            using (SPSite site = new SPSite(siteUrl)) {
                using (SPWeb web = site.OpenWeb()) {
                    var list = web.Lists[""Archive""];
                }
            }
        });
    }
}";
            var rule = new SPM010ElevationOfPrivilegeRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal(Severity.Critical, issues[0].Severity);
            Assert.Equal("Review", issues[0].Confidence);
            Assert.Equal("ElevationReview", issues[0].FindingSubtype);
        }

        #endregion

        #region SPM011 — Direct SQL Content DB

        [Fact]
        public void SPM011_DirectContentDbSchemaQuery_FlaggedAsCriticalConfirmed()
        {
            string code = @"
using System.Data.SqlClient;
public class DataAccess {
    public void QuerySharePoint() {
        string query = ""SELECT LeafName, DirName FROM dbo.AllDocs WHERE SiteId = @SiteId"";
        using (var cmd = new SqlCommand(query)) {
            cmd.ExecuteReader();
        }
    }
}";
            var rule = new SPM011DirectContentDbRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM011", issues[0].RuleId);
            Assert.Equal(Severity.Critical, issues[0].Severity);
            Assert.Equal("Confirmed", issues[0].Confidence);
        }

        [Fact]
        public void SPM011_CustomApplicationDatabaseQuery_Suppressed()
        {
            string code = @"
using System.Data.SqlClient;
public class AppRepository {
    public void GetSafetyIncidents() {
        string sql = ""SELECT IncidentId, Title FROM tbl_SafetyReports WHERE CreatedDate > @Date"";
        using (var cmd = new SqlCommand(sql)) {
            cmd.ExecuteReader();
        }
    }
}";
            var rule = new SPM011DirectContentDbRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Empty(issues);
        }

        #endregion

        #region SPM012 — CAML Taint Tracking

        [Fact]
        public void SPM012_UserControlledQueryString_FlaggedAsConfirmed()
        {
            string code = @"
using Microsoft.SharePoint;
using System.Web;
public class SearchPage : System.Web.UI.Page {
    public void RunQuery() {
        SPQuery query = new SPQuery();
        query.Query = ""<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>"" + Request.QueryString[""term""] + ""</Value></Eq></Where>"";
    }
}";
            var rule = new SPM012CamlInjectionRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM012", issues[0].RuleId);
            Assert.Equal("Confirmed", issues[0].Confidence);
            Assert.Equal("UserControlledCamlTaint", issues[0].FindingSubtype);
        }

        [Fact]
        public void SPM012_TrustedConstantConcatenation_Suppressed()
        {
            string code = @"
using Microsoft.SharePoint;
public class QueryBuilder {
    private const string TargetCategory = ""Safety"";
    public void Build() {
        SPQuery query = new SPQuery();
        query.Query = ""<Where><Eq><FieldRef Name='Category'/><Value Type='Text'>"" + TargetCategory + ""</Value></Eq></Where>"";
    }
}";
            var rule = new SPM012CamlInjectionRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Empty(issues);
        }

        #endregion

        #region SPM014 — MachineKey Analysis

        [Fact]
        public void SPM014_WeakSha1AndStaticKeys_FlaggedAsConfirmed()
        {
            string xml = @"<configuration>
  <system.web>
    <machineKey validation=""SHA1"" decryption=""3DES"" validationKey=""C551753B0325187D"" decryptionKey=""8A9BE8FD67AF6979E7D201984E8"" />
  </system.web>
</configuration>";
            var rule = new SPM014MachineKeyRule();
            var issues = rule.Analyze(CreateConfigContext(xml));

            Assert.Single(issues);
            Assert.Equal("SPM014", issues[0].RuleId);
            Assert.Equal("Confirmed", issues[0].Confidence);
            Assert.Equal("HardcodedStaticMachineKey", issues[0].FindingSubtype);
        }

        [Fact]
        public void SPM014_SecureHmacSha256AutoGenerate_Suppressed()
        {
            string xml = @"<configuration>
  <system.web>
    <machineKey validation=""HMACSHA256"" decryption=""AES"" validationKey=""AutoGenerate,IsolateApps"" decryptionKey=""AutoGenerate,IsolateApps"" />
  </system.web>
</configuration>";
            var rule = new SPM014MachineKeyRule();
            var issues = rule.Analyze(CreateConfigContext(xml));

            Assert.Empty(issues);
        }

        #endregion

        #region SPM020 — jQuery Version Analysis

        [Fact]
        public void SPM020_LegacyJQueryReference_Flagged()
        {
            string js = @"
// Load dependencies
var script = document.createElement('script');
script.src = '/_layouts/15/scripts/jquery-1.11.1.min.js';
document.head.appendChild(script);";

            var rule = new SPM020JQueryVersionRule();
            var issues = rule.Analyze(CreateJsContext(js));

            Assert.Single(issues);
            Assert.Equal("SPM020", issues[0].RuleId);
            Assert.Equal(Severity.High, issues[0].Severity);
        }

        #endregion

        #region SPM021 — Deprecated JSOM Subtypes

        [Fact]
        public void SPM021_ScriptLoaderAndModalDialog_DistinguishedSubtypes()
        {
            string js = @"
SP.SOD.executeFunc('sp.js', 'SP.ClientContext', function() {
    var options = { url: '/site/page.aspx' };
    SP.UI.ModalDialog.showModalDialog(options);
});";

            var rule = new SPM021DeprecatedJsomRule();
            var issues = rule.Analyze(CreateJsContext(js));

            Assert.Equal(2, issues.Count);
            Assert.Contains(issues, i => i.FindingSubtype == "LegacyScriptLoader");
            Assert.Contains(issues, i => i.FindingSubtype == "ClassicModalDialog");
        }

        #endregion

        #region SPM025 — Sync CSOM ExecuteQuery

        [Fact]
        public void SPM025_SyncExecuteQueryOnRequestThread_Flagged()
        {
            string code = @"
using Microsoft.SharePoint.Client;
public class MyWebPart {
    public void Page_Load(object sender, System.EventArgs e) {
        using (ClientContext ctx = new ClientContext(""http://site"")) {
            Web web = ctx.Web;
            ctx.Load(web);
            ctx.ExecuteQuery();
        }
    }
}";
            var rule = new SPM025SyncCsomExecuteQueryRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM025", issues[0].RuleId);
            Assert.Equal("HttpRequestContext", issues[0].FindingSubtype);
        }

        #endregion

        #region SPM032 — CAML List View Threshold

        [Fact]
        public void SPM032_UnboundedCamlQuery_FlaggedWithPotentialConfidence()
        {
            string code = @"
using Microsoft.SharePoint;
public class ListQueryService {
    public void LoadItems(SPList list) {
        SPQuery query = new SPQuery();
        query.Query = ""<Where><Eq><FieldRef Name='Status'/><Value Type='Choice'>Open</Value></Eq></Where>"";
        var items = list.GetItems(query);
    }
}";
            var rule = new SPM032UnindexedCamlRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM032", issues[0].RuleId);
            Assert.Equal("UnboundedCamlQuery", issues[0].FindingSubtype);
            Assert.Equal("Potential", issues[0].Confidence);
            Assert.Contains("Static analysis cannot verify target list item count", issues[0].EvidenceNotes);
        }

        #endregion

        #region SPM040 — Authentication Semantics

        [Fact]
        public void SPM040_ClassicWindowsAuthWithoutClaims_Flagged()
        {
            string xml = @"<configuration>
  <system.web>
    <authentication mode=""Windows"" />
  </system.web>
</configuration>";
            var rule = new SPM040AuthenticationSemanticsRule();
            var issues = rule.Analyze(CreateConfigContext(xml));

            Assert.Single(issues);
            Assert.Equal("SPM040", issues[0].RuleId);
            Assert.Equal("ClassicModeWindowsAuth", issues[0].FindingSubtype);
        }

        #endregion

        #region SPM069 — Dangerous Deserialization

        [Fact]
        public void SPM069_BinaryFormatterWithoutBinder_FlaggedAsCriticalConfirmed()
        {
            string code = @"
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
public class CacheService {
    public object Restore(byte[] data) {
        using (var ms = new MemoryStream(data)) {
            var bf = new BinaryFormatter();
            return bf.Deserialize(ms);
        }
    }
}";
            var rule = new SPM069DangerousDeserializationRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM069", issues[0].RuleId);
            Assert.Equal(Severity.Critical, issues[0].Severity);
            Assert.Equal("Confirmed", issues[0].Confidence);
            Assert.Equal("DangerousDeserializerApi", issues[0].FindingSubtype);
            Assert.DoesNotContain("Confirmed remote RCE", issues[0].EvidenceNotes);
        }

        #endregion

        #region SPM070 — XXE XmlDocument Analysis

        [Fact]
        public void SPM070_UnconfiguredXmlDocumentLoad_FlaggedAsConfirmed()
        {
            string code = @"
using System.Xml;
public class XmlProcessor {
    public void LoadDoc(string path) {
        XmlDocument doc = new XmlDocument();
        doc.Load(path);
    }
}";
            var rule = new SPM070XmlParserSecurityRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            Assert.Equal("SPM070", issues[0].RuleId);
            Assert.Equal("Confirmed", issues[0].Confidence);
            Assert.Equal("InsecureXmlDocumentLoad", issues[0].FindingSubtype);
        }

        [Fact]
        public void SPM070_SafeXmlResolverNull_Suppressed()
        {
            string code = @"
using System.Xml;
public class SafeXmlProcessor {
    public void LoadDoc(string path) {
        XmlDocument doc = new XmlDocument();
        doc.XmlResolver = null;
        doc.Load(path);
    }
}";
            var rule = new SPM070XmlParserSecurityRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Empty(issues);
        }

        #endregion

        #region Phase 2.1 — Confidence-Aware Scoring & Taint Regression Tests

        [Fact]
        public void Phase2_1_ScoreEngine_ConfidenceMultipliers_CalculatedAccurately()
        {
            var issues = new List<CodeIssue>
            {
                // Critical + Confirmed: 10.0 * 1.0 = 10.0
                new CodeIssue { RuleId = "SPM010", Severity = Severity.Critical, Confidence = "Confirmed", OperationalImpact = "Security Risk" },
                // Critical + Review: 10.0 * 0.2 = 2.0
                new CodeIssue { RuleId = "SPM010", Severity = Severity.Critical, Confidence = "Review", OperationalImpact = "Security Risk" },
                // High + Potential: 5.0 * 0.4 = 2.0
                new CodeIssue { RuleId = "SPM032", Severity = Severity.High, Confidence = "Potential", OperationalImpact = "Performance / Reliability" },
                // Low + Review: 0.5 * 0.2 = 0.1
                new CodeIssue { RuleId = "SPM053", Severity = Severity.Low, Confidence = "Review", OperationalImpact = "Modernization" },
                // Critical + Migration Blocker: 10.0 * 1.0 = 10.0
                new CodeIssue { RuleId = "SPM001", Severity = Severity.Critical, Confidence = "Confirmed", OperationalImpact = "Migration Blocker" }
            };

            var engine = new ScanSharp.Core.Services.SPMigrationScoreEngine();
            var result = engine.Calculate(issues, totalFilesScanned: 10, totalLOCScanned: 1000);

            // Raw penalties = 10 + 10 + 5 + 0.5 + 10 = 35.5
            Assert.Equal(35.5, result.RawPenaltyPoints);

            // Adjusted penalties = 10.0 + 2.0 + 2.0 + 0.1 + 10.0 = 24.1
            Assert.Equal(24.1, result.ConfidenceAdjustedPenaltyPoints);

            // Blocker count = 1 (SPM001)
            Assert.Equal(1, result.MigrationBlockerCount);
            Assert.True(result.IsMigrationBlocked);
            Assert.Equal("F", result.Grade);
        }

        [Fact]
        public void SPM012_SanitizedWithHtmlEncode_Suppressed()
        {
            string code = @"
using Microsoft.SharePoint;
using Microsoft.SharePoint.Utilities;
public class SafeQueryBuilder {
    public void Build(string userInput) {
        SPQuery query = new SPQuery();
        query.Query = ""<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>"" + SPEncode.HtmlEncode(userInput) + ""</Value></Eq></Where>"";
    }
}";
            var rule = new SPM012CamlInjectionRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Empty(issues);
        }

        [Fact]
        public void SPM012_DerivedIntegerParse_FlaggedAsPotential()
        {
            string code = @"
using Microsoft.SharePoint;
using System.Web;
public class QueryBuilder {
    public void Build(HttpRequest Request) {
        int id = int.Parse(Request.QueryString[""id""]);
        SPQuery query = new SPQuery();
        query.Query = ""<Where><Eq><FieldRef Name='ID'/><Value Type='Integer'>"" + id + ""</Value></Eq></Where>"";
    }
}";
            var rule = new SPM012CamlInjectionRule();
            var issues = rule.Analyze(CreateCSharpContext(code));
            Assert.Single(issues);
            Assert.Equal("SPM012", issues[0].RuleId);
            Assert.Equal("Potential", issues[0].Confidence);
            Assert.Equal("DerivedInputCamlTaint", issues[0].FindingSubtype);
        }

        [Fact]
        public void SPM012_RecommendationText_PreservesXmlCamlDistinction()
        {
            var rule = new SPM012CamlInjectionRule();
            string code = @"
using Microsoft.SharePoint;
using System.Web;
public class QueryBuilder {
    public void Build(HttpRequest Request) {
        string text = Request.QueryString[""txt""];
        SPQuery query = new SPQuery();
        query.Query = ""<Where><Eq><FieldRef Name='Title'/><Value Type='Text'>"" + text + ""</Value></Eq></Where>"";
    }
}";
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Single(issues);
            var issue = issues[0];
            Assert.Contains("SecurityElement.Escape", issue.Recommendation);
            Assert.DoesNotContain("HtmlEncode", issue.Recommendation);
            Assert.Contains("SecurityElement.Escape", issue.SuggestedFix);
        }

        [Fact]
        public void SPM030_FindingSubtypes_DistinguishedCorrectly()
        {
            string code = @"
using Microsoft.SharePoint;
public class Repository {
    private SPSite _cachedSite; // FieldLifetimeReview
    public void OpenSite() {
        SPSite site = new SPSite(""http://site""); // SPSiteUndisposed
        SPWeb web = site.OpenWeb(); // SPWebUndisposed
    }
    public SPWeb CreateWebFactory() {
        SPSite site = new SPSite(""http://site"");
        return site.OpenWeb(); // FactoryReturnReview
    }
}";
            var rule = new SPM030DisposalRule();
            var issues = rule.Analyze(CreateCSharpContext(code));

            Assert.Contains(issues, i => i.FindingSubtype == "SPSiteUndisposed");
            Assert.Contains(issues, i => i.FindingSubtype == "SPWebUndisposed");
            Assert.Contains(issues, i => i.FindingSubtype == "FactoryReturnReview");
            Assert.Contains(issues, i => i.FindingSubtype == "FieldLifetimeReview");
        }

        [Fact]
        public void SPMigrationScoreEngine_PresentationLabeling_Accurate()
        {
            var issues = new List<CodeIssue>
            {
                new CodeIssue { RuleId = "SPM010", Severity = Severity.Critical, Confidence = "Review", OperationalImpact = "Security Risk" },
                new CodeIssue { RuleId = "SPM032", Severity = Severity.High, Confidence = "Potential", OperationalImpact = "Performance / Reliability" }
            };

            var engine = new ScanSharp.Core.Services.SPMigrationScoreEngine();
            var result = engine.Calculate(issues, totalFilesScanned: 10, totalLOCScanned: 1000);

            Assert.Contains("Confidence-Adjusted Static Migration Readiness Indicator", result.GradeDescription);
            Assert.Equal(0, result.MigrationBlockerCount);
            Assert.Equal(2, result.HighRiskCount);
            Assert.Equal(1, result.PotentialCount);
            Assert.Equal(1, result.ReviewCount);
        }

        [Fact]
        public async System.Threading.Tasks.Task SafetyBoard2016_Phase21_FullValidationScan()
        {
            string targetAppRoot = @"E:\Projects\SafetyBoard2016";
            if (!System.IO.Directory.Exists(targetAppRoot)) return;

            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var result = await scanner.ScanSharePointSolutionAsync(targetAppRoot);

            Assert.NotNull(result);
            Assert.Equal(5, result.TotalProjects);
            Assert.Equal(470, result.TotalFilesScanned);

            var scoreEngine = new ScanSharp.Core.Services.SPMigrationScoreEngine();
            var analysis = scoreEngine.Calculate(result.Issues, result.TotalFilesScanned, result.TotalLOCScanned);
            analysis.TotalProjects = result.TotalProjects;
            analysis.Projects = result.Projects;
            analysis.RuleTelemetry = result.RuleTelemetry;

            string outDir = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "..", "..", "artifacts", "validation");
            if (!System.IO.Directory.Exists(outDir)) System.IO.Directory.CreateDirectory(outDir);
            string jsonPath = System.IO.Path.Combine(outDir, "safetyboard-phase21-breakdown.json");

            var exportObj = new
            {
                TotalFilesScanned = analysis.TotalFilesScanned,
                TotalLOCScanned = analysis.TotalLOCScanned,
                TotalProjects = analysis.TotalProjects,
                TotalViolations = analysis.TotalViolations,
                CriticalCount = analysis.CriticalCount,
                HighCount = analysis.HighCount,
                MediumCount = analysis.MediumCount,
                LowCount = analysis.LowCount,
                ConfirmedCount = analysis.ConfirmedCount,
                HighConfidenceCount = analysis.HighConfidenceCount,
                PotentialCount = analysis.PotentialCount,
                ReviewCount = analysis.ReviewCount,
                InformationalConfidenceCount = analysis.InformationalConfidenceCount,
                MigrationBlockerCount = analysis.MigrationBlockerCount,
                RawPenaltyPoints = analysis.RawPenaltyPoints,
                ConfidenceAdjustedPenaltyPoints = analysis.ConfidenceAdjustedPenaltyPoints,
                RawScorePercentage = analysis.RawScorePercentage,
                ConfidenceAdjustedScorePercentage = analysis.ScorePercentage,
                Grade = analysis.Grade,
                GradeDescription = analysis.GradeDescription,
                TotalEstimatedEffortHours = analysis.TotalEstimatedEffortHours,
                RuleBreakdown = analysis.Issues
                    .GroupBy(i => new { i.RuleId, i.Title, Severity = i.Severity.ToString(), i.Confidence, i.FindingSubtype, i.OperationalImpact })
                    .Select(g => new
                    {
                        RuleId = g.Key.RuleId,
                        Title = g.Key.Title,
                        Severity = g.Key.Severity,
                        Confidence = g.Key.Confidence,
                        FindingSubtype = g.Key.FindingSubtype,
                        OperationalImpact = g.Key.OperationalImpact,
                        Count = g.Count()
                    })
                    .OrderBy(r => r.RuleId)
                    .ToList(),
                RepresentativeDataset = analysis.Issues
                    .GroupBy(i => i.RuleId)
                    .SelectMany(g => g.Take(10))
                    .Select(i => new
                    {
                        i.RuleId,
                        i.Title,
                        i.Severity,
                        i.Confidence,
                        i.FindingSubtype,
                        i.FilePath,
                        i.LineNumber,
                        i.ColumnNumber,
                        i.EvidenceNotes,
                        i.SuggestedFix,
                        i.OfficialReference
                    })
                    .ToList()
            };

            System.IO.File.WriteAllText(jsonPath, Newtonsoft.Json.JsonConvert.SerializeObject(exportObj, Newtonsoft.Json.Formatting.Indented));
        }

        #endregion
    }
}
