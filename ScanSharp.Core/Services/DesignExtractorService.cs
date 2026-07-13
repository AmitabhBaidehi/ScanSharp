using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Extracts an offline design model from source code and project metadata.
    /// </summary>
    public class DesignExtractorService : IDesignExtractorService
    {
        private const string SharePointKeyword = "Microsoft.SharePoint";
        private const string WebFormsKeyword = "System.Web";
        private const string WebApplicationKeyword = "WebApplication";
        private const string MicrosoftNetSdkKeyword = "Microsoft.NET.Sdk";
        private const string AngularCoreKeyword = "@angular/core";
        private static readonly string[] WebFormsFileNames = { "Global.asax" };
        private static readonly string[] WebFormsExtensions = { ".aspx", ".ascx", ".master" };

        public async Task<SolutionDesignModel> ExtractAsync(SolutionModel solution, CancellationToken cancellationToken = default(CancellationToken))
        {
            if (solution == null) throw new ArgumentNullException(nameof(solution));

            return await Task.Run(() =>
            {
                var design = new SolutionDesignModel
                {
                    SolutionName = solution.SolutionName
                };

                var projectDesigns = new List<ProjectDesignModel>();
                foreach (var project in solution.Projects)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    projectDesigns.Add(ExtractProjectDesign(project, cancellationToken));
                }

                design.Projects = projectDesigns.OrderBy(p => p.ProjectName, StringComparer.OrdinalIgnoreCase).ToList();
                design.Dependencies = BuildDependencies(solution, design.Projects);
                return design;
            }, cancellationToken);
        }

        private ProjectDesignModel ExtractProjectDesign(ProjectModel project, CancellationToken cancellationToken)
        {
            var projectDirectory = ResolveProjectDirectory(project);
            var projectMetadata = BuildProjectMetadata(project, projectDirectory);
            var projectDesign = new ProjectDesignModel
            {
                ProjectName = project.ProjectName,
                ProjectType = projectMetadata.ProjectType,
                TargetFramework = projectMetadata.TargetFramework,
                IsSdkStyle = projectMetadata.IsSdkStyle,
                UsesLegacyPackagesConfig = projectMetadata.UsesLegacyPackagesConfig,
                HasGlobalAsax = projectMetadata.HasGlobalAsax,
                IsFrontendProject = projectMetadata.IsFrontendProject,
                RuntimeFamily = projectMetadata.RuntimeFamily,
                FrontendProject = projectMetadata.FrontendProject,
                DetectedTechnologies = projectMetadata.DetectedTechnologies,
                ProjectReferences = ExtractReferences(project)
            };

            if (projectDesign.IsFrontendProject)
            {
                return projectDesign;
            }

            var syntaxTrees = new List<SyntaxTree>();
            foreach (var filePath in project.Files.Where(IsCSharpFile))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!File.Exists(filePath))
                {
                    continue;
                }

                var sourceText = File.ReadAllText(filePath);
                var parseOptions = new CSharpParseOptions(LanguageVersion.CSharp7_3);
                syntaxTrees.Add(CSharpSyntaxTree.ParseText(sourceText, parseOptions, filePath));
            }

            if (syntaxTrees.Count == 0)
            {
                return projectDesign;
            }

            var compilation = CSharpCompilation.Create(
                project.ProjectName,
                syntaxTrees,
                BuildMetadataReferences(),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var classMap = new Dictionary<string, ClassModel>(StringComparer.Ordinal);
            var interfaceMap = new Dictionary<string, InterfaceModel>(StringComparer.Ordinal);

            foreach (var syntaxTree in syntaxTrees)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var semanticModel = compilation.GetSemanticModel(syntaxTree, true);
                var root = syntaxTree.GetRoot(cancellationToken);

                foreach (var classDeclaration in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var classModel = ExtractClassModel(classDeclaration, semanticModel);
                    if (classModel == null)
                    {
                        continue;
                    }

                    MergeClass(classMap, classModel);
                }

                foreach (var interfaceDeclaration in root.DescendantNodes().OfType<InterfaceDeclarationSyntax>())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var interfaceModel = ExtractInterfaceModel(interfaceDeclaration, semanticModel);
                    if (interfaceModel == null)
                    {
                        continue;
                    }

                    MergeInterface(interfaceMap, interfaceModel);
                }
            }

            projectDesign.Classes = classMap.Values
                .OrderBy(c => c.Namespace, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            projectDesign.Interfaces = interfaceMap.Values
                .OrderBy(i => i.Namespace, StringComparer.OrdinalIgnoreCase)
                .ThenBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            projectDesign.Namespaces = BuildNamespaces(projectDesign.Classes, projectDesign.Interfaces);
            return projectDesign;
        }

        private static bool IsCSharpFile(string filePath)
        {
            return filePath != null && filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerable<MetadataReference> BuildMetadataReferences()
        {
            var locations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var references = new List<MetadataReference>();

            AddReference(locations, references, typeof(object).Assembly.Location);
            AddReference(locations, references, typeof(Enumerable).Assembly.Location);
            AddReference(locations, references, typeof(Uri).Assembly.Location);

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (assembly == null || assembly.IsDynamic)
                    {
                        continue;
                    }

                    AddReference(locations, references, assembly.Location);
                }
                catch
                {
                    // Some framework assemblies cannot expose a location; skip them.
                }
            }

            return references;
        }

        private static void AddReference(HashSet<string> locations, List<MetadataReference> references, string location)
        {
            if (string.IsNullOrWhiteSpace(location) || !File.Exists(location))
            {
                return;
            }

            if (locations.Add(location))
            {
                references.Add(MetadataReference.CreateFromFile(location));
            }
        }

        private static ClassModel ExtractClassModel(ClassDeclarationSyntax declaration, SemanticModel semanticModel)
        {
            var symbol = semanticModel.GetDeclaredSymbol(declaration) as INamedTypeSymbol;
            if (symbol == null)
            {
                return null;
            }

            var model = new ClassModel
            {
                Name = symbol.Name,
                Namespace = GetNamespace(symbol),
                AccessModifier = GetAccessibilityText(symbol.DeclaredAccessibility),
                BaseClass = GetBaseClass(symbol)
            };

            foreach (var interfaceSymbol in symbol.Interfaces.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase))
            {
                model.Interfaces.Add(interfaceSymbol.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat));
            }

            foreach (var methodDeclaration in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                var methodSymbol = semanticModel.GetDeclaredSymbol(methodDeclaration) as IMethodSymbol;
                if (methodSymbol == null || methodSymbol.MethodKind != MethodKind.Ordinary)
                {
                    continue;
                }

                model.Methods.Add(new MethodModel
                {
                    Name = methodSymbol.Name,
                    ReturnType = methodSymbol.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    AccessModifier = GetAccessibilityText(methodSymbol.DeclaredAccessibility),
                    Parameters = methodSymbol.Parameters
                        .Select(p => p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + " " + p.Name)
                        .ToList()
                });
            }

            foreach (var propertyDeclaration in declaration.Members.OfType<PropertyDeclarationSyntax>())
            {
                var propertySymbol = semanticModel.GetDeclaredSymbol(propertyDeclaration) as IPropertySymbol;
                if (propertySymbol == null)
                {
                    continue;
                }

                model.Properties.Add(new PropertyModel
                {
                    Name = propertySymbol.Name,
                    Type = propertySymbol.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    AccessModifier = GetAccessibilityText(propertySymbol.DeclaredAccessibility)
                });
            }

            model.Methods = model.Methods.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
            model.Properties = model.Properties.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return model;
        }

        private static InterfaceModel ExtractInterfaceModel(InterfaceDeclarationSyntax declaration, SemanticModel semanticModel)
        {
            var symbol = semanticModel.GetDeclaredSymbol(declaration) as INamedTypeSymbol;
            if (symbol == null)
            {
                return null;
            }

            var model = new InterfaceModel
            {
                Name = symbol.Name,
                Namespace = GetNamespace(symbol)
            };

            foreach (var methodDeclaration in declaration.Members.OfType<MethodDeclarationSyntax>())
            {
                var methodSymbol = semanticModel.GetDeclaredSymbol(methodDeclaration) as IMethodSymbol;
                if (methodSymbol == null)
                {
                    continue;
                }

                model.Methods.Add(new MethodModel
                {
                    Name = methodSymbol.Name,
                    ReturnType = methodSymbol.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                    AccessModifier = GetAccessibilityText(methodSymbol.DeclaredAccessibility),
                    Parameters = methodSymbol.Parameters
                        .Select(p => p.Type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) + " " + p.Name)
                        .ToList()
                });
            }

            model.Methods = model.Methods.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
            return model;
        }

        private static void MergeClass(IDictionary<string, ClassModel> classMap, ClassModel classModel)
        {
            var key = classModel.Namespace + "|" + classModel.Name;
            ClassModel existing;
            if (!classMap.TryGetValue(key, out existing))
            {
                classMap[key] = classModel;
                return;
            }

            existing.AccessModifier = PreferNonEmpty(existing.AccessModifier, classModel.AccessModifier);
            existing.BaseClass = PreferNonEmpty(existing.BaseClass, classModel.BaseClass);

            foreach (var interfaceName in classModel.Interfaces)
            {
                if (!existing.Interfaces.Contains(interfaceName))
                {
                    existing.Interfaces.Add(interfaceName);
                }
            }

            foreach (var method in classModel.Methods)
            {
                if (!existing.Methods.Any(m => AreSameMethod(m, method)))
                {
                    existing.Methods.Add(method);
                }
            }

            foreach (var property in classModel.Properties)
            {
                if (!existing.Properties.Any(p => string.Equals(p.Name, property.Name, StringComparison.Ordinal)))
                {
                    existing.Properties.Add(property);
                }
            }

            existing.Interfaces = existing.Interfaces.OrderBy(i => i, StringComparer.OrdinalIgnoreCase).ToList();
            existing.Methods = existing.Methods.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
            existing.Properties = existing.Properties.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void MergeInterface(IDictionary<string, InterfaceModel> interfaceMap, InterfaceModel interfaceModel)
        {
            var key = interfaceModel.Namespace + "|" + interfaceModel.Name;
            InterfaceModel existing;
            if (!interfaceMap.TryGetValue(key, out existing))
            {
                interfaceMap[key] = interfaceModel;
                return;
            }

            foreach (var method in interfaceModel.Methods)
            {
                if (!existing.Methods.Any(m => AreSameMethod(m, method)))
                {
                    existing.Methods.Add(method);
                }
            }

            existing.Methods = existing.Methods.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static bool AreSameMethod(MethodModel left, MethodModel right)
        {
            if (!string.Equals(left.Name, right.Name, StringComparison.Ordinal))
            {
                return false;
            }

            if (left.Parameters.Count != right.Parameters.Count)
            {
                return false;
            }

            for (int i = 0; i < left.Parameters.Count; i++)
            {
                if (!string.Equals(left.Parameters[i], right.Parameters[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static string PreferNonEmpty(string currentValue, string newValue)
        {
            return string.IsNullOrWhiteSpace(currentValue) ? newValue : currentValue;
        }

        private static List<NamespaceModel> BuildNamespaces(IEnumerable<ClassModel> classes, IEnumerable<InterfaceModel> interfaces)
        {
            var namespaceMap = new Dictionary<string, NamespaceModel>(StringComparer.OrdinalIgnoreCase);

            foreach (var classModel in classes)
            {
                var namespaceName = string.IsNullOrWhiteSpace(classModel.Namespace) ? "(global)" : classModel.Namespace;
                NamespaceModel namespaceModel;
                if (!namespaceMap.TryGetValue(namespaceName, out namespaceModel))
                {
                    namespaceModel = new NamespaceModel { Name = namespaceName };
                    namespaceMap[namespaceName] = namespaceModel;
                }

                if (!namespaceModel.Classes.Contains(classModel.Name))
                {
                    namespaceModel.Classes.Add(classModel.Name);
                }
            }

            foreach (var interfaceModel in interfaces)
            {
                var namespaceName = string.IsNullOrWhiteSpace(interfaceModel.Namespace) ? "(global)" : interfaceModel.Namespace;
                NamespaceModel namespaceModel;
                if (!namespaceMap.TryGetValue(namespaceName, out namespaceModel))
                {
                    namespaceModel = new NamespaceModel { Name = namespaceName };
                    namespaceMap[namespaceName] = namespaceModel;
                }

                if (!namespaceModel.Interfaces.Contains(interfaceModel.Name))
                {
                    namespaceModel.Interfaces.Add(interfaceModel.Name);
                }
            }

            foreach (var namespaceModel in namespaceMap.Values)
            {
                namespaceModel.Classes = namespaceModel.Classes.OrderBy(c => c, StringComparer.OrdinalIgnoreCase).ToList();
                namespaceModel.Interfaces = namespaceModel.Interfaces.OrderBy(i => i, StringComparer.OrdinalIgnoreCase).ToList();
            }

            return namespaceMap.Values
                .OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string GetNamespace(INamedTypeSymbol symbol)
        {
            if (symbol.ContainingNamespace == null || symbol.ContainingNamespace.IsGlobalNamespace)
            {
                return string.Empty;
            }

            return symbol.ContainingNamespace.ToDisplayString();
        }

        private static string GetBaseClass(INamedTypeSymbol symbol)
        {
            if (symbol.BaseType == null || symbol.BaseType.SpecialType == SpecialType.System_Object)
            {
                return string.Empty;
            }

            return symbol.BaseType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
        }

        private static string GetAccessibilityText(Accessibility accessibility)
        {
            switch (accessibility)
            {
                case Accessibility.Public:
                    return "public";
                case Accessibility.Private:
                    return "private";
                case Accessibility.Protected:
                    return "protected";
                case Accessibility.Internal:
                    return "internal";
                case Accessibility.ProtectedAndInternal:
                    return "protected internal";
                case Accessibility.ProtectedOrInternal:
                    return "private protected";
                default:
                    return "internal";
            }
        }

        private static ProjectMetadata BuildProjectMetadata(ProjectModel project, string projectDirectory)
        {
            var metadata = new ProjectMetadata
            {
                ProjectType = string.IsNullOrWhiteSpace(project.ProjectType) ? "Unknown" : project.ProjectType,
                RuntimeFamily = "Legacy .NET"
            };

            var frontend = TryBuildFrontendProject(project, projectDirectory);
            if (frontend != null)
            {
                metadata.ProjectType = "AngularFrontend";
                metadata.IsFrontendProject = true;
                metadata.RuntimeFamily = "Frontend";
                metadata.FrontendProject = frontend;
                metadata.DetectedTechnologies.Add(frontend.Framework);
                metadata.DetectedTechnologies.Add("TypeScript/JavaScript");
                return metadata;
            }

            metadata.HasGlobalAsax = project.Files.Any(f => WebFormsFileNames.Any(name => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)));
            metadata.UsesLegacyPackagesConfig = File.Exists(Path.Combine(projectDirectory, "packages.config")) ||
                                               project.Files.Any(f => string.Equals(Path.GetFileName(f), "packages.config", StringComparison.OrdinalIgnoreCase));

            XDocument document = null;
            string content = string.Empty;
            if (!string.IsNullOrWhiteSpace(project.ProjectPath) && File.Exists(project.ProjectPath))
            {
                content = File.ReadAllText(project.ProjectPath);
                try
                {
                    document = XDocument.Parse(content);
                }
                catch
                {
                    document = null;
                }
            }

            metadata.IsSdkStyle = IsSdkStyleProject(document, content);
            metadata.TargetFramework = GetTargetFramework(document);

            if (content.IndexOf(SharePointKeyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                project.Files.Any(f => f.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0 && f.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
            {
                metadata.ProjectType = "SharePoint";
                metadata.RuntimeFamily = "Legacy .NET";
                metadata.DetectedTechnologies.Add("SharePoint");
            }
            else if (metadata.HasGlobalAsax ||
                     project.Files.Any(f => WebFormsExtensions.Any(ext => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase))) ||
                     content.IndexOf(WebFormsKeyword, StringComparison.OrdinalIgnoreCase) >= 0 ||
                     content.IndexOf(WebApplicationKeyword, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                metadata.ProjectType = "WebForms";
                metadata.RuntimeFamily = "Legacy .NET";
                metadata.DetectedTechnologies.Add("ASP.NET WebForms");
            }
            else if (metadata.IsSdkStyle && IsModernFramework(metadata.TargetFramework))
            {
                metadata.ProjectType = IsAspNetCoreProject(content, document) ? "AspNetCore" : "DotNetCore";
                metadata.RuntimeFamily = "Modern .NET";
                metadata.DetectedTechnologies.Add(metadata.ProjectType == "AspNetCore" ? "ASP.NET Core" : ".NET SDK");
            }
            else if (metadata.UsesLegacyPackagesConfig || LooksLikeDotNetFramework(metadata.TargetFramework))
            {
                metadata.ProjectType = "ClassLibrary";
                metadata.RuntimeFamily = "Legacy .NET";
                metadata.DetectedTechnologies.Add(".NET Framework");
            }
            else if (string.Equals(metadata.ProjectType, "Unknown", StringComparison.OrdinalIgnoreCase))
            {
                metadata.ProjectType = "ClassLibrary";
                metadata.DetectedTechnologies.Add("C#");
            }

            if (metadata.IsSdkStyle)
            {
                AddTechnology(metadata.DetectedTechnologies, "SDK-style");
            }

            if (!string.IsNullOrWhiteSpace(metadata.TargetFramework))
            {
                AddTechnology(metadata.DetectedTechnologies, metadata.TargetFramework);
            }

            if (metadata.UsesLegacyPackagesConfig)
            {
                AddTechnology(metadata.DetectedTechnologies, "packages.config");
            }

            return metadata;
        }

        private static FrontendProjectModel TryBuildFrontendProject(ProjectModel project, string projectDirectory)
        {
            var angularJsonPath = Path.Combine(projectDirectory, "angular.json");
            var packageJsonPath = Path.Combine(projectDirectory, "package.json");
            if (!File.Exists(angularJsonPath) && !File.Exists(packageJsonPath))
            {
                return null;
            }

            var packageJson = TryReadJson(packageJsonPath);
            var angularJson = TryReadJson(angularJsonPath);
            var hasAngularDependency = HasAngularDependency(packageJson);
            var isAngular = File.Exists(angularJsonPath) || hasAngularDependency;
            if (!isAngular)
            {
                return null;
            }

            var scripts = new List<string>();
            var scriptsToken = packageJson == null ? null : packageJson["scripts"] as JObject;
            if (scriptsToken != null)
            {
                foreach (var property in scriptsToken.Properties())
                {
                    scripts.Add(property.Name);
                }
            }

            return new FrontendProjectModel
            {
                Name = project.ProjectName,
                Framework = "Angular",
                RootPath = projectDirectory,
                PackageManager = File.Exists(Path.Combine(projectDirectory, "package-lock.json")) ? "npm" :
                                 File.Exists(Path.Combine(projectDirectory, "yarn.lock")) ? "yarn" :
                                 File.Exists(Path.Combine(projectDirectory, "pnpm-lock.yaml")) ? "pnpm" : "npm",
                Scripts = scripts.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToList()
            };
        }

        private static JObject TryReadJson(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                return JObject.Parse(File.ReadAllText(path));
            }
            catch
            {
                return null;
            }
        }

        private static bool HasAngularDependency(JObject packageJson)
        {
            if (packageJson == null)
            {
                return false;
            }

            return DependencySectionContains(packageJson["dependencies"] as JObject) ||
                   DependencySectionContains(packageJson["devDependencies"] as JObject);
        }

        private static bool DependencySectionContains(JObject dependencies)
        {
            if (dependencies == null)
            {
                return false;
            }

            return dependencies.Properties().Any(p => string.Equals(p.Name, AngularCoreKeyword, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsSdkStyleProject(XDocument document, string content)
        {
            var sdkAttribute = document == null ? null : document.Root == null ? null : (string)document.Root.Attribute("Sdk");
            return !string.IsNullOrWhiteSpace(sdkAttribute) ||
                   content.IndexOf(MicrosoftNetSdkKeyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetTargetFramework(XDocument document)
        {
            if (document == null)
            {
                return string.Empty;
            }

            var targetFramework = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "TargetFramework");
            if (targetFramework != null && !string.IsNullOrWhiteSpace(targetFramework.Value))
            {
                return targetFramework.Value.Trim();
            }

            var targetFrameworks = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "TargetFrameworks");
            if (targetFrameworks != null && !string.IsNullOrWhiteSpace(targetFrameworks.Value))
            {
                return targetFrameworks.Value.Split(';').FirstOrDefault() ?? string.Empty;
            }

            var targetFrameworkVersion = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "TargetFrameworkVersion");
            return targetFrameworkVersion == null ? string.Empty : targetFrameworkVersion.Value.Trim();
        }

        private static bool IsAspNetCoreProject(string content, XDocument document)
        {
            return content.IndexOf("Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (document != null && document.Descendants().Any(e => e.Name.LocalName == "FrameworkReference" &&
                       ((string)e.Attribute("Include") ?? string.Empty).IndexOf("Microsoft.AspNetCore.App", StringComparison.OrdinalIgnoreCase) >= 0));
        }

        private static bool IsModernFramework(string targetFramework)
        {
            if (string.IsNullOrWhiteSpace(targetFramework))
            {
                return false;
            }

            var normalized = targetFramework.Trim().ToLowerInvariant();
            return normalized.StartsWith("netcoreapp") ||
                   (normalized.StartsWith("net") && normalized.Length > 3 && char.IsDigit(normalized[3]) && normalized[3] >= '5');
        }

        private static bool LooksLikeDotNetFramework(string targetFramework)
        {
            if (string.IsNullOrWhiteSpace(targetFramework))
            {
                return false;
            }

            var normalized = targetFramework.Trim().ToLowerInvariant();
            return normalized.StartsWith("v") || normalized.StartsWith("net4");
        }

        private static void AddTechnology(List<string> technologies, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            if (!technologies.Any(t => string.Equals(t, value, StringComparison.OrdinalIgnoreCase)))
            {
                technologies.Add(value);
            }
        }

        private static string ResolveProjectDirectory(ProjectModel project)
        {
            if (project == null || string.IsNullOrWhiteSpace(project.ProjectPath))
            {
                return string.Empty;
            }

            if (Directory.Exists(project.ProjectPath))
            {
                return project.ProjectPath;
            }

            return Path.GetDirectoryName(project.ProjectPath) ?? string.Empty;
        }

        private static List<ProjectReferenceModel> ExtractReferences(ProjectModel project)
        {
            var references = new List<ProjectReferenceModel>();
            if (string.IsNullOrWhiteSpace(project.ProjectPath) || !File.Exists(project.ProjectPath))
            {
                return references;
            }

            var projectDirectory = Path.GetDirectoryName(project.ProjectPath) ?? string.Empty;
            var document = XDocument.Load(project.ProjectPath);

            foreach (var projectReference in document.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
            {
                var include = (string)projectReference.Attribute("Include");
                if (string.IsNullOrWhiteSpace(include))
                {
                    continue;
                }

                var fullPath = Path.GetFullPath(Path.Combine(projectDirectory, include));
                references.Add(new ProjectReferenceModel
                {
                    Name = Path.GetFileNameWithoutExtension(fullPath),
                    ReferencePath = fullPath,
                    IsProjectReference = true
                });
            }

            foreach (var assemblyReference in document.Descendants().Where(e => e.Name.LocalName == "Reference"))
            {
                var include = (string)assemblyReference.Attribute("Include");
                if (string.IsNullOrWhiteSpace(include))
                {
                    continue;
                }

                var referenceName = include.Split(',')[0].Trim();
                if (references.Any(r => string.Equals(r.Name, referenceName, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                references.Add(new ProjectReferenceModel
                {
                    Name = referenceName,
                    ReferencePath = include,
                    IsProjectReference = false
                });
            }

            return references.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static List<DependencyModel> BuildDependencies(SolutionModel solution, IEnumerable<ProjectDesignModel> projects)
        {
            var projectPathMap = solution.Projects
                .Where(p => !string.IsNullOrWhiteSpace(p.ProjectPath))
                .ToDictionary(
                    p => Path.GetFullPath(p.ProjectPath),
                    p => p.ProjectName,
                    StringComparer.OrdinalIgnoreCase);

            var dependencies = new List<DependencyModel>();
            foreach (var project in projects)
            {
                foreach (var reference in project.ProjectReferences.Where(r => r.IsProjectReference))
                {
                    var resolvedProjectName = reference.Name;
                    if (!string.IsNullOrWhiteSpace(reference.ReferencePath))
                    {
                        string mappedProjectName;
                        if (projectPathMap.TryGetValue(Path.GetFullPath(reference.ReferencePath), out mappedProjectName))
                        {
                            resolvedProjectName = mappedProjectName;
                        }
                    }

                    dependencies.Add(new DependencyModel
                    {
                        FromProject = project.ProjectName,
                        ToProject = resolvedProjectName
                    });
                }
            }

            return dependencies
                .GroupBy(d => d.FromProject + "|" + d.ToProject, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(d => d.FromProject, StringComparer.OrdinalIgnoreCase)
                .ThenBy(d => d.ToProject, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private sealed class ProjectMetadata
        {
            public string ProjectType { get; set; }

            public string TargetFramework { get; set; }

            public bool IsSdkStyle { get; set; }

            public bool UsesLegacyPackagesConfig { get; set; }

            public bool HasGlobalAsax { get; set; }

            public bool IsFrontendProject { get; set; }

            public string RuntimeFamily { get; set; }

            public FrontendProjectModel FrontendProject { get; set; }

            public List<string> DetectedTechnologies { get; set; } = new List<string>();
        }
    }
}
