using ScanSharp.Core.Models;
using ScanSharp.Core.Report;
using ScanSharp.Core.Rules;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ScanSharp.Tests.Scanner
{
    /// <summary>
    /// Integration and unit tests for SharePoint 2016 to SE Migration Analysis Module.
    /// Uses a reference SharePoint 2016 test corpus fixture set covering Critical, High,
    /// Medium, and Low severity migration rules across API Deprecation, Security, Client-Side,
    /// Full-Trust, Branding, Workflow, and Infrastructure.
    /// </summary>
    public class SharePointMigrationScannerTests : IDisposable
    {
        private readonly string _corpusDir;

        public SharePointMigrationScannerTests()
        {
            _corpusDir = Path.Combine(Path.GetTempPath(), "SP2016_Corpus_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_corpusDir);

            BuildSharePoint2016TestCorpus(_corpusDir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_corpusDir))
                    Directory.Delete(_corpusDir, true);
            }
            catch { }
        }

        private void BuildSharePoint2016TestCorpus(string dir)
        {
            // 1. web.config with ACS retirement hazard (SPM005 Critical), Classic NTLM (SPM040 High), EOL Target Framework (SPM018 Medium), TLS 1.1 (SPM044 Critical)
            string webConfig = @"<?xml version=""1.0""?>
<configuration>
  <system.web>
    <compilation debug=""true"" targetFramework=""4.5"" />
    <httpRuntime targetFramework=""4.5"" />
    <authentication mode=""Windows"" />
  </system.web>
  <appSettings>
    <add key=""AuthEndpoint"" value=""https://accesscontrol.windows.net/oauth/v2"" />
    <add key=""SslProtocol"" value=""Tls11"" />
  </appSettings>
</configuration>";
            File.WriteAllText(Path.Combine(dir, "web.config"), webConfig);

            // 2. LegacyService.cs with RunWithElevatedPrivileges (SPM010 Critical), Direct SQL Query (SPM011 Critical), 2010 Workflow (SPM001 High), InfoPath (SPM002 High), Unmanaged SPSite (SPM030 Critical), STSADM (SPM006 Critical)
            string legacyCs = @"
using System;
using Microsoft.SharePoint;
using Microsoft.SharePoint.Workflow;
using Microsoft.Office.InfoPath.Server;

namespace Enterprise.SharePoint.Legacy
{
    public class LegacyService
    {
        public void ProcessData()
        {
            SPSecurity.RunWithElevatedPrivileges(() => {
                string sql = ""SELECT * FROM dbo.AllDocs WHERE SiteId = 1"";
                System.Diagnostics.Process.Start(""stsadm.exe"", ""-o addsolution -filename sol.wsp"");
            });

            SPSite site = new SPSite(""http://sp2016"");
            SPWeb web = site.OpenWeb();

            string isapi = Microsoft.SharePoint.Utilities.SPUtility.GetGenericSetupPath(@""TEMPLATE\LAYOUTS"");
            SPWorkflowEngine engine = null;
        }
    }
}";
            File.WriteAllText(Path.Combine(dir, "LegacyService.cs"), legacyCs);

            // 3. CustomWebPart.ascx with Legacy jQuery 1.12.4 (SPM020 High), SP.SOD (SPM021 Medium), seattle.master (SPM031 Medium), corev15.css (SPM042 Low), /_layouts/15/ (SPM053 Low)
            string customAscx = @"<%@ Control Language=""C#"" AutoEventWireup=""true"" CodeBehind=""CustomWebPart.ascx.cs"" MasterPageFile=""~masterurl/seattle.master"" %>
<link rel=""stylesheet"" href=""/_layouts/15/styles/corev15.css"" />
<script src=""https://code.jquery.com/jquery-1.12.4.js""></script>
<script type=""text/javascript"">
    SP.SOD.executeFunc('sp.js', 'SP.ClientContext', function() {
        console.log('JSOM loaded');
    });
</script>";
            File.WriteAllText(Path.Combine(dir, "CustomWebPart.ascx"), customAscx);

            // 4. PowerShell admin script with Add-PSSnapin (SPM048 Low)
            string adminPs1 = @"Add-PSSnapin Microsoft.SharePoint.PowerShell
Get-SPSite -Limit All";
            File.WriteAllText(Path.Combine(dir, "Deploy.ps1"), adminPs1);
        }

        [Fact]
        public async Task ScanSharePointSolutionAsync_WithCorpus_DetectsCriticalAndHighRules()
        {
            // Arrange
            var scanner = ScannerFactory.CreateSharePointMigrationScanner();

            // Act
            var result = await scanner.ScanSharePointSolutionAsync(_corpusDir);

            // Assert
            Assert.NotNull(result);
            Assert.True(result.TotalFilesScanned >= 3);
            Assert.True(result.TotalViolations > 0);
            Assert.True(result.CriticalCount >= 1, "Should detect Critical rules like ACS, RunWithElevatedPrivileges, Direct SQL Query, STSADM.");
            Assert.Equal("F", result.Grade);
            Assert.True(result.IsMigrationBlocked);
            Assert.True(result.TotalEstimatedEffortHours > 0);

            // Verify specific rule IDs detected across all categories
            var detectedRuleIds = result.Issues.Select(i => i.RuleId).ToList();
            Assert.Contains("SPM001", detectedRuleIds); // 2010 Workflow
            Assert.Contains("SPM002", detectedRuleIds); // InfoPath
            Assert.Contains("SPM005", detectedRuleIds); // ACS Retirement
            Assert.Contains("SPM006", detectedRuleIds); // STSADM Removal
            Assert.Contains("SPM010", detectedRuleIds); // RunWithElevatedPrivileges
            Assert.Contains("SPM011", detectedRuleIds); // Direct SQL Content DB Query
            Assert.Contains("SPM018", detectedRuleIds); // .NET Target Framework < 4.8
            Assert.Contains("SPM020", detectedRuleIds); // Legacy jQuery 1.12.4
            Assert.Contains("SPM021", detectedRuleIds); // Deprecated JSOM
            Assert.Contains("SPM028", detectedRuleIds); // Legacy GenericSetupPath / ISAPI
            Assert.Contains("SPM030", detectedRuleIds); // Unmanaged SPSite
            Assert.Contains("SPM031", detectedRuleIds); // Legacy MasterPage seattle.master
            Assert.Contains("SPM042", detectedRuleIds); // Legacy corev15.css
            Assert.Contains("SPM053", detectedRuleIds); // Hardcoded /_layouts/15/ review
        }

        [Fact]
        public async Task SPMigrationReportAdapter_WithAnalysisResult_ExportsPdfAndExcel()
        {
            // Arrange
            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var result = await scanner.ScanSharePointSolutionAsync(_corpusDir);

            var adapter = new SPMigrationReportAdapter();
            string pdfPath = Path.Combine(_corpusDir, "TestReport.pdf");
            string excelPath = Path.Combine(_corpusDir, "TestReport.xlsx");

            // Act
            adapter.ExportPdfReport(result, pdfPath);
            adapter.ExportExcelReport(result, excelPath);

            // Assert
            Assert.True(File.Exists(pdfPath), "PDF Migration Report file should be generated.");
            Assert.True(new FileInfo(pdfPath).Length > 0);
            Assert.True(File.Exists(excelPath), "Excel Migration Report file should be generated.");
            Assert.True(new FileInfo(excelPath).Length > 0);
        }

        [Theory]
        [InlineData("SPM001")]
        [InlineData("SPM002")]
        [InlineData("SPM003")]
        [InlineData("SPM004")]
        [InlineData("SPM005")]
        [InlineData("SPM006")]
        [InlineData("SPM007")]
        [InlineData("SPM008")]
        [InlineData("SPM009")]
        [InlineData("SPM010")]
        [InlineData("SPM011")]
        [InlineData("SPM012")]
        [InlineData("SPM013")]
        [InlineData("SPM014")]
        [InlineData("SPM015")]
        [InlineData("SPM016")]
        [InlineData("SPM017")]
        [InlineData("SPM018")]
        [InlineData("SPM019")]
        [InlineData("SPM020")]
        [InlineData("SPM021")]
        [InlineData("SPM022")]
        [InlineData("SPM023")]
        [InlineData("SPM024")]
        [InlineData("SPM025")]
        [InlineData("SPM026")]
        [InlineData("SPM027")]
        [InlineData("SPM028")]
        [InlineData("SPM029")]
        [InlineData("SPM030")]
        [InlineData("SPM031")]
        [InlineData("SPM032")]
        [InlineData("SPM033")]
        [InlineData("SPM034")]
        [InlineData("SPM035")]
        [InlineData("SPM036")]
        [InlineData("SPM037")]
        [InlineData("SPM038")]
        [InlineData("SPM039")]
        [InlineData("SPM040")]
        [InlineData("SPM041")]
        [InlineData("SPM042")]
        [InlineData("SPM043")]
        [InlineData("SPM044")]
        [InlineData("SPM045")]
        [InlineData("SPM046")]
        [InlineData("SPM047")]
        [InlineData("SPM048")]
        [InlineData("SPM049")]
        [InlineData("SPM050")]
        [InlineData("SPM051")]
        [InlineData("SPM052")]
        [InlineData("SPM053")]
        [InlineData("SPM054")]
        [InlineData("SPM055")]
        [InlineData("SPM056")]
        [InlineData("SPM057")]
        [InlineData("SPM058")]
        [InlineData("SPM059")]
        [InlineData("SPM060")]
        [InlineData("SPM061")]
        [InlineData("SPM062")]
        [InlineData("SPM063")]
        [InlineData("SPM064")]
        [InlineData("SPM065")]
        [InlineData("SPM066")]
        [InlineData("SPM067")]
        [InlineData("SPM068")]
        [InlineData("SPM069")]
        [InlineData("SPM070")]
        [InlineData("SPM071")]
        [InlineData("SPM072")]
        [InlineData("SPM073")]
        [InlineData("SPM074")]
        [InlineData("SPM075")]
        [InlineData("SPM076")]
        [InlineData("SPM077")]
        [InlineData("SPM078")]
        [InlineData("SPM079")]
        [InlineData("SPM080")]
        public void All80SharePointRules_AreValidAndExecutable(string ruleId)
        {
            string spRulesPath = ScannerFactory.GetSpRulesJsonPath();
            var ruleLoader = new RuleLoader();
            var rules = ruleLoader.LoadAll(spRulesPath);
            var rule = rules.FirstOrDefault(r => r.RuleId.Equals(ruleId, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(rule);
            Assert.True(rule.IsEnabled);
            Assert.Equal(ruleId, rule.RuleId);
            Assert.False(string.IsNullOrWhiteSpace(rule.Description));
        }

        [Theory]
        [InlineData("SPM003", "/_vti_bin/lists.asmx", "elements.xml", FileTypeTokens.Xml)]
        [InlineData("SPM004", "Microsoft.Office.Excel.Server.WebStatus", "ExcelPart.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM007", "PerformancePoint Services Report", "Report.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM008", "AccessServices Data Control", "Control.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM009", "c2wts service", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM012", "<Where>foo + myVar", "Query.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM013", "password = 'Secret123'", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM014", "<machineKey decryptionKey=123", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM015", "CrawlAccount Full Control", "Security.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM016", "Windows Server 2012 R2", "Environment.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM017", "SolutionType=Sandboxed", "manifest.xml", FileTypeTokens.Xml)]
        [InlineData("SPM019", "COMPATIBILITY_LEVEL = 130", "DbScript.sql", "sql")]
        [InlineData("SPM022", "Silverlight.js", "page.aspx", FileTypeTokens.Aspx)]
        [InlineData("SPM023", "classid=clsid:123", "page.aspx", FileTypeTokens.Aspx)]
        [InlineData("SPM024", "ContentEditorWebPart <script src=\"app.js\">", "page.aspx", FileTypeTokens.Aspx)]
        [InlineData("SPM025", "ctx.ExecuteQuery()", "Client.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM026", "'/_vti_bin/ListData.svc'", "script.js", FileTypeTokens.Js)]
        [InlineData("SPM027", "<dependentAssembly> Microsoft.SharePoint", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM029", "class CustomJob : SPJobDefinition", "Job.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM032", "<Query> <Where>x</Where> </Query>", "schema.xml", FileTypeTokens.Xml)]
        [InlineData("SPM033", "class MyReceiver : SPItemEventReceiver { void ItemAdding() }", "Receiver.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM034", "using Microsoft.SharePoint.WebPartPages;", "WebPart.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM035", "SPContext.Current.Web.Dispose()", "Web.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM036", "Microsoft.SharePoint.Client.Runtime, Version=15.0.0.0", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM037", "WorkflowDefinition.xaml", "Project.csproj", FileTypeTokens.Xml)]
        [InlineData("SPM038", "Nintex.Workflow.dll", "Workflow.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM039", "K2.SharePoint.dll", "Workflow.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM040", "<authentication mode=\"Windows\" />", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM041", "MasterPageFile=~masterurl/default.master", "Page.aspx", FileTypeTokens.Aspx)]
        [InlineData("SPM043", "SPColor.spcolor", "Theme.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM044", "value=\"Tls11\"", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM045", "AllowAnonymous = true", "Auth.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM046", "txtPassword.Text = secret", "Login.aspx.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM047", "SPDiagnosticsService.WriteTrace.password", "Log.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM048", "Add-PSSnapin Microsoft.SharePoint.PowerShell", "Deploy.ps1", "ps1")]
        [InlineData("SPM049", "@microsoft/sp-core-library: ~1.4.0", "package.json", "json")]
        [InlineData("SPM050", "ControlVendor", "WebPart.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM051", "Microsoft.ApplicationServer.Caching", "Cache.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM052", "Web.SiteUsers", "UserService.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM053", "'/_layouts/15/", "Asset.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM054", "Item.Versions.DeleteAll()", "VersionHelper.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM055", "WorkflowInteropService", "Workflow.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM056", "<FieldType Type=\"Custom\">", "fldtypes.xml", FileTypeTokens.Xml)]
        [InlineData("SPM057", ": SPPersistedObject", "ConfigObject.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM058", "connectionString=\"Server=sql;Data Source=db;User Id=sa\"", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM059", "SPServiceInstance.Provision()", "Service.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM060", "Microsoft.DuetEnterprise", "Duet.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM061", "<binding name=\"HttpBinding\"><security mode=\"None\" /></binding>", "web.config", FileTypeTokens.Config)]
        [InlineData("SPM062", "SPContentDeploymentJob", "Deployment.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM063", "HttpContext.Current.Session[\"User\"]", "SessionModule.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM064", "SPFarm.Local.Services", "Admin.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM065", "web.Alerts.Add(", "AlertService.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM066", "angular.min.js", "app.js", FileTypeTokens.Js)]
        [InlineData("SPM067", "new MD5CryptoServiceProvider()", "Crypto.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM068", "new DESCryptoServiceProvider()", "Crypto.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM069", "new BinaryFormatter().Deserialize(stream)", "Serialization.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM070", "var doc = new XmlDocument();", "XmlHelper.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM071", "Response.Write(Request.QueryString[\"id\"]);", "Page.aspx.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM072", "var ctx = new ClientContext(url);", "Csom.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM073", "new ClientContext(\"https://sp.contoso.com\")", "Csom.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM074", "ctx.ExecuteQuery();", "Csom.cs", FileTypeTokens.CSharp)]
        [InlineData("SPM075", "jquery.SPServices-2014.02.min.js", "app.js", FileTypeTokens.Js)]
        [InlineData("SPM076", "table2excel.js", "export.js", FileTypeTokens.Js)]
        [InlineData("SPM077", "jquery.sumoselect.min.js", "app.js", FileTypeTokens.Js)]
        [InlineData("SPM078", "moment.min.js", "date.js", FileTypeTokens.Js)]
        [InlineData("SPM079", "knockout-3.5.1.js", "app.js", FileTypeTokens.Js)]
        [InlineData("SPM080", "require.js", "main.js", FileTypeTokens.Js)]
        public void Remaining58SharePointRules_TriggerDetectionOnSyntheticSnippets(string ruleId, string snippet, string fileName, string fileType)
        {
            string spRulesPath = ScannerFactory.GetSpRulesJsonPath();
            var ruleLoader = new RuleLoader();
            var rules = ruleLoader.LoadAll(spRulesPath);

            var rule = rules.FirstOrDefault(r => r.RuleId.Equals(ruleId, StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(rule);

            var context = new FileContext
            {
                FilePath = "C:\\Solution\\" + fileName,
                FileName = fileName,
                RawContent = snippet,
                Lines = new[] { snippet },
                FileType = fileType
            };

            var issues = rule.Analyze(context);
            Assert.True(issues.Count > 0, $"Rule {ruleId} should trigger detection on file '{fileName}' ({fileType}) with snippet '{snippet}'");
            Assert.Contains(ruleId, issues.Select(i => i.RuleId));
        }

        [Fact]
        public void SPM048_WithFileTypeGating_DoesNotFireOnCSharpComments()
        {
            string spRulesPath = ScannerFactory.GetSpRulesJsonPath();
            var ruleLoader = new RuleLoader();
            var rules = ruleLoader.LoadAll(spRulesPath);

            var spm048Rule = rules.FirstOrDefault(r => r.RuleId.Equals("SPM048", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(spm048Rule);

            string csCommentSnippet = "// Legacy Migration Note: Formerly executed: Add-PSSnapin Microsoft.SharePoint.PowerShell";
            var csContext = new FileContext
            {
                FilePath = "C:\\Solution\\SharePointHelper.cs",
                FileName = "SharePointHelper.cs",
                RawContent = csCommentSnippet,
                Lines = new[] { csCommentSnippet },
                FileType = FileTypeTokens.CSharp
            };

            // AppliesTo should return false for CSharp file type because SPM048 is gated to ps1/psm1
            bool applies = spm048Rule.AppliesTo(csContext.FileType);
            Assert.False(applies, "SPM048 should NOT apply to C# file types after file-type gating.");
        }

        [Fact]
        public async Task SharePointMigrationScan_NeverContainsCoreRuleIds()
        {
            var scanner = ScannerFactory.CreateSharePointMigrationScanner();
            var result = await scanner.ScanSharePointSolutionAsync(_corpusDir);

            Assert.NotNull(result);
            Assert.NotEmpty(result.Issues);

            var leakedCoreIssues = result.Issues.Where(i => i.RuleId.StartsWith("CR", StringComparison.OrdinalIgnoreCase) ||
                                                           i.RuleId.StartsWith("SR", StringComparison.OrdinalIgnoreCase)).ToList();

            Assert.Empty(leakedCoreIssues);
        }

        [Fact]
        public async Task CoreScan_NeverContainsSPMRuleIds()
        {
            var defaultScanner = ScannerFactory.CreateDefault();
            var solutionModel = await defaultScanner.ScanFolderAsync(_corpusDir);
            var result = await defaultScanner.ScanAsync(solutionModel, null);

            Assert.NotNull(result);
            Assert.NotEmpty(result.Issues);

            var leakedSpmIssues = result.Issues.Where(i => i.RuleId.StartsWith("SPM", StringComparison.OrdinalIgnoreCase)).ToList();

            Assert.Empty(leakedSpmIssues);
        }

        [Fact]
        public void SPM037_XamlWorkflowFile_TriggersRule()
        {
            string spRulesPath = ScannerFactory.GetSpRulesJsonPath();
            var rules = new RuleLoader().LoadAll(spRulesPath);
            var rule = rules.FirstOrDefault(r => r.RuleId.Equals("SPM037", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(rule);

            string xamlContent = "<Activity mc:Ignorable=\"sap sap2010\" x:Class=\"Workflow1\" xmlns=\"http://schemas.microsoft.com/netfx/2009/xaml/activities\"></Activity>";
            var context = new FileContext
            {
                FilePath = "C:\\Solution\\Workflow1.xaml",
                FileName = "Workflow1.xaml",
                RawContent = xamlContent,
                Lines = new[] { xamlContent },
                FileType = "xaml"
            };

            var issues = rule.Analyze(context);
            Assert.NotEmpty(issues);
            Assert.Equal("SPM037", issues[0].RuleId);
        }

        [Fact]
        public void SPM056_MultiLineFieldTypeTag_TriggersRule()
        {
            string spRulesPath = ScannerFactory.GetSpRulesJsonPath();
            var rules = new RuleLoader().LoadAll(spRulesPath);
            var rule = rules.FirstOrDefault(r => r.RuleId.Equals("SPM056", StringComparison.OrdinalIgnoreCase));
            Assert.NotNull(rule);

            string multilineXml = "<FieldType\n  Type=\"CustomField\"\n  Name=\"MyCustomField\">\n</FieldType>";
            var context = new FileContext
            {
                FilePath = "C:\\Solution\\fldtypes_custom.xml",
                FileName = "fldtypes_custom.xml",
                RawContent = multilineXml,
                Lines = multilineXml.Split('\n'),
                FileType = FileTypeTokens.Xml
            };

            var issues = rule.Analyze(context);
            Assert.NotEmpty(issues);
            Assert.Equal("SPM056", issues[0].RuleId);
        }
    }
}
