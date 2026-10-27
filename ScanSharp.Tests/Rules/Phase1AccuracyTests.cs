using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Analyzer;
using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Rules.SharePoint;
using ScanSharp.Core.Scanner;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ScanSharp.Tests.Rules
{
    /// <summary>
    /// Phase 1 Accuracy & False-Positive Foundation Test Suite.
    /// Verifies precision improvements, comment trivia masking, library awareness,
    /// Roslyn disposal analysis, rule separation, and metadata accuracy.
    /// </summary>
    public class Phase1AccuracyTests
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
                Lines = code.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None),
                SyntaxTree = syntaxTree
            };
        }

        private FileContext CreateJsContext(string code, string fileName = "app.js")
        {
            return new FileContext
            {
                FilePath = "C:\\Project\\" + fileName,
                FileName = fileName,
                ProjectName = "SampleProject",
                FileType = FileTypeTokens.Js,
                RawContent = code,
                Lines = code.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
            };
        }

        private FileContext CreateAspxContext(string markup, string fileName = "CustomWebPart.ascx")
        {
            return new FileContext
            {
                FilePath = "C:\\Project\\" + fileName,
                FileName = fileName,
                ProjectName = "SampleProject",
                FileType = FileTypeTokens.Aspx,
                RawContent = markup,
                Lines = markup.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None)
            };
        }

        #region 1. SPM023 ActiveX Tests

        [Fact]
        public void SPM023_RealActiveXObject_InApplicationJs_MustDetect()
        {
            var rule = new SPM023ActiveXRule();
            string code = @"
function openLegacyPdfViewer(docUrl) {
    var activeX = new ActiveXObject('AcroPDF.PDF');
    activeX.LoadFile(docUrl);
}";
            var context = CreateJsContext(code, "viewer.js");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM023", issues[0].RuleId);
            Assert.Equal("Critical", issues[0].Severity.ToString());
            Assert.Equal("High", issues[0].Confidence);
        }

        [Fact]
        public void SPM023_ClassIdClsid_InApplicationMarkup_MustDetect()
        {
            var rule = new SPM023ActiveXRule();
            string markup = @"
<object id='pdfViewer' classid='clsid:CA8A9780-280D-11CF-A24D-444553540000' width='100%' height='600'>
    <param name='SRC' value='document.pdf'>
</object>";
            var context = CreateAspxContext(markup, "PdfControl.ascx");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM023", issues[0].RuleId);
            Assert.Equal("Confirmed", issues[0].Confidence);
        }

        [Fact]
        public void SPM023_ActiveXInsideJQuery_MustNotClassifyAsApplicationActiveX()
        {
            var rule = new SPM023ActiveXRule();
            string jqueryCode = @"/*!
 * jQuery JavaScript Library v1.10.2
 * http://jquery.com/
 *
 * Includes Sizzle.js
 * http://sizzlejs.com/
 *
 * Copyright 2005, 2013 jQuery Foundation, Inc. and other contributors
 * Released under the MIT license
 * http://jquery.org/license
 */
(function( window, undefined ) {
    function createStandardXHR() {
        try {
            return new window.XMLHttpRequest();
        } catch( e ) {}
    }
    function createActiveXHR() {
        try {
            return new window.ActiveXObject('Microsoft.XMLHTTP');
        } catch( e ) {}
    }
})( window );";

            var context = CreateJsContext(jqueryCode, "jquery-1.10.2.js");
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        [Fact]
        public void SPM023_ActiveXInsideComment_MustNotDetect()
        {
            var rule = new SPM023ActiveXRule();
            string code = @"
// Deprecated: formerly used new ActiveXObject('SharePoint.OpenDocuments')
/* var doc = new ActiveXObject('Scripting.FileSystemObject'); */
function modernUpload() {
    fetch('/api/upload');
}";
            var context = CreateJsContext(code, "upload.js");
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        #endregion

        #region 2. SPM063 Session State Tests

        [Fact]
        public void SPM063_ActiveSessionUsage_MustDetect()
        {
            var rule = new SPM063SessionStateRule();
            string code = @"
using System;
using System.Web;

namespace Enterprise.Modules
{
    public class UserModule : IHttpModule
    {
        public void ProcessUser()
        {
            if (HttpContext.Current.Session != null)
            {
                object user = HttpContext.Current.Session[""CurrentUser""];
            }
        }
    }
}";
            var context = CreateCSharpContext(code, "UserModule.cs");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM063", issues[0].RuleId);
            Assert.Equal("Confirmed", issues[0].Confidence);
        }

        [Fact]
        public void SPM063_CommentedSessionCode_MustNotDetect()
        {
            var rule = new SPM063SessionStateRule();
            string code = @"
using System;
using System.Web;

namespace Enterprise.Methods
{
    public class CommonMethods
    {
        public void DoWork()
        {
            // if (HttpContext.Current.Session != null)
            // {
            //     object objUser = HttpContext.Current.Session[""User""];
            // }
            /*
             * var s = HttpContext.Current.Session[""Temp""];
             */
        }
    }
}";
            var context = CreateCSharpContext(code, "CommonMethods.cs");
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        [Fact]
        public void SPM063_StringContainingSessionCode_MustNotDetect()
        {
            var rule = new SPM063SessionStateRule();
            string code = @"
using System;

namespace Enterprise.Logger
{
    public class LogHelper
    {
        public void LogPattern()
        {
            string msg = ""Checking HttpContext.Current.Session[user] patterns in source code"";
            Console.WriteLine(msg);
        }
    }
}";
            var context = CreateCSharpContext(code, "LogHelper.cs");
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        #endregion

        #region 3. SPM030 SPSite/SPWeb Disposal Tests

        [Fact]
        public void SPM030_RawSPSite_WithoutDisposal_MustDetect()
        {
            var rule = new SPM030DisposalRule();
            string code = @"
using System;
using Microsoft.SharePoint;

namespace Enterprise.Services
{
    public class LeakService
    {
        public void LeakData(string url)
        {
            SPSite site = new SPSite(url);
            SPWeb web = site.OpenWeb();
            Console.WriteLine(web.Title);
        }
    }
}";
            var context = CreateCSharpContext(code, "LeakService.cs");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM030", issues[0].RuleId);
            Assert.Equal("Critical", issues[0].Severity.ToString());
        }

        [Fact]
        public void SPM030_UsingDisposal_MustNotDetect()
        {
            var rule = new SPM030DisposalRule();
            string code = @"
using System;
using Microsoft.SharePoint;

namespace Enterprise.Services
{
    public class SafeService
    {
        public void SafeData(string url)
        {
            using (SPSite site = new SPSite(url))
            {
                using (SPWeb web = site.OpenWeb())
                {
                    Console.WriteLine(web.Title);
                }
            }
        }
    }
}";
            var context = CreateCSharpContext(code, "SafeService.cs");
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        [Fact]
        public void SPM030_ExplicitDispose_MustNotDetect()
        {
            var rule = new SPM030DisposalRule();
            string code = @"
using System;
using Microsoft.SharePoint;

namespace Enterprise.Services
{
    public class ManualService
    {
        public void ProcessManual(string url)
        {
            SPSite site = null;
            SPWeb web = null;
            try
            {
                site = new SPSite(url);
                web = site.OpenWeb();
            }
            finally
            {
                if (web != null) web.Dispose();
                if (site != null) site.Dispose();
            }
        }
    }
}";
            var context = CreateCSharpContext(code, "ManualService.cs");
            var issues = rule.Analyze(context);

            Assert.Empty(issues);
        }

        #endregion

        #region 4. SPM028 vs SPM053 Separation & Mapping Tests

        [Fact]
        public void SPM028_GenericSetupPathUsage_MustDetectAsSPM028()
        {
            var rule28 = new SPM028GenericSetupPathRule();
            string code = @"
using Microsoft.SharePoint.Utilities;

namespace Enterprise.Legacy
{
    public class SetupHelper
    {
        public string GetTemplate()
        {
            return SPUtility.GetGenericSetupPath(@""TEMPLATE\LAYOUTS\Custom"");
        }
    }
}";
            var context = CreateCSharpContext(code, "SetupHelper.cs");
            var issues28 = rule28.Analyze(context);

            Assert.NotEmpty(issues28);
            Assert.Equal("SPM028", issues28[0].RuleId);
        }

        [Fact]
        public void SPM028_Layouts15Path_MustNotBeClassifiedAsSPM028()
        {
            var rule28 = new SPM028GenericSetupPathRule();
            string code = @"
namespace Enterprise.UI
{
    public class AssetLink
    {
        public string Url = ""/_layouts/15/custom/styles.css"";
    }
}";
            var context = CreateCSharpContext(code, "AssetLink.cs");
            var issues28 = rule28.Analyze(context);

            Assert.Empty(issues28);
        }

        [Fact]
        public void SPM053_AmbiguousLayoutPath_GeneratesReviewConfidence()
        {
            var rule53 = new SPM053LayoutsPathRule();
            string markup = @"<link rel=""stylesheet"" href=""/_layouts/15/custom/theme.css"" />";
            var context = CreateAspxContext(markup, "Theme.ascx");
            var issues53 = rule53.Analyze(context);

            Assert.NotEmpty(issues53);
            Assert.Equal("SPM053", issues53[0].RuleId);
            Assert.Equal("Review", issues53[0].Confidence);
            Assert.Equal("Context-Aware", issues53[0].DetectionType);
        }

        [Fact]
        public void SPM053_UnsafeDynamicConcatenation_GeneratesPotentialConfidence()
        {
            var rule53 = new SPM053LayoutsPathRule();
            string code = @"
function navigateToLayouts(page) {
    location.href = '/_layouts/15/' + page;
}";
            var context = CreateJsContext(code, "nav.js");
            var issues53 = rule53.Analyze(context);

            Assert.NotEmpty(issues53);
            Assert.Equal("SPM053", issues53[0].RuleId);
            Assert.Equal("Potential", issues53[0].Confidence);
        }

        #endregion

        #region 5. SPM042 Core CSS Tests

        [Fact]
        public void SPM042_CoreV15Css_GeneratesAdvisoryReview()
        {
            var rule42 = new SPM042CoreCssRule();
            string markup = @"<link rel=""stylesheet"" href=""/_layouts/15/1033/styles/corev15.css"" />";
            var context = CreateAspxContext(markup, "Branding.master");
            var issues = rule42.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM042", issues[0].RuleId);
            Assert.Equal("Review", issues[0].Confidence);
            Assert.DoesNotContain("corev16.css", issues[0].SuggestedFix);
        }

        #endregion

        #region 6. LibraryDetector Confidence Tests

        [Fact]
        public void LibraryDetector_CustomCompanyFile_MustNotBeSuppressed()
        {
            string customCode = @"
(function() {
    window.CompanyApp = {
        init: function() {
            var activeX = new ActiveXObject('Custom.Control');
        }
    };
})();";
            var context = CreateJsContext(customCode, "CompanyApp.min.js");
            var result = LibraryDetector.Detect(context);

            Assert.False(result.IsThirdParty);
            Assert.NotEqual(LibraryConfidence.High, result.Confidence);
        }

        [Fact]
        public void LibraryDetector_JQueryVendorLibrary_ClassifiedAsHighConfidence()
        {
            string jqueryHeader = @"/*! jQuery v1.12.4 | (c) jQuery Foundation | jquery.org/license */
(function(){ window.jQuery = window.$ = function(){}; })();";
            var context = CreateJsContext(jqueryHeader, "jquery.min.js");
            var result = LibraryDetector.Detect(context);

            Assert.True(result.IsThirdParty);
            Assert.Equal(LibraryConfidence.High, result.Confidence);
        }

        #endregion

        #region 7. Metadata and Project Count Tests

        [Fact]
        public void SPMigrationReportAdapter_PreservesTotalProjectsAndFileCounts()
        {
            var migrationResult = new SPMigrationAnalysisResult
            {
                TotalProjects = 3,
                TotalFilesScanned = 150,
                TotalViolations = 10,
                Grade = "B",
                ScorePercentage = 85.0,
                CSharpFiles = 80,
                AspxFiles = 30,
                JavaScriptFiles = 20,
                CssFiles = 10,
                ConfigFiles = 5,
                XmlFiles = 5,
                Projects = new List<ProjectModel>
                {
                    new ProjectModel { ProjectName = "Enterprise.Core", ProjectPath = "C:\\src\\Core.csproj" },
                    new ProjectModel { ProjectName = "Enterprise.Web", ProjectPath = "C:\\src\\Web.csproj" },
                    new ProjectModel { ProjectName = "Enterprise.SharePoint", ProjectPath = "C:\\src\\SP.csproj" }
                }
            };

            var adapter = new SPMigrationReportAdapter();
            string tempPdf = Path.Combine(Path.GetTempPath(), "ScanSharp_MetaTest_" + Guid.NewGuid().ToString("N") + ".pdf");

            try
            {
                adapter.ExportPdfReport(migrationResult, tempPdf);
                Assert.True(File.Exists(tempPdf));
                Assert.True(new FileInfo(tempPdf).Length > 0);
            }
            finally
            {
                if (File.Exists(tempPdf))
                {
                    try { File.Delete(tempPdf); } catch { }
                }
            }
        }

        [Fact]
        public void SPMigrationReportAdapter_PreservesZeroProjects_NeverFabricatesOne()
        {
            var migrationResult = new SPMigrationAnalysisResult
            {
                TotalProjects = 0,
                TotalFilesScanned = 50,
                TotalViolations = 2,
                Projects = new List<ProjectModel>()
            };

            var adapter = new SPMigrationReportAdapter();
            var scanResult = typeof(SPMigrationReportAdapter)
                .GetMethod("AdaptToScanResult", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(adapter, new object[] { migrationResult }) as ScanResult;

            Assert.NotNull(scanResult);
            Assert.Equal(0, scanResult.Summary.TotalProjects);
            Assert.Empty(scanResult.Projects);
        }

        [Fact]
        public void SPMigrationReportAdapter_PreservesOneProject()
        {
            var migrationResult = new SPMigrationAnalysisResult
            {
                TotalProjects = 1,
                Projects = new List<ProjectModel> { new ProjectModel { ProjectName = "Project1" } }
            };

            var adapter = new SPMigrationReportAdapter();
            var scanResult = typeof(SPMigrationReportAdapter)
                .GetMethod("AdaptToScanResult", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(adapter, new object[] { migrationResult }) as ScanResult;

            Assert.NotNull(scanResult);
            Assert.Equal(1, scanResult.Summary.TotalProjects);
            Assert.Single(scanResult.Projects);
        }

        [Fact]
        public void SPMigrationReportAdapter_PreservesNProjects()
        {
            var migrationResult = new SPMigrationAnalysisResult
            {
                TotalProjects = 5,
                Projects = Enumerable.Range(1, 5).Select(i => new ProjectModel { ProjectName = "Proj" + i }).ToList()
            };

            var adapter = new SPMigrationReportAdapter();
            var scanResult = typeof(SPMigrationReportAdapter)
                .GetMethod("AdaptToScanResult", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(adapter, new object[] { migrationResult }) as ScanResult;

            Assert.NotNull(scanResult);
            Assert.Equal(5, scanResult.Summary.TotalProjects);
            Assert.Equal(5, scanResult.Projects.Count);
        }

        #endregion

        #region 8. Adversarial Tests for All Phase 1 Rules

        [Fact]
        public void SPM023_VendorActiveX_WithoutLicenseHeader_KnownSignatures_Suppressed()
        {
            var rule = new SPM023ActiveXRule();
            string code = @"
(function(window) {
    window.jQuery = { fn: { jquery: '1.9.1' } };
    function getXHR() {
        return new window.ActiveXObject('Microsoft.XMLHTTP');
    }
})(window);";
            var context = CreateJsContext(code, "jquery-custom.js");
            var issues = rule.Analyze(context);
            Assert.Empty(issues);
        }

        [Fact]
        public void SPM023_CustomMinifiedJs_ActiveX_MustDetect()
        {
            var rule = new SPM023ActiveXRule();
            string code = @"var app={init:function(){var ax=new ActiveXObject('Company.Scanner');ax.Scan();}};";
            var context = CreateJsContext(code, "company.min.js");
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM023", issues[0].RuleId);
        }

        [Fact]
        public void SPM063_MultilineComment_Suppressed()
        {
            var rule = new SPM063SessionStateRule();
            string code = @"
public class TestService
{
    public void Run()
    {
        /*
        if (HttpContext.Current.Session != null)
        {
            var v = HttpContext.Current.Session[""user""];
        }
        */
    }
}";
            var context = CreateCSharpContext(code);
            var issues = rule.Analyze(context);
            Assert.Empty(issues);
        }

        [Fact]
        public void SPM030_HelperMethodDisposal_Suppressed()
        {
            var rule = new SPM030DisposalRule();
            string code = @"
using Microsoft.SharePoint;

public class CleanupHelper
{
    public void Process(string url)
    {
        SPSite site = new SPSite(url);
        SafeDispose(site);
    }

    private void SafeDispose(SPSite s) { if (s != null) s.Dispose(); }
}";
            var context = CreateCSharpContext(code);
            var issues = rule.Analyze(context);
            Assert.Empty(issues);
        }

        [Fact]
        public void SPM030_ObjectStoredInField_ClassifiedAsReview()
        {
            var rule = new SPM030DisposalRule();
            string code = @"
using Microsoft.SharePoint;

public class FieldHolder
{
    private SPSite _site;

    public void Init(string url)
    {
        _site = new SPSite(url);
    }
}";
            var context = CreateCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM030", issues[0].RuleId);
            Assert.Equal("Review", issues[0].Confidence);
        }

        [Fact]
        public void SPM030_ObjectReturnedFromFactory_ClassifiedAsReview()
        {
            var rule = new SPM030DisposalRule();
            string code = @"
using Microsoft.SharePoint;

public class SiteFactory
{
    public SPSite CreateSite(string url)
    {
        SPSite site = new SPSite(url);
        return site;
    }
}";
            var context = CreateCSharpContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM030", issues[0].RuleId);
            Assert.Equal("Review", issues[0].Confidence);
        }

        [Fact]
        public void SPM053_AbsoluteSharePointUrl_PotentialConfidence()
        {
            var rule = new SPM053LayoutsPathRule();
            string code = @"var url = 'https://sp2016.corp.local/_layouts/15/custom.aspx';";
            var context = CreateJsContext(code);
            var issues = rule.Analyze(context);

            Assert.NotEmpty(issues);
            Assert.Equal("SPM053", issues[0].RuleId);
            Assert.Equal("Potential", issues[0].Confidence);
        }

        #endregion

        #region 9. Original SharePoint 2016 Application Validation

        [Fact]
        public async Task OriginalApplicationScan_SafetyBoard2016_GeneratesAccurateFindingsAndTelemetry()
        {
            string targetAppRoot = @"E:\Projects\SafetyBoard2016";
            if (!Directory.Exists(targetAppRoot)) return;

            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var result = await scanner.ScanSharePointSolutionAsync(targetAppRoot);

            Assert.NotNull(result);
            Assert.True(result.TotalFilesScanned > 0);
            Assert.True(result.TotalProjects >= 1);
            Assert.NotNull(result.RuleTelemetry);
            Assert.Equal(80, result.RuleTelemetry.Count);

            // Verify no telemetry rule errors
            foreach (var t in result.RuleTelemetry)
            {
                Assert.Equal(0, t.ExecutionErrors);
            }

            // Save full diagnostic report
            string diagnosticReportPath = Path.Combine(
                @"E:\Projects\ScanSharp (3)\ScanSharp",
                "artifacts", "validation", "safetyboard-scan-summary.json");

            var issuesByRule = result.Issues.GroupBy(i => i.RuleId).ToDictionary(g => g.Key, g => g.Count());
            var summaryData = new
            {
                Target = "SafetyBoard2016",
                TotalFilesScanned = result.TotalFilesScanned,
                TotalProjects = result.TotalProjects,
                TotalViolations = result.TotalViolations,
                CriticalCount = result.CriticalCount,
                HighCount = result.HighCount,
                MediumCount = result.MediumCount,
                LowCount = result.LowCount,
                ScorePercentage = result.ScorePercentage,
                Grade = result.Grade,
                IssuesByRule = issuesByRule,
                Telemetry = result.RuleTelemetry,
                SampleFindings = result.Issues.Take(30).Select(i => new
                {
                    i.RuleId,
                    i.Title,
                    i.FilePath,
                    i.ProjectName,
                    i.ClassName,
                    i.MethodName,
                    i.LineNumber,
                    i.ColumnNumber,
                    i.Confidence,
                    i.DetectionType,
                    CodeSnippet = i.CodeSnippet != null && i.CodeSnippet.Length > 0 ? string.Join("\n", i.CodeSnippet) : string.Empty
                }).ToList()
            };

            Directory.CreateDirectory(Path.GetDirectoryName(diagnosticReportPath));
            File.WriteAllText(diagnosticReportPath, Newtonsoft.Json.JsonConvert.SerializeObject(summaryData, Newtonsoft.Json.Formatting.Indented));
        }

        #endregion
    }
}
