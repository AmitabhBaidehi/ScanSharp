using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using ScanSharp.Core.Models;
using ScanSharp.Core.Scanner;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;

namespace ScanSharp.Core.Analyzer
{
    /// <summary>
    /// Classifies the semantic context of code positions (executable code, comments, string literals, markup).
    /// Prevents rules targeting executable logic from falsely firing on comments or documentation text.
    /// </summary>
    public enum CodeElementKind
    {
        ExecutableCode,
        Comment,
        Documentation,
        StringLiteral,
        Markup,
        Unknown
    }

    /// <summary>
    /// High-performance context classifier and tokenizer that distinguishes executable code
    /// from comments, strings, and markup across C#, JavaScript, ASP.NET, HTML, CSS, and XML files.
    /// </summary>
    public static class CodeContextClassifier
    {
        private class TextSpan
        {
            public int Start { get; set; }
            public int End { get; set; }
            public CodeElementKind Kind { get; set; }
        }

        private class FileClassificationCache
        {
            public List<TextSpan> Spans { get; } = new List<TextSpan>();
            public HashSet<int> FullCommentLines { get; } = new HashSet<int>();
        }

        private static readonly ConcurrentDictionary<string, FileClassificationCache> Cache =
            new ConcurrentDictionary<string, FileClassificationCache>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Clears the classification cache.
        /// </summary>
        public static void ClearCache()
        {
            Cache.Clear();
        }

        /// <summary>
        /// Gets the semantic classification for a character index in a file context.
        /// </summary>
        public static CodeElementKind GetClassification(FileContext context, int characterIndex)
        {
            if (context == null || characterIndex < 0 || string.IsNullOrEmpty(context.RawContent) || characterIndex >= context.RawContent.Length)
                return CodeElementKind.Unknown;

            var fileCache = GetOrCreateCache(context);
            if (fileCache == null || fileCache.Spans.Count == 0)
            {
                return CodeElementKind.ExecutableCode;
            }

            // Binary search for matching span
            int low = 0;
            int high = fileCache.Spans.Count - 1;
            while (low <= high)
            {
                int mid = low + ((high - low) >> 1);
                var span = fileCache.Spans[mid];
                if (characterIndex >= span.Start && characterIndex < span.End)
                {
                    return span.Kind;
                }
                if (characterIndex < span.Start)
                {
                    high = mid - 1;
                }
                else
                {
                    low = mid + 1;
                }
            }

            return CodeElementKind.ExecutableCode;
        }

        /// <summary>
        /// Checks if a character index is inside a comment or documentation trivia.
        /// </summary>
        public static bool IsComment(FileContext context, int characterIndex)
        {
            var kind = GetClassification(context, characterIndex);
            return kind == CodeElementKind.Comment || kind == CodeElementKind.Documentation;
        }

        /// <summary>
        /// Checks if a 1-based line number consists entirely of comments or whitespace.
        /// </summary>
        public static bool IsCommentOnlyLine(FileContext context, int lineNumber1Based)
        {
            if (context == null || context.Lines == null || lineNumber1Based < 1 || lineNumber1Based > context.Lines.Length)
                return false;

            string line = context.Lines[lineNumber1Based - 1].Trim();
            if (string.IsNullOrEmpty(line)) return false;

            var fileCache = GetOrCreateCache(context);
            if (fileCache != null && fileCache.FullCommentLines.Contains(lineNumber1Based))
            {
                return true;
            }

            // Quick syntactic fallback checks
            if (line.StartsWith("//") || line.StartsWith("/*") || line.StartsWith("*") || line.StartsWith("///") ||
                line.StartsWith("<!--") || line.StartsWith("<%--"))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Checks if a character index is inside a string literal.
        /// </summary>
        public static bool IsStringLiteral(FileContext context, int characterIndex)
        {
            return GetClassification(context, characterIndex) == CodeElementKind.StringLiteral;
        }

        /// <summary>
        /// Checks if a character index is in active executable code (not comment, not documentation).
        /// </summary>
        public static bool IsExecutableCode(FileContext context, int characterIndex, bool allowStrings = true)
        {
            var kind = GetClassification(context, characterIndex);
            if (kind == CodeElementKind.Comment || kind == CodeElementKind.Documentation)
                return false;

            if (!allowStrings && kind == CodeElementKind.StringLiteral)
                return false;

            return true;
        }

        private static FileClassificationCache GetOrCreateCache(FileContext context)
        {
            if (context == null || string.IsNullOrEmpty(context.RawContent)) return null;

            string cacheKey = (context.FilePath ?? context.FileName ?? "doc") + "_" + context.RawContent.Length + "_" + context.RawContent.GetHashCode();
            if (Cache.TryGetValue(cacheKey, out var existing))
            {
                return existing;
            }

            var newCache = new FileClassificationCache();
            try
            {
                if (context.FileType == FileTypeTokens.CSharp && context.SyntaxTree != null)
                {
                    ClassifyCSharpRoslyn(context, newCache);
                }
                else if (context.FileType == FileTypeTokens.Js)
                {
                    ClassifyJavaScript(context.RawContent, newCache);
                }
                else if (context.FileType == FileTypeTokens.Css)
                {
                    ClassifyCss(context.RawContent, newCache);
                }
                else if (context.FileType == FileTypeTokens.Aspx || context.FileType == FileTypeTokens.Xml || context.FileType == FileTypeTokens.Config)
                {
                    ClassifyMarkup(context.RawContent, newCache);
                }
                else
                {
                    ClassifyGenericText(context.RawContent, newCache);
                }

                // Identify lines that are full comments
                ComputeFullCommentLines(context, newCache);

                Cache[cacheKey] = newCache;
            }
            catch
            {
                // Fail-safe: empty cache allows regular scanning
            }

            return newCache;
        }

        private static void ClassifyCSharpRoslyn(FileContext context, FileClassificationCache cache)
        {
            var root = context.SyntaxTree.GetRoot();

            // 1. Comments and Documentation Trivia
            foreach (var trivia in root.DescendantTrivia())
            {
                var kind = trivia.Kind();
                if (kind == SyntaxKind.SingleLineCommentTrivia || kind == SyntaxKind.MultiLineCommentTrivia)
                {
                    var span = trivia.Span;
                    cache.Spans.Add(new TextSpan { Start = span.Start, End = span.End, Kind = CodeElementKind.Comment });
                }
                else if (kind == SyntaxKind.SingleLineDocumentationCommentTrivia ||
                         kind == SyntaxKind.MultiLineDocumentationCommentTrivia ||
                         kind == SyntaxKind.DocumentationCommentExteriorTrivia)
                {
                    var span = trivia.Span;
                    cache.Spans.Add(new TextSpan { Start = span.Start, End = span.End, Kind = CodeElementKind.Documentation });
                }
            }

            // 2. String literals
            foreach (var token in root.DescendantTokens())
            {
                var kind = token.Kind();
                if (kind == SyntaxKind.StringLiteralToken || kind == SyntaxKind.InterpolatedStringTextToken ||
                    kind == SyntaxKind.CharacterLiteralToken)
                {
                    var span = token.Span;
                    cache.Spans.Add(new TextSpan { Start = span.Start, End = span.End, Kind = CodeElementKind.StringLiteral });
                }
            }

            cache.Spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        private static void ClassifyJavaScript(string text, FileClassificationCache cache)
        {
            int len = text.Length;
            int i = 0;

            while (i < len)
            {
                char c = text[i];

                // Single-line comment //
                if (c == '/' && i + 1 < len && text[i + 1] == '/')
                {
                    int start = i;
                    i += 2;
                    while (i < len && text[i] != '\n' && text[i] != '\r') i++;
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.Comment });
                    continue;
                }

                // Multi-line comment /* ... */
                if (c == '/' && i + 1 < len && text[i + 1] == '*')
                {
                    int start = i;
                    i += 2;
                    while (i + 1 < len && !(text[i] == '*' && text[i + 1] == '/')) i++;
                    if (i + 1 < len) i += 2;
                    else i = len;
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.Comment });
                    continue;
                }

                // String literals '...', "...", `...`
                if (c == '\'' || c == '"' || c == '`')
                {
                    char quote = c;
                    int start = i;
                    i++;
                    while (i < len)
                    {
                        if (text[i] == '\\')
                        {
                            i += 2; // skip escaped character
                            continue;
                        }
                        if (text[i] == quote)
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.StringLiteral });
                    continue;
                }

                i++;
            }

            cache.Spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        private static void ClassifyCss(string text, FileClassificationCache cache)
        {
            int len = text.Length;
            int i = 0;

            while (i < len)
            {
                char c = text[i];
                if (c == '/' && i + 1 < len && text[i + 1] == '*')
                {
                    int start = i;
                    i += 2;
                    while (i + 1 < len && !(text[i] == '*' && text[i + 1] == '/')) i++;
                    if (i + 1 < len) i += 2;
                    else i = len;
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.Comment });
                    continue;
                }

                if (c == '\'' || c == '"')
                {
                    char quote = c;
                    int start = i;
                    i++;
                    while (i < len)
                    {
                        if (text[i] == '\\') { i += 2; continue; }
                        if (text[i] == quote) { i++; break; }
                        i++;
                    }
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.StringLiteral });
                    continue;
                }

                i++;
            }

            cache.Spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        private static void ClassifyMarkup(string text, FileClassificationCache cache)
        {
            int len = text.Length;
            int i = 0;

            while (i < len)
            {
                // ASP.NET Server-side comment <%-- ... --%>
                if (i + 3 < len && text[i] == '<' && text[i + 1] == '%' && text[i + 2] == '-' && text[i + 3] == '-')
                {
                    int start = i;
                    i += 4;
                    while (i + 2 < len && !(text[i] == '-' && text[i + 1] == '-' && text[i + 2] == '%')) i++;
                    if (i + 3 < len && text[i + 3] == '>') i += 4;
                    else if (i + 2 < len) i += 3;
                    else i = len;
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.Comment });
                    continue;
                }

                // HTML / XML comment <!-- ... -->
                if (i + 3 < len && text[i] == '<' && text[i + 1] == '!' && text[i + 2] == '-' && text[i + 3] == '-')
                {
                    int start = i;
                    i += 4;
                    while (i + 2 < len && !(text[i] == '-' && text[i + 1] == '-' && text[i + 2] == '>')) i++;
                    if (i + 2 < len) i += 3;
                    else i = len;
                    cache.Spans.Add(new TextSpan { Start = start, End = i, Kind = CodeElementKind.Comment });
                    continue;
                }

                // Script block <script> ... </script> - classify nested comments
                if (i + 7 < len && text.Substring(i, Math.Min(8, len - i)).Equals("<script", StringComparison.OrdinalIgnoreCase))
                {
                    int tagEnd = text.IndexOf('>', i);
                    if (tagEnd > 0)
                    {
                        int scriptStart = tagEnd + 1;
                        int scriptEnd = text.IndexOf("</script>", scriptStart, StringComparison.OrdinalIgnoreCase);
                        if (scriptEnd > scriptStart)
                        {
                            string scriptContent = text.Substring(scriptStart, scriptEnd - scriptStart);
                            var jsCache = new FileClassificationCache();
                            ClassifyJavaScript(scriptContent, jsCache);
                            foreach (var jsSpan in jsCache.Spans)
                            {
                                cache.Spans.Add(new TextSpan
                                {
                                    Start = scriptStart + jsSpan.Start,
                                    End = scriptStart + jsSpan.End,
                                    Kind = jsSpan.Kind
                                });
                            }
                            i = scriptEnd + "</script>".Length;
                            continue;
                        }
                    }
                }

                i++;
            }

            cache.Spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        private static void ClassifyGenericText(string text, FileClassificationCache cache)
        {
            ClassifyJavaScript(text, cache);
        }

        private static void ComputeFullCommentLines(FileContext context, FileClassificationCache cache)
        {
            if (context.Lines == null) return;

            int currentOffset = 0;
            for (int lineIdx = 0; lineIdx < context.Lines.Length; lineIdx++)
            {
                string line = context.Lines[lineIdx];
                int lineStart = currentOffset;
                int lineEnd = currentOffset + line.Length;
                currentOffset = lineEnd + 1; // approx newline offset

                string trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed)) continue;

                // Check if all non-whitespace characters on this line are within comment spans
                int firstNonWs = lineStart + line.IndexOf(trimmed[0]);
                int lastNonWs = lineStart + line.LastIndexOf(trimmed[trimmed.Length - 1]);

                var startKind = GetClassificationFromSpans(cache.Spans, firstNonWs);
                var endKind = GetClassificationFromSpans(cache.Spans, lastNonWs);

                if ((startKind == CodeElementKind.Comment || startKind == CodeElementKind.Documentation) &&
                    (endKind == CodeElementKind.Comment || endKind == CodeElementKind.Documentation))
                {
                    cache.FullCommentLines.Add(lineIdx + 1);
                }
            }
        }

        private static CodeElementKind GetClassificationFromSpans(List<TextSpan> spans, int index)
        {
            for (int i = 0; i < spans.Count; i++)
            {
                if (index >= spans[i].Start && index < spans[i].End)
                    return spans[i].Kind;
            }
            return CodeElementKind.ExecutableCode;
        }
    }
}
