using Newtonsoft.Json;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ScanSharp.Core.Services
{
    public class CacheService
    {
        private const string CacheFileName = ".scansharp.cache";

        public void SaveCache(string solutionDir, ScanCache cache)
        {
            try
            {
                var cachePath = Path.Combine(solutionDir, CacheFileName);
                var json = JsonConvert.SerializeObject(cache);
                File.WriteAllText(cachePath, json);
            }
            // scansharp-disable-next-line CR012
            catch { /* Best effort */ }
        }

        public ScanCache LoadCache(string solutionDir)
        {
            try
            {
                var cachePath = Path.Combine(solutionDir, CacheFileName);
                if (!File.Exists(cachePath)) return null;

                var json = File.ReadAllText(cachePath);
                return JsonConvert.DeserializeObject<ScanCache>(json);
            }
            // scansharp-disable CR012
            catch { return null; }
            // scansharp-restore CR012
        }

        public string ComputeHash(string filePath)
        {
            using (var md5 = MD5.Create())
            {
                using (var stream = File.OpenRead(filePath))
                {
                    var hash = md5.ComputeHash(stream);
                    return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
                }
            }
        }
    }
}
