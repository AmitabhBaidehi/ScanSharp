using ScanSharp.Core.Scanner;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ScanSharp.TestRunner
{
    class Program
    {
        static async Task Main(string[] args)
        {
            try
            {
                // Priority: command-line arg > environment variable > prompt
                string targetPath = null;

                if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
                {
                    targetPath = args[0];
                }
                else
                {
                    targetPath = Environment.GetEnvironmentVariable("SCANSHARP_TARGET");
                }

                if (string.IsNullOrWhiteSpace(targetPath))
                {
                    Console.Write("Enter solution/folder path to scan: ");
                    targetPath = Console.ReadLine();
                }

                if (string.IsNullOrWhiteSpace(targetPath))
                {
                    Console.WriteLine("ERROR: No target path provided.");
                    Console.WriteLine("Usage: TestRunner.exe <path>");
                    Console.WriteLine("  or set SCANSHARP_TARGET environment variable.");
                    return;
                }

                Console.WriteLine($"Starting E2E Test on: {targetPath}");

                var scanner = ScannerFactory.CreateDefault();
                var solution = await scanner.ScanFolderAsync(targetPath, CancellationToken.None);

                Console.WriteLine($"Discovered {solution.Projects.Count} projects with {solution.TotalFileCount} total files.");

                var progress = new Progress<ScanProgressReport>(p =>
                {
                    Console.Write($"\rScanning: {p.FilesScanned}/{p.TotalFiles} ({p.CurrentFile})    ");
                });

                var result = await scanner.ScanAsync(solution, progress, CancellationToken.None);
                Console.WriteLine("\n\nScan Complete!");
                Console.WriteLine($"Issues Found: {result.Issues.Count}");
                Console.WriteLine($"Quality Score: {result.Score.OverallScore}/100 ({result.Score.Grade})");

                Console.WriteLine("\nTop Issues:");
                foreach (var issue in result.Issues
                    .OrderByDescending(i => i.Severity)
                    .Take(10))
                {
                    Console.WriteLine($"[{issue.RuleId}] {issue.Severity} - {issue.FileName}:{issue.LineNumber} - {issue.Description}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\nERROR: {ex}");
            }
        }
    }
}
