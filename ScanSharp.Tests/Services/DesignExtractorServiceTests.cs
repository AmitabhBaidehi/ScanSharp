using ScanSharp.Core.Models;
using ScanSharp.Core.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Services
{
    public class DesignExtractorServiceTests
    {
        [Fact]
        public void ExtractAsync_ShouldDetectClassesInterfacesMethodsAndDependencies()
        {
            var root = Path.Combine(Path.GetTempPath(), "ScanSharpDesignTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);

            try
            {
                var coreCode = @"using System;
namespace Mock.Core
{
    public interface IOrderService
    {
        void Execute(int id);
    }

    public class BaseService
    {
        public string Name { get; set; }
    }

    public class OrderService : BaseService, IOrderService
    {
        public void Execute(int id)
        {
        }

        private string BuildName(string prefix)
        {
            return prefix + ""-built"";
        }
    }
}";

                var uiCode = @"namespace Mock.UI
{
    public class HomePage
    {
        public void Render()
        {
        }
    }
}";

                var coreProjectPath = CreateProject(root, "Mock.Core", null, "OrderService.cs", coreCode);
                var uiProjectPath = CreateProject(root, "Mock.UI", "..\\Mock.Core\\Mock.Core.csproj", "HomePage.cs", uiCode);

                var solution = new SolutionModel
                {
                    SolutionName = "MockSolution",
                    Projects = new List<ProjectModel>
                    {
                        new ProjectModel
                        {
                            ProjectName = "Mock.Core",
                            ProjectPath = coreProjectPath,
                            ProjectType = "ClassLibrary",
                            Files = new List<string> { Path.Combine(Path.GetDirectoryName(coreProjectPath), "OrderService.cs") }
                        },
                        new ProjectModel
                        {
                            ProjectName = "Mock.UI",
                            ProjectPath = uiProjectPath,
                            ProjectType = "WebForms",
                            Files = new List<string> { Path.Combine(Path.GetDirectoryName(uiProjectPath), "HomePage.cs") }
                        }
                    }
                };

                var service = new DesignExtractorService();
                var design = service.ExtractAsync(solution).GetAwaiter().GetResult();

                Assert.Equal("MockSolution", design.SolutionName);
                Assert.Equal(2, design.Projects.Count);
                Assert.Contains(design.Dependencies, d => d.FromProject == "Mock.UI" && d.ToProject == "Mock.Core");

                var coreProject = design.Projects.Single(p => p.ProjectName == "Mock.Core");
                Assert.Contains(coreProject.Interfaces, i => i.Name == "IOrderService");

                var baseService = coreProject.Classes.Single(c => c.Name == "BaseService");
                Assert.Contains(baseService.Properties, p => p.Name == "Name");

                var orderService = coreProject.Classes.Single(c => c.Name == "OrderService");
                Assert.Equal("BaseService", orderService.BaseClass);
                Assert.Contains("IOrderService", orderService.Interfaces);
                Assert.Contains(orderService.Methods, m => m.Name == "Execute" && m.Parameters.SequenceEqual(new[] { "int id" }));
                Assert.Contains(coreProject.Namespaces, n => n.Name == "Mock.Core");
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        [Fact]
        public void ExtractAsync_ShouldClassifyModernAndAngularProjects()
        {
            var root = Path.Combine(Path.GetTempPath(), "ScanSharpDesignTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);

            try
            {
                var apiCode = @"namespace Hybrid.Api
{
    public class WeatherController
    {
        public string Get()
        {
            return ""ok"";
        }
    }
}";

                var apiProjectPath = CreateProject(root, "Hybrid.Api", null, "WeatherController.cs", apiCode, "Microsoft.NET.Sdk.Web", "net8.0");

                var frontendDirectory = Path.Combine(root, "hybrid-app");
                Directory.CreateDirectory(frontendDirectory);
                File.WriteAllText(Path.Combine(frontendDirectory, "angular.json"), "{ \"\"version\"\": 1 }");
                File.WriteAllText(
                    Path.Combine(frontendDirectory, "package.json"),
                    "{ \"\"dependencies\"\": { \"\"@angular/core\"\": \"\"17.0.0\"\" }, \"\"scripts\"\": { \"\"start\"\": \"\"ng serve\"\" } }");

                var solution = new SolutionModel
                {
                    SolutionName = "HybridSolution",
                    Projects = new List<ProjectModel>
                    {
                        new ProjectModel
                        {
                            ProjectName = "Hybrid.Api",
                            ProjectPath = apiProjectPath,
                            Files = new List<string> { Path.Combine(Path.GetDirectoryName(apiProjectPath), "WeatherController.cs") }
                        },
                        new ProjectModel
                        {
                            ProjectName = "hybrid-app",
                            ProjectPath = frontendDirectory,
                            ProjectType = "Unknown",
                            Files = new List<string> { Path.Combine(frontendDirectory, "package.json") }
                        }
                    }
                };

                var design = new DesignExtractorService().ExtractAsync(solution).GetAwaiter().GetResult();

                var apiProject = design.Projects.Single(p => p.ProjectName == "Hybrid.Api");
                Assert.Equal("AspNetCore", apiProject.ProjectType);
                Assert.True(apiProject.IsSdkStyle);
                Assert.Equal("net8.0", apiProject.TargetFramework);
                Assert.Equal("Modern .NET", apiProject.RuntimeFamily);

                var frontendProject = design.Projects.Single(p => p.ProjectName == "hybrid-app");
                Assert.True(frontendProject.IsFrontendProject);
                Assert.Equal("AngularFrontend", frontendProject.ProjectType);
                Assert.NotNull(frontendProject.FrontendProject);
                Assert.Equal("Angular", frontendProject.FrontendProject.Framework);
                Assert.Equal("Frontend", frontendProject.RuntimeFamily);
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static string CreateProject(string root, string projectName, string projectReference, string sourceFileName, string code, string sdk = "Microsoft.NET.Sdk", string targetFramework = "net48")
        {
            var projectDirectory = Path.Combine(root, projectName);
            Directory.CreateDirectory(projectDirectory);

            var csprojPath = Path.Combine(projectDirectory, projectName + ".csproj");
            var projectReferenceXml = string.IsNullOrWhiteSpace(projectReference)
                ? string.Empty
                : "    <ItemGroup><ProjectReference Include=\"" + projectReference + "\" /></ItemGroup>";

            File.WriteAllText(csprojPath,
                "<Project Sdk=\"" + sdk + "\">\r\n" +
                "  <PropertyGroup>\r\n" +
                "    <TargetFramework>" + targetFramework + "</TargetFramework>\r\n" +
                "  </PropertyGroup>\r\n" +
                projectReferenceXml + "\r\n" +
                "</Project>");

            var sourceFilePath = Path.Combine(projectDirectory, sourceFileName);
            File.WriteAllText(sourceFilePath, code);
            return csprojPath;
        }
    }
}
