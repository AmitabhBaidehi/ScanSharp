using Xunit;
using ScanSharp.Core.Report;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ScanSharp.Tests.Report
{
    public class RuleInventoryExcelServiceTests
    {
        [Fact]
        public void ExportRulesToExcel_CreatesValidSpreadsheet()
        {
            string tempExcelFile = Path.Combine(Path.GetTempPath(), "Test_Rules_Export_" + Guid.NewGuid() + ".xlsx");
            try
            {
                var rules = new List<RuleInventoryItem>
                {
                    new RuleInventoryItem { RuleId = "CR001", RuleType = "Code", Category = "Documentation", Severity = "Medium", IsEnabled = true, Description = "XML Comments required" },
                    new RuleInventoryItem { RuleId = "SR001", RuleType = "SQL", Category = "Performance", Severity = "Warning", IsEnabled = true, Description = "Avoid SELECT *" }
                };

                RuleInventoryExcelService.ExportRulesToExcel(tempExcelFile, rules);

                Assert.True(File.Exists(tempExcelFile));
                FileInfo fi = new FileInfo(tempExcelFile);
                Assert.True(fi.Length > 0);
            }
            finally
            {
                if (File.Exists(tempExcelFile)) try { File.Delete(tempExcelFile); } catch { }
            }
        }

        [Fact]
        public void ImportRulesFromExcel_UpdatesExistingAddsNewAndDiscoversCategories()
        {
            string tempExcelFile = Path.Combine(Path.GetTempPath(), "Test_Rules_Import_" + Guid.NewGuid() + ".xlsx");
            try
            {
                var initialRules = new List<RuleInventoryItem>
                {
                    new RuleInventoryItem { RuleId = "CR001", RuleType = "Code", Category = "Documentation", Severity = "Medium", IsEnabled = true, Description = "Old Description" },
                    new RuleInventoryItem { RuleId = "CR002", RuleType = "Code", Category = "Naming", Severity = "Low", IsEnabled = true, Description = "Param names" }
                };

                // Create updated list for re-export (simulating QA edits in Excel)
                var editedRulesInExcel = new List<RuleInventoryItem>
                {
                    new RuleInventoryItem { RuleId = "CR001", RuleType = "Code", Category = "Documentation", Severity = "Critical", IsEnabled = true, Description = "Updated XML Description" },
                    new RuleInventoryItem { RuleId = "CR105", RuleType = "Code", Category = "CloudSecurity", Severity = "High", IsEnabled = true, Description = "New Cloud Rule" } // Added rule with new category!
                    // CR002 is omitted to simulate deletion in Excel
                };

                RuleInventoryExcelService.ExportRulesToExcel(tempExcelFile, editedRulesInExcel);

                // Import back and verify diff & merge logic
                var result = RuleInventoryExcelService.ImportRulesFromExcel(tempExcelFile, initialRules);

                Assert.Equal(3, result.TotalImported);
                Assert.Equal(1, result.UpdatedCount);
                Assert.Equal(1, result.AddedCount);
                Assert.Equal(1, result.RemovedOrDisabledCount); // CR002 marked disabled
                Assert.Contains("CloudSecurity", result.NewCategories);

                var updatedCR001 = result.FinalRules.FirstOrDefault(r => r.RuleId == "CR001");
                Assert.NotNull(updatedCR001);
                Assert.Equal("Critical", updatedCR001.Severity);
                Assert.Equal("Updated XML Description", updatedCR001.Description);

                var newCR105 = result.FinalRules.FirstOrDefault(r => r.RuleId == "CR105");
                Assert.NotNull(newCR105);
                Assert.Equal("CloudSecurity", newCR105.Category);

                var disabledCR002 = result.FinalRules.FirstOrDefault(r => r.RuleId == "CR002");
                Assert.NotNull(disabledCR002);
                Assert.False(disabledCR002.IsEnabled);
            }
            finally
            {
                if (File.Exists(tempExcelFile)) try { File.Delete(tempExcelFile); } catch { }
            }
        }
    }
}
