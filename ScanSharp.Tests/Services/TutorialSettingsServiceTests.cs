using System;
using System.IO;
using Xunit;
using ScanSharp.Core.Services;

namespace ScanSharp.Tests.Services
{
    public class TutorialSettingsServiceTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly TutorialSettingsService _service;

        public TutorialSettingsServiceTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "ScanSharp_Test_" + Guid.NewGuid().ToString("N"));
            _service = new TutorialSettingsService();
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, true);
                }
            }
            catch
            {
                // Ignore cleanup errors
            }
        }

        [Fact]
        public void HasSeenTour_WhenFileDoesNotExist_ReturnsFalse()
        {
            // Act
            var result = _service.HasSeenTour(_tempDir);

            // Assert
            Assert.False(result);
        }

        [Fact]
        public void HasSeenTour_WhenPathIsEmptyOrNull_ReturnsFalse()
        {
            // Act & Assert
            Assert.False(_service.HasSeenTour(null));
            Assert.False(_service.HasSeenTour(""));
        }

        [Fact]
        public void MarkTourAsSeen_WritesFileAndHasSeenTourReturnsTrue()
        {
            // Act
            _service.MarkTourAsSeen(_tempDir);
            var result = _service.HasSeenTour(_tempDir);

            // Assert
            Assert.True(result);
            var filePath = Path.Combine(_tempDir, "tutorial_status.json");
            Assert.True(File.Exists(filePath));
        }

        [Fact]
        public void MarkTourAsSeen_WhenPathIsEmptyOrNull_DoesNotThrow()
        {
            // Act & Assert
            // In Xunit, tests fail if they throw, so calling this directly asserts that it does not throw.
            _service.MarkTourAsSeen(null);
            _service.MarkTourAsSeen("");
        }
    }
}
