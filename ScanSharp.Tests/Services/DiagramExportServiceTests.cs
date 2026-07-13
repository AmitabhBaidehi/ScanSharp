using ScanSharp.UI.Services;
using System;
using System.IO;
using Xunit;

namespace ScanSharp.Tests.Services
{
    public class DiagramExportServiceTests
    {
        [Fact]
        public void WriteSvg_ShouldPersistNonEmptySvg()
        {
            var service = new DiagramExportService();
            var path = Path.Combine(Path.GetTempPath(), "ScanSharp_" + Guid.NewGuid().ToString("N") + ".svg");

            try
            {
                service.WriteSvg(path, "<svg xmlns=\"http://www.w3.org/2000/svg\"><rect width=\"10\" height=\"10\"/></svg>");

                Assert.True(File.Exists(path));
                Assert.Contains("<svg", File.ReadAllText(path));
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void WritePng_ShouldPersistBytesFromBase64Payload()
        {
            var service = new DiagramExportService();
            var path = Path.Combine(Path.GetTempPath(), "ScanSharp_" + Guid.NewGuid().ToString("N") + ".png");
            var onePixelPngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9sR4V9kAAAAASUVORK5CYII=";

            try
            {
                service.WritePng(path, onePixelPngBase64);

                Assert.True(File.Exists(path));
                Assert.True(new FileInfo(path).Length > 0);
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void DecodeScriptString_ShouldHandleQuotedJsonString()
        {
            var service = new DiagramExportService();
            var decoded = service.DecodeScriptString("\"plain-value\"");
            Assert.Equal("plain-value", decoded);
        }

        [Fact]
        public void DecodeScriptString_ShouldHandleJsonObjectPayload()
        {
            var service = new DiagramExportService();
            var decoded = service.DecodeScriptString("{\"result\":\"<svg></svg>\"}");
            Assert.Equal("<svg></svg>", decoded);
        }
    }
}
