using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ScanSharp.Core.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ScanSharp.Core.Services
{
    /// <summary>
    /// Service that scans the solution to locate duplicate/near-duplicate C# method bodies.
    /// Normalizes local identifiers, discards trivia (comments/whitespace), and groups by hash.
    /// </summary>
    public class DuplicateCodeDetectorService
    {
        /// <summary>
        /// Detects duplicate method bodies across the provided list of files.
        /// </summary>
        /// <param name="filePaths">List of absolute file paths to analyze.</param>
        /// <param name="lineThreshold">Minimum lines of actual code (excluding braces, empty lines, comments) to consider.</param>
        /// <returns>A list of duplicate block results.</returns>
        public List<DuplicateBlockResult> FindDuplicates(List<string> filePaths, int lineThreshold = 6)
        {
            var methodInfos = new ConcurrentBag<MethodInfo>();

            Parallel.ForEach(filePaths, filePath =>
            {
                if (!filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) return;

                try
                {
                    string content = File.ReadAllText(filePath);
                    var tree = CSharpSyntaxTree.ParseText(content);
                    var root = tree.GetRoot();

                    var methods = root.DescendantNodes().OfType<MethodDeclarationSyntax>();
                    foreach (var method in methods)
                    {
                        var bodyNode = method.Body ?? (SyntaxNode)method.ExpressionBody;
                        if (bodyNode == null) continue;

                        string bodyText = bodyNode.ToString();
                        int codeLines = CountActualCodeLines(bodyText);
                        if (codeLines < lineThreshold) continue;

                        // Normalize and hash
                        var locals = CollectLocalIdentifiers(method);
                        var renameMap = new Dictionary<string, string>(StringComparer.Ordinal);
                        int idCounter = 0;
                        foreach (var local in locals)
                        {
                            renameMap[local] = $"id_{idCounter++}";
                        }

                        var renamer = new VariableRenamer(renameMap);
                        var normalizedNode = renamer.Visit(bodyNode);

                        // Extract tokens to ignore formatting differences
                        var sb = new StringBuilder();
                        foreach (var token in normalizedNode.DescendantTokens())
                        {
                            sb.Append(token.ValueText);
                        }
                        string tokenString = sb.ToString();
                        string hash = ComputeHash(tokenString);

                        var lineSpan = method.GetLocation().GetLineSpan();
                        int startLine = lineSpan.StartLinePosition.Line + 1; // 1-based line number

                        methodInfos.Add(new MethodInfo
                        {
                            FilePath = filePath,
                            MethodName = method.Identifier.ValueText,
                            LineNumber = startLine,
                            Hash = hash,
                            Snippet = bodyText
                        });
                    }
                }
                catch
                {
                    // Ignore errors on specific files
                }
            });

            // Group by hash
            var groups = methodInfos
                .GroupBy(m => m.Hash)
                .Where(g => g.Count() >= 2)
                .Select(g => new DuplicateBlockResult
                {
                    Hash = g.Key,
                    Similarity = "Exact Match",
                    Snippet = g.First().Snippet,
                    Locations = g.Select(m => new DuplicateLocation
                    {
                        FilePath = m.FilePath,
                        MethodName = m.MethodName,
                        LineNumber = m.LineNumber
                    })
                    .OrderBy(l => l.FilePath)
                    .ThenBy(l => l.LineNumber)
                    .ToList()
                })
                .OrderByDescending(r => r.Locations.Count)
                .ToList();

            return groups;
        }

        private int CountActualCodeLines(string text)
        {
            var lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            int count = 0;
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;
                if (trimmed == "{" || trimmed == "}") continue;
                if (trimmed.StartsWith("//")) continue;
                if (trimmed.StartsWith("/*") && trimmed.EndsWith("*/")) continue;
                count++;
            }
            return count;
        }

        private HashSet<string> CollectLocalIdentifiers(MethodDeclarationSyntax method)
        {
            var locals = new HashSet<string>(StringComparer.Ordinal);

            if (method.ParameterList != null)
            {
                foreach (var param in method.ParameterList.Parameters)
                {
                    locals.Add(param.Identifier.ValueText);
                }
            }

            var bodyNodes = (method.Body ?? (SyntaxNode)method.ExpressionBody)?.DescendantNodes() ?? Enumerable.Empty<SyntaxNode>();
            foreach (var node in bodyNodes)
            {
                if (node is VariableDeclaratorSyntax decl)
                {
                    locals.Add(decl.Identifier.ValueText);
                }
                else if (node is CatchDeclarationSyntax catchDecl)
                {
                    if (catchDecl.Identifier != null)
                    {
                        locals.Add(catchDecl.Identifier.ValueText);
                    }
                }
                else if (node is ForEachStatementSyntax forEach)
                {
                    locals.Add(forEach.Identifier.ValueText);
                }
                else if (node is Microsoft.CodeAnalysis.CSharp.Syntax.SingleVariableDesignationSyntax designation)
                {
                    locals.Add(designation.Identifier.ValueText);
                }
            }

            return locals;
        }

        private string ComputeHash(string input)
        {
            using (var sha256 = System.Security.Cryptography.SHA256.Create())
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(input);
                var hashBytes = sha256.ComputeHash(bytes);
                return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
            }
        }

        private class MethodInfo
        {
            public string FilePath { get; set; }
            public string MethodName { get; set; }
            public int LineNumber { get; set; }
            public string Hash { get; set; }
            public string Snippet { get; set; }
        }

        private class VariableRenamer : CSharpSyntaxRewriter
        {
            private readonly Dictionary<string, string> _renameMap;

            public VariableRenamer(Dictionary<string, string> renameMap)
            {
                _renameMap = renameMap;
            }

            public override SyntaxNode VisitIdentifierName(IdentifierNameSyntax node)
            {
                if (_renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
                {
                    return node.WithIdentifier(SyntaxFactory.Identifier(newName));
                }
                return base.VisitIdentifierName(node);
            }

            public override SyntaxNode VisitParameter(ParameterSyntax node)
            {
                var visited = (ParameterSyntax)base.VisitParameter(node);
                if (_renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
                {
                    return visited.WithIdentifier(SyntaxFactory.Identifier(newName));
                }
                return visited;
            }

            public override SyntaxNode VisitVariableDeclarator(VariableDeclaratorSyntax node)
            {
                var visited = (VariableDeclaratorSyntax)base.VisitVariableDeclarator(node);
                if (_renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
                {
                    return visited.WithIdentifier(SyntaxFactory.Identifier(newName));
                }
                return visited;
            }

            public override SyntaxNode VisitForEachStatement(ForEachStatementSyntax node)
            {
                var visited = (ForEachStatementSyntax)base.VisitForEachStatement(node);
                if (_renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
                {
                    return visited.WithIdentifier(SyntaxFactory.Identifier(newName));
                }
                return visited;
            }

            public override SyntaxNode VisitCatchDeclaration(CatchDeclarationSyntax node)
            {
                var visited = (CatchDeclarationSyntax)base.VisitCatchDeclaration(node);
                if (node.Identifier != null && _renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
                {
                    return visited.WithIdentifier(SyntaxFactory.Identifier(newName));
                }
                return visited;
            }

            public override SyntaxNode VisitSingleVariableDesignation(Microsoft.CodeAnalysis.CSharp.Syntax.SingleVariableDesignationSyntax node)
            {
                var visited = (Microsoft.CodeAnalysis.CSharp.Syntax.SingleVariableDesignationSyntax)node;
                if (_renameMap.TryGetValue(node.Identifier.ValueText, out var newName))
                {
                    return visited.WithIdentifier(SyntaxFactory.Identifier(newName));
                }
                return visited;
            }
        }
    }
}
