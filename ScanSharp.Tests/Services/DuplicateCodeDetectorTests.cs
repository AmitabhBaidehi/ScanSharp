using ScanSharp.Core.Services;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace ScanSharp.Tests.Services
{
    /// <summary>
    /// Verifies the structural duplicate code detector.
    /// </summary>
    public class DuplicateCodeDetectorTests
    {
        [Fact]
        public void Detector_ShouldDetect_IdenticalMethods_WithRenamedVariables()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);

            try
            {
                string file1 = Path.Combine(tempDir, "File1.cs");
                string file1Content = @"
using System;
public class Class1
{
    public int CalculateSum(int firstVal, int secondVal)
    {
        int resultSum = firstVal + secondVal;
        resultSum += 10;
        resultSum *= 2;
        Console.WriteLine(resultSum);
        return resultSum;
    }
}";
                File.WriteAllText(file1, file1Content);

                string file2 = Path.Combine(tempDir, "File2.cs");
                string file2Content = @"
using System;
public class Class2
{
    public int AddNumbers(int x, int y)
    {
        int z = x + y;
        z += 10;
        z *= 2;
        Console.WriteLine(z);
        return z;
    }
}";
                File.WriteAllText(file2, file2Content);

                var detector = new DuplicateCodeDetectorService();
                var results = detector.FindDuplicates(new[] { file1, file2 }.ToList(), lineThreshold: 4);

                Assert.Single(results);
                var group = results[0];
                Assert.Equal(2, group.Locations.Count);
                Assert.Contains(group.Locations, l => l.MethodName == "CalculateSum");
                Assert.Contains(group.Locations, l => l.MethodName == "AddNumbers");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void Detector_ShouldIgnore_Methods_BelowLineThreshold()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);

            try
            {
                string file1 = Path.Combine(tempDir, "File1.cs");
                string file1Content = @"
public class Class1
{
    public int ShortMethod1(int a, int b)
    {
        return a + b;
    }
}";
                File.WriteAllText(file1, file1Content);

                string file2 = Path.Combine(tempDir, "File2.cs");
                string file2Content = @"
public class Class2
{
    public int ShortMethod2(int x, int y)
    {
        return x + y;
    }
}";
                File.WriteAllText(file2, file2Content);

                var detector = new DuplicateCodeDetectorService();
                var results = detector.FindDuplicates(new[] { file1, file2 }.ToList(), lineThreshold: 6);

                Assert.Empty(results);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void Detector_ShouldNotFlag_GenuinelyDifferentMethods()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);

            try
            {
                string file1 = Path.Combine(tempDir, "File1.cs");
                string file1Content = @"
using System;
public class Class1
{
    public void ProcessData1(int count)
    {
        int temp = count * 2;
        temp += 100;
        Console.WriteLine(temp);
        if (temp > 500)
        {
            Console.WriteLine(""Large"");
        }
    }
}";
                File.WriteAllText(file1, file1Content);

                string file2 = Path.Combine(tempDir, "File2.cs");
                string file2Content = @"
using System;
public class Class2
{
    public void ProcessData2(int count)
    {
        int val = count / 2;
        val -= 50;
        Console.WriteLine(val);
        while (val < 10)
        {
            val++;
        }
    }
}";
                File.WriteAllText(file2, file2Content);

                var detector = new DuplicateCodeDetectorService();
                var results = detector.FindDuplicates(new[] { file1, file2 }.ToList(), lineThreshold: 4);

                Assert.Empty(results);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void Detector_ShouldGroup_MethodsDuplicatedThreeOrMoreTimes_InSingleGroup()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);

            try
            {
                string file1 = Path.Combine(tempDir, "File1.cs");
                string file1Content = @"
using System;
public class Class1
{
    public int DoWork1(int a, int b)
    {
        int res = a * b;
        res += 5;
        res -= 2;
        Console.WriteLine(res);
        return res;
    }
}";
                File.WriteAllText(file1, file1Content);

                string file2 = Path.Combine(tempDir, "File2.cs");
                string file2Content = @"
using System;
public class Class2
{
    public int DoWork2(int x, int y)
    {
        int val = x * y;
        val += 5;
        val -= 2;
        Console.WriteLine(val);
        return val;
    }
}";
                File.WriteAllText(file2, file2Content);

                string file3 = Path.Combine(tempDir, "File3.cs");
                string file3Content = @"
using System;
public class Class3
{
    public int DoWork3(int foo, int bar)
    {
        int result = foo * bar;
        result += 5;
        result -= 2;
        Console.WriteLine(result);
        return result;
    }
}";
                File.WriteAllText(file3, file3Content);

                var detector = new DuplicateCodeDetectorService();
                var results = detector.FindDuplicates(new[] { file1, file2, file3 }.ToList(), lineThreshold: 4);

                Assert.Single(results);
                var group = results[0];
                Assert.Equal(3, group.Locations.Count);
                Assert.Contains(group.Locations, l => l.MethodName == "DoWork1");
                Assert.Contains(group.Locations, l => l.MethodName == "DoWork2");
                Assert.Contains(group.Locations, l => l.MethodName == "DoWork3");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public async System.Threading.Tasks.Task Detector_ShouldDetectDuplicates_WhenCachedFilesAreUnchanged()
        {
            var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempDir);

            var solutionDir = Path.Combine(tempDir, "Solution");
            Directory.CreateDirectory(solutionDir);

            try
            {

                // Create two duplicate files
                string file1 = Path.Combine(solutionDir, "File1.cs");
                string file1Content = @"
public class Class1
{
    public int CalculateSum(int firstVal, int secondVal)
    {
        int resultSum = firstVal + secondVal;
        resultSum += 10;
        resultSum *= 2;
        System.Console.WriteLine(resultSum);
        resultSum -= 5;
        resultSum += 1;
        return resultSum;
    }
}";
                File.WriteAllText(file1, file1Content);

                string file2 = Path.Combine(solutionDir, "File2.cs");
                string file2Content = @"
public class Class2
{
    public int AddNumbers(int x, int y)
    {
        int z = x + y;
        z += 10;
        z *= 2;
        System.Console.WriteLine(z);
        z -= 5;
        z += 1;
        return z;
    }
}";
                File.WriteAllText(file2, file2Content);

                // Create an unrelated file
                string fileUnrelated = Path.Combine(solutionDir, "Unrelated.cs");
                string unrelatedContent = @"
public class UnrelatedClass
{
    public void DoSomething()
    {
        System.Console.WriteLine(""Initial version"");
    }
}";
                File.WriteAllText(fileUnrelated, unrelatedContent);

                // Run scan #1 (initial scan, populates cache)
                var rulesPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "rules.json");
                var scanner = ScanSharp.Core.Scanner.ScannerFactory.CreateDefault(rulesPath);
                var solutionModel = await scanner.ScanFolderAsync(solutionDir);
                
                var result1 = await scanner.ScanAsync(solutionModel, new Progress<ScanSharp.Core.Scanner.ScanProgressReport>(_ => {}));
                Assert.Single(result1.DuplicateBlocks);

                // Verify Cache was populated
                string cacheFilePath = Path.Combine(solutionDir, ".scansharp.cache");
                if (!File.Exists(cacheFilePath))
                {
                    cacheFilePath = Path.Combine(tempDir, ".scansharp.cache");
                }
                Assert.True(File.Exists(cacheFilePath));

                // Modify ONLY the unrelated file on disk (changes its hash, invalidates its cache entry)
                string updatedUnrelatedContent = @"
public class UnrelatedClass
{
    public void DoSomething()
    {
        System.Console.WriteLine(""Updated version of unrelated file!"");
    }
}";
                File.WriteAllText(fileUnrelated, updatedUnrelatedContent);

                // Run scan #2 (re-scan)
                var solutionModel2 = await scanner.ScanFolderAsync(solutionDir);
                var result2 = await scanner.ScanAsync(solutionModel2, new Progress<ScanSharp.Core.Scanner.ScanProgressReport>(_ => {}));

                // Verify duplicates are STILL detected even though File1 and File2 were cached/unchanged
                Assert.Single(result2.DuplicateBlocks);
                var group = result2.DuplicateBlocks[0];
                Assert.Equal(2, group.Locations.Count);
                Assert.Contains(group.Locations, l => l.MethodName == "CalculateSum");
                Assert.Contains(group.Locations, l => l.MethodName == "AddNumbers");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
