using ScanSharp.Core.Models;
using System.Collections.Generic;

namespace ScanSharp.Tests
{
    internal static class TestDesignModelFactory
    {
        public static SolutionDesignModel Create()
        {
            return new SolutionDesignModel
            {
                SolutionName = "MockSolution",
                Projects = new List<ProjectDesignModel>
                {
                    new ProjectDesignModel
                    {
                        ProjectName = "Mock.Core",
                        ProjectType = "ClassLibrary",
                        Classes = new List<ClassModel>
                        {
                            new ClassModel
                            {
                                Name = "OrderService",
                                Namespace = "Mock.Services",
                                AccessModifier = "public",
                                BaseClass = "BaseService",
                                Interfaces = new List<string> { "IDisposable", "IOrderService" },
                                Methods = new List<MethodModel>
                                {
                                    new MethodModel { Name = "Execute", AccessModifier = "public", ReturnType = "void", Parameters = new List<string> { "int id" } },
                                    new MethodModel { Name = "Build", AccessModifier = "private", ReturnType = "string", Parameters = new List<string>() }
                                },
                                Properties = new List<PropertyModel>
                                {
                                    new PropertyModel { Name = "Repository", Type = "IRepository", AccessModifier = "public" }
                                }
                            },
                            new ClassModel
                            {
                                Name = "BaseService",
                                Namespace = "Mock.Services",
                                AccessModifier = "public",
                                Methods = new List<MethodModel>(),
                                Properties = new List<PropertyModel>
                                {
                                    new PropertyModel { Name = "Name", Type = "string", AccessModifier = "public" }
                                }
                            }
                        },
                        Interfaces = new List<InterfaceModel>
                        {
                            new InterfaceModel
                            {
                                Name = "IOrderService",
                                Namespace = "Mock.Services",
                                Methods = new List<MethodModel> { new MethodModel { Name = "Execute", ReturnType = "void", Parameters = new List<string> { "int id" } } }
                            }
                        },
                        Namespaces = new List<NamespaceModel>
                        {
                            new NamespaceModel { Name = "Mock.Services", Classes = new List<string> { "BaseService", "OrderService" }, Interfaces = new List<string> { "IOrderService" } }
                        },
                        ProjectReferences = new List<ProjectReferenceModel>()
                    },
                    new ProjectDesignModel
                    {
                        ProjectName = "Mock.UI",
                        ProjectType = "WebForms",
                        Classes = new List<ClassModel>(),
                        Interfaces = new List<InterfaceModel>(),
                        Namespaces = new List<NamespaceModel>(),
                        ProjectReferences = new List<ProjectReferenceModel>
                        {
                            new ProjectReferenceModel { Name = "Mock.Core", IsProjectReference = true, ReferencePath = "Mock.Core.csproj" }
                        }
                    }
                },
                Dependencies = new List<DependencyModel>
                {
                    new DependencyModel { FromProject = "Mock.UI", ToProject = "Mock.Core" }
                }
            };
        }
    }
}
