using iText.IO.Image;
using iText.Kernel.Colors;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Draw;
using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Properties;
using iText.Svg.Converter;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Xceed.Words.NET;
using WordAlignment = Xceed.Document.NET.Alignment;
using PdfPageSize = iText.Kernel.Geom.PageSize;

namespace ScanSharp.Core.Report
{
    internal static class DesignDocumentWriter
    {
        private static readonly DeviceRgb HeaderColor = new DeviceRgb(0x11, 0x18, 0x27);
        private static readonly DeviceRgb AccentColor = new DeviceRgb(0x0F, 0x76, 0x8C);
        private static readonly DeviceRgb BodyColor = new DeviceRgb(0x33, 0x41, 0x55);
        private static readonly DeviceRgb MutedColor = new DeviceRgb(0x64, 0x74, 0x8B);
        private static readonly DeviceRgb CalloutBackground = new DeviceRgb(0xE0, 0xF2, 0xF1);
        private static readonly DeviceRgb DividerColor = new DeviceRgb(0xCF, 0xD8, 0xE3);
        private static readonly Regex ImageRegex = new Regex(@"^!\[(?<caption>.*)\]\((?<path>.*)\)$", RegexOptions.Compiled);
        private static readonly Regex NumberedItemRegex = new Regex(@"^\d+\.\s+", RegexOptions.Compiled);

        public static string WriteMarkdown(string outputDirectory, string baseFileName, string content)
        {
            var path = System.IO.Path.Combine(outputDirectory, baseFileName + ".md");
            File.WriteAllText(path, content, Encoding.UTF8);
            return path;
        }

        public static string WritePdf(string outputDirectory, string baseFileName, string title, IEnumerable<string> lines)
        {
            var path = System.IO.Path.Combine(outputDirectory, baseFileName + ".pdf");
            using (var writer = new PdfWriter(path))
            using (var pdfDocument = new PdfDocument(writer))
            using (var document = new iText.Layout.Document(pdfDocument, PdfPageSize.A4))
            {
                document.SetMargins(42f, 50f, 42f, 50f);

                document.Add(new Paragraph(title)
                    .SetFontSize(22f)
                    .SetFontColor(HeaderColor)
                    .SetMarginBottom(10f));

                document.Add(new LineSeparator(new SolidLine(1.3f))
                    .SetStrokeColor(AccentColor)
                    .SetMarginBottom(6f));

                document.Add(new Paragraph("Generated from source structure for architecture review and onboarding.")
                    .SetFontSize(9f)
                    .SetFontColor(MutedColor)
                    .SetMarginBottom(14f));

                foreach (var rawLine in lines)
                {
                    var line = rawLine ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        document.Add(new Paragraph(" ").SetMarginBottom(2f));
                        continue;
                    }

                    if (line.StartsWith("# ", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("## ", StringComparison.Ordinal))
                    {
                        document.Add(new Paragraph(TrimMarkdownHeading(line)).SetFontSize(16f).SetFontColor(HeaderColor).SetMarginTop(12f).SetMarginBottom(5f));
                        continue;
                    }

                    if (line.StartsWith("### ", StringComparison.Ordinal))
                    {
                        document.Add(new Paragraph(TrimMarkdownHeading(line)).SetFontSize(12f).SetFontColor(HeaderColor).SetMarginTop(8f).SetMarginBottom(4f));
                        continue;
                    }

                    if (line.StartsWith("#### ", StringComparison.Ordinal))
                    {
                        document.Add(new Paragraph(TrimMarkdownHeading(line)).SetFontSize(10.5f).SetFontColor(HeaderColor).SetMarginTop(6f).SetMarginBottom(3f));
                        continue;
                    }

                    if (line.StartsWith("> ", StringComparison.Ordinal))
                    {
                        AddPdfCallout(document, line.Substring(2));
                        continue;
                    }

                    if (line == "---")
                    {
                        document.Add(new LineSeparator(new SolidLine(0.8f)).SetStrokeColor(DividerColor).SetMarginTop(2f).SetMarginBottom(6f));
                        continue;
                    }

                    var imageMatch = ImageRegex.Match(line);
                    if (imageMatch.Success)
                    {
                        AddPdfImage(document, pdfDocument, outputDirectory, imageMatch.Groups["path"].Value, imageMatch.Groups["caption"].Value);
                        continue;
                    }

                    if (line.StartsWith("Diagram placeholder:", StringComparison.Ordinal))
                    {
                        document.Add(new Paragraph(TrimInlineMarkdown(line)).SetFontSize(9f).SetFontColor(MutedColor).SetTextAlignment(TextAlignment.CENTER).SetMarginBottom(8f));
                        continue;
                    }

                    if (line.StartsWith("```", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("- ", StringComparison.Ordinal))
                    {
                        document.Add(new Paragraph("- " + TrimInlineMarkdown(line.Substring(2))).SetFontSize(10f).SetFontColor(BodyColor).SetMarginLeft(12f).SetMarginBottom(4f));
                        continue;
                    }

                    if (NumberedItemRegex.IsMatch(line))
                    {
                        document.Add(new Paragraph(TrimInlineMarkdown(line)).SetFontSize(10f).SetFontColor(BodyColor).SetMarginLeft(8f).SetMarginBottom(4f));
                        continue;
                    }

                    document.Add(new Paragraph(TrimInlineMarkdown(line)).SetFontSize(10f).SetFontColor(BodyColor).SetMultipliedLeading(1.2f).SetMarginBottom(4f));
                }
            }

            return path;
        }

        public static string WriteWord(string outputDirectory, string baseFileName, string title, IEnumerable<string> lines)
        {
            var path = System.IO.Path.Combine(outputDirectory, baseFileName + ".docx");
            using (var document = DocX.Create(path))
            {
                document.InsertParagraph(title)
                    .Font("Aptos")
                    .FontSize(22d)
                    .Bold()
                    .Color(System.Drawing.Color.FromArgb(0x11, 0x18, 0x27))
                    .SpacingAfter(8d);

                document.InsertParagraph("Generated from source structure for architecture review and onboarding.")
                    .Font("Aptos")
                    .FontSize(9d)
                    .Italic()
                    .Color(System.Drawing.Color.FromArgb(0x64, 0x74, 0x8B))
                    .SpacingAfter(14d);

                foreach (var rawLine in lines)
                {
                    var line = rawLine ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        document.InsertParagraph(string.Empty).SpacingAfter(2d);
                        continue;
                    }

                    if (line.StartsWith("# ", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("## ", StringComparison.Ordinal))
                    {
                        document.InsertParagraph(TrimMarkdownHeading(line)).Font("Aptos").Bold().FontSize(16d).Color(System.Drawing.Color.FromArgb(0x11, 0x18, 0x27)).SpacingBefore(10d).SpacingAfter(4d);
                        continue;
                    }

                    if (line.StartsWith("### ", StringComparison.Ordinal))
                    {
                        document.InsertParagraph(TrimMarkdownHeading(line)).Font("Aptos").Bold().FontSize(12d).Color(System.Drawing.Color.FromArgb(0x11, 0x18, 0x27)).SpacingBefore(6d).SpacingAfter(3d);
                        continue;
                    }

                    if (line.StartsWith("#### ", StringComparison.Ordinal))
                    {
                        document.InsertParagraph(TrimMarkdownHeading(line)).Font("Aptos").Bold().FontSize(10.5d).Color(System.Drawing.Color.FromArgb(0x11, 0x18, 0x27)).SpacingBefore(4d).SpacingAfter(2d);
                        continue;
                    }

                    if (line.StartsWith("> ", StringComparison.Ordinal))
                    {
                        document.InsertParagraph(TrimInlineMarkdown(line.Substring(2))).Font("Aptos").Bold().FontSize(10d).Italic().Color(System.Drawing.Color.FromArgb(0x0F, 0x76, 0x8C)).SpacingAfter(6d);
                        continue;
                    }

                    if (line == "---")
                    {
                        document.InsertParagraph(string.Empty).SpacingAfter(4d);
                        continue;
                    }

                    var imageMatch = ImageRegex.Match(line);
                    if (imageMatch.Success)
                    {
                        AddWordImage(document, outputDirectory, imageMatch.Groups["path"].Value, imageMatch.Groups["caption"].Value);
                        continue;
                    }

                    if (line.StartsWith("Diagram placeholder:", StringComparison.Ordinal))
                    {
                        var placeholder = document.InsertParagraph(TrimInlineMarkdown(line)).Font("Aptos").Italic().FontSize(9d).Color(System.Drawing.Color.FromArgb(0x64, 0x74, 0x8B));
                        placeholder.Alignment = WordAlignment.center;
                        placeholder.SpacingAfter(8d);
                        continue;
                    }

                    if (line.StartsWith("```", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("- ", StringComparison.Ordinal))
                    {
                        document.InsertParagraph("- " + TrimInlineMarkdown(line.Substring(2))).Font("Aptos").FontSize(10d).Color(System.Drawing.Color.FromArgb(0x33, 0x41, 0x55)).SpacingAfter(4d);
                        continue;
                    }

                    if (NumberedItemRegex.IsMatch(line))
                    {
                        document.InsertParagraph(TrimInlineMarkdown(line)).Font("Aptos").FontSize(10d).Color(System.Drawing.Color.FromArgb(0x33, 0x41, 0x55)).SpacingAfter(4d);
                        continue;
                    }

                    document.InsertParagraph(TrimInlineMarkdown(line)).Font("Aptos").FontSize(10d).Color(System.Drawing.Color.FromArgb(0x33, 0x41, 0x55)).SpacingAfter(4d);
                }

                document.Save();
            }

            return path;
        }

        private static void AddPdfCallout(iText.Layout.Document document, string text)
        {
            var table = new Table(UnitValue.CreatePercentArray(1)).UseAllAvailableWidth().SetMarginTop(4f).SetMarginBottom(8f);
            var cell = new Cell()
                .Add(new Paragraph(TrimInlineMarkdown(text)).SetFontSize(10f).SetFontColor(HeaderColor))
                .SetBackgroundColor(CalloutBackground)
                .SetBorder(Border.NO_BORDER)
                .SetBorderLeft(new SolidBorder(AccentColor, 3f))
                .SetPadding(10f);
            table.AddCell(cell);
            document.Add(table);
        }

        private static void AddPdfImage(iText.Layout.Document document, PdfDocument pdfDocument, string outputDirectory, string imagePath, string caption)
        {
            var resolvedPath = ResolveImagePath(outputDirectory, imagePath);
            if (!File.Exists(resolvedPath))
            {
                document.Add(new Paragraph("Diagram unavailable: " + caption).SetFontSize(9f).SetFontColor(MutedColor).SetTextAlignment(TextAlignment.CENTER).SetMarginBottom(6f));
                return;
            }

            Image image;
            if (string.Equals(System.IO.Path.GetExtension(resolvedPath), ".svg", StringComparison.OrdinalIgnoreCase))
            {
                using (var svgStream = File.OpenRead(resolvedPath))
                {
                    image = SvgConverter.ConvertToImage(svgStream, pdfDocument);
                }
            }
            else
            {
                image = new Image(ImageDataFactory.Create(resolvedPath));
            }

            image.ScaleToFit(PdfPageSize.A4.GetWidth() - 120f, 420f);
            image.SetHorizontalAlignment(HorizontalAlignment.CENTER);
            image.SetMarginTop(8f);
            image.SetMarginBottom(4f);
            document.Add(image);
            document.Add(new Paragraph(caption).SetFontSize(9f).SetFontColor(MutedColor).SetTextAlignment(TextAlignment.CENTER).SetMarginBottom(12f));
        }

        private static void AddWordImage(DocX document, string outputDirectory, string imagePath, string caption)
        {
            var resolvedPath = ResolveImagePath(outputDirectory, imagePath);
            if (!File.Exists(resolvedPath))
            {
                var missingParagraph = document.InsertParagraph("Diagram unavailable: " + caption).Font("Aptos").Italic().FontSize(9d).Color(System.Drawing.Color.FromArgb(0x64, 0x74, 0x8B));
                missingParagraph.Alignment = WordAlignment.center;
                return;
            }

            if (string.Equals(System.IO.Path.GetExtension(resolvedPath), ".svg", StringComparison.OrdinalIgnoreCase))
            {
                var noteParagraph = document.InsertParagraph("Diagram saved as scalable SVG: " + System.IO.Path.GetFileName(resolvedPath)).Font("Aptos").Italic().FontSize(9d).Color(System.Drawing.Color.FromArgb(0x64, 0x74, 0x8B));
                noteParagraph.Alignment = WordAlignment.center;
                noteParagraph.SpacingAfter(4d);

                var svgCaptionParagraph = document.InsertParagraph(caption).Font("Aptos").Italic().FontSize(9d).Color(System.Drawing.Color.FromArgb(0x64, 0x74, 0x8B));
                svgCaptionParagraph.Alignment = WordAlignment.center;
                svgCaptionParagraph.SpacingAfter(10d);
                return;
            }

            var image = document.AddImage(resolvedPath);
            var picture = image.CreatePicture();
            var maxWidth = 520d;
            if (picture.Width > maxWidth && picture.Width > 0)
            {
                var ratio = maxWidth / picture.Width;
                picture.Width = (int)Math.Round(picture.Width * ratio);
                picture.Height = (int)Math.Round(picture.Height * ratio);
            }

            var paragraph = document.InsertParagraph();
            paragraph.Alignment = WordAlignment.center;
            paragraph.AppendPicture(picture);
            paragraph.SpacingAfter(4d);

            var captionParagraph = document.InsertParagraph(caption).Font("Aptos").Italic().FontSize(9d).Color(System.Drawing.Color.FromArgb(0x64, 0x74, 0x8B));
            captionParagraph.Alignment = WordAlignment.center;
            captionParagraph.SpacingAfter(10d);
        }

        private static string TrimMarkdownHeading(string line)
        {
            return line.TrimStart('#', ' ');
        }

        private static string TrimInlineMarkdown(string line)
        {
            return line.Replace("**", string.Empty).Replace("`", string.Empty);
        }

        private static string ResolveImagePath(string outputDirectory, string imagePath)
        {
            if (System.IO.Path.IsPathRooted(imagePath))
            {
                return imagePath;
            }

            return System.IO.Path.Combine(outputDirectory, imagePath);
        }
    }
}
