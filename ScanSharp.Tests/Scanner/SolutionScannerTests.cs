using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace ScanSharp.Tests.Scanner
{
    /// <summary>
    /// Integration tests for SolutionScanner.ScanFolderAsync.
    /// Uses real temp directories with dummy files to validate discovery logic.
    /// </summary>
    public class SolutionScannerTests : IDisposable
    {
        private readonly string _tempDir;

        public SolutionScannerTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "ScanSharpTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, true);
            }
            catch { /* cleanup best-effort */ }
        }

        [Fact]
        public async Task ScanFolderAsync_WithDummyCsFile_ReturnsSolutionModel()
        {
            // Arrange — create a dummy .cs file in temp dir
            var csContent = @"
using System;
public class HelloWorld
{
    public static void Main()
    {
        Console.WriteLine(""Hello"");
    }
}";
            File.WriteAllText(Path.Combine(_tempDir, "Program.cs"), csContent);

            var scanner = ScannerFactory.CreateDefault();

            // Act
            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);

            // Assert
            Assert.NotNull(solution);
            Assert.NotNull(solution.SolutionName);
            Assert.True(solution.Projects.Count > 0, "Should discover at least one project.");
            Assert.True(solution.TotalFileCount > 0, "Should find at least the dummy .cs file.");
        }

        [Fact]
        public async Task ScanFolderAsync_DetectsMultipleFileTypes()
        {
            // Arrange — create multiple file types
            File.WriteAllText(Path.Combine(_tempDir, "App.cs"), "public class App {}");
            File.WriteAllText(Path.Combine(_tempDir, "style.css"), "body { margin: 0; }");
            File.WriteAllText(Path.Combine(_tempDir, "script.js"), "var x = 1;");
            File.WriteAllText(Path.Combine(_tempDir, "web.config"), "<configuration></configuration>");

            var scanner = ScannerFactory.CreateDefault();

            // Act
            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);

            // Assert
            Assert.NotNull(solution);
            var allFiles = solution.Projects.SelectMany(p => p.Files).ToList();
            Assert.True(allFiles.Count >= 4, $"Expected at least 4 files, found {allFiles.Count}.");

            Assert.Contains(allFiles, f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(allFiles, f => f.EndsWith(".css", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(allFiles, f => f.EndsWith(".js", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(allFiles, f => f.EndsWith(".config", StringComparison.OrdinalIgnoreCase));
        }

        [Fact]
        public async Task ScanFolderAsync_SetsScanDate()
        {
            File.WriteAllText(Path.Combine(_tempDir, "Test.cs"), "class T {}");
            var scanner = ScannerFactory.CreateDefault();
            var before = DateTime.Now.AddSeconds(-1);

            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);

            Assert.True(solution.ScanDate >= before, "ScanDate should be set to current time.");
        }

        [Fact]
        public async Task ScanFolderAsync_VirtualProject_WhenNoCsproj()
        {
            // No .csproj, no .sln — should create a virtual project
            File.WriteAllText(Path.Combine(_tempDir, "Util.cs"), "class Util {}");
            var scanner = ScannerFactory.CreateDefault();

            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);

            Assert.NotNull(solution);
            Assert.True(solution.Projects.Count == 1, "Should create exactly one virtual project.");
            Assert.Equal("Unknown", solution.Projects[0].ProjectType);
        }

        [Fact]
        public async Task ScanAsync_ProducesIssues_ForBadCode()
        {
            // Code with known issues: SQL injection + missing XML doc
            var code = @"
using System;
public class BadRepo
{
    public void Get(string id)
    {
        var sql = ""SELECT * FROM Users WHERE Id = "" + id;
    }
}";
            File.WriteAllText(Path.Combine(_tempDir, "BadRepo.cs"), code);

            var scanner = ScannerFactory.CreateDefault();
            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);

            var result = await scanner.ScanAsync(solution, null, CancellationToken.None);

            // Assert — should find at least one issue
            Assert.NotNull(result);
            Assert.NotNull(result.Issues);
            Assert.True(result.Issues.Count > 0, "Should detect at least one issue in bad code.");
            Assert.NotNull(result.Score);
            Assert.True(result.Score.OverallScore >= 0 && result.Score.OverallScore <= 100);
        }

        [Fact]
        public async Task ScanAsync_CalculatesQualityScore()
        {
            File.WriteAllText(Path.Combine(_tempDir, "Clean.cs"), @"
/// <summary>Test class.</summary>
public class Clean
{
    /// <summary>Does nothing.</summary>
    public void DoNothing() { }
}");
            var scanner = ScannerFactory.CreateDefault();
            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);
            var result = await scanner.ScanAsync(solution, null, CancellationToken.None);

            Assert.NotNull(result.Score);
            Assert.NotNull(result.Score.Grade);
            Assert.NotNull(result.Score.Label);
            Assert.True(result.ScanDuration.TotalMilliseconds > 0, "ScanDuration should be measured.");
        }

        [Fact]
        public async Task ScanFolderAsync_ShouldDiscoverAngularFrontendAlongsideDotNetProject()
        {
            var backendDirectory = Path.Combine(_tempDir, "Backend");
            Directory.CreateDirectory(backendDirectory);
            File.WriteAllText(
                Path.Combine(backendDirectory, "Backend.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>");
            File.WriteAllText(Path.Combine(backendDirectory, "Program.cs"), "public class Program {}");

            var frontendDirectory = Path.Combine(_tempDir, "client-app");
            Directory.CreateDirectory(frontendDirectory);
            File.WriteAllText(Path.Combine(frontendDirectory, "angular.json"), "{ \"version\": 1 }");
            File.WriteAllText(Path.Combine(frontendDirectory, "package.json"), "{ \"dependencies\": { \"@angular/core\": \"17.0.0\" } }");
            File.WriteAllText(Path.Combine(frontendDirectory, "main.js"), "console.log('client');");

            var scanner = ScannerFactory.CreateDefault();

            var solution = await scanner.ScanFolderAsync(_tempDir, CancellationToken.None);

            Assert.Contains(solution.Projects, p => p.ProjectName == "Backend" && p.ProjectType == "DotNetCore");
            Assert.Contains(solution.Projects, p => p.ProjectName == "client-app" && p.ProjectType == "AngularFrontend");
        }
    }
}
