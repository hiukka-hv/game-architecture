using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor.Tests
{
    public sealed class OptimizationBuildReportStoreTests
    {
        [Test]
        public void WriteThenRead_WhenReplacingReport_RoundTripsAtomically()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                var store = new OptimizationBuildReportStore(directory);
                OptimizationBuildReportStore.StoredReport first =
                    CreateReport(1000L);
                OptimizationBuildReportStore.StoredReport replacement =
                    CreateReport(2000L);

                Assert.That(store.TryWrite(first, out string firstError),
                    Is.True,
                    firstError);
                Assert.That(
                    store.TryWrite(replacement, out string replaceError),
                    Is.True,
                    replaceError);
                Assert.That(
                    store.TryRead(
                        BuildTarget.StandaloneWindows64,
                        out OptimizationBuildReportStore.StoredReport loaded,
                        out string readError),
                    Is.True,
                    readError);
                Assert.That(loaded.totalBytes, Is.EqualTo(2000L));
                Assert.That(loaded.hasPackedAssetDetails, Is.True);
                Assert.That(loaded.assets.Count, Is.EqualTo(1));
                Assert.That(loaded.assets[0].assetPath,
                    Is.EqualTo("Assets/Textures/Hero.png"));
                Assert.That(
                    Directory.GetFiles(directory, "*.tmp").Length,
                    Is.Zero);
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        [Test]
        public void TryWrite_WhenSchemaIsUnsupported_RejectsReport()
        {
            string directory = CreateTemporaryDirectory();
            try
            {
                var store = new OptimizationBuildReportStore(directory);
                OptimizationBuildReportStore.StoredReport report =
                    CreateReport(1000L);
                report.schemaVersion++;

                Assert.That(store.TryWrite(report, out string error), Is.False);
                Assert.That(error, Does.Contain("schema"));
                Assert.That(Directory.Exists(directory), Is.False);
            }
            finally
            {
                DeleteTemporaryDirectory(directory);
            }
        }

        [Test]
        public void TryValidate_WhenTargetDiffers_RejectsReport()
        {
            OptimizationBuildReportStore.StoredReport report =
                CreateReport(1000L);

            Assert.That(
                OptimizationBuildReportStore.TryValidate(
                    report,
                    BuildTarget.WebGL,
                    out string error),
                Is.False);
            Assert.That(error, Does.Contain("target"));
        }

        [Test]
        public void TryValidate_WhenBuildWasNotSuccessful_RejectsReport()
        {
            OptimizationBuildReportStore.StoredReport report =
                CreateReport(1000L);
            report.succeeded = false;

            Assert.That(
                OptimizationBuildReportStore.TryValidate(
                    report,
                    BuildTarget.StandaloneWindows64,
                    out string error),
                Is.False);
            Assert.That(error, Does.Contain("successful"));
        }

        [Test]
        public void TryValidate_WhenTargetGroupDiffers_RejectsReport()
        {
            OptimizationBuildReportStore.StoredReport report =
                CreateReport(1000L);
            report.group = (int)BuildTargetGroup.WebGL;

            Assert.That(
                OptimizationBuildReportStore.TryValidate(
                    report,
                    BuildTarget.StandaloneWindows64,
                    out string error),
                Is.False);
            Assert.That(error, Does.Contain("metadata"));
        }

        private static OptimizationBuildReportStore.StoredReport CreateReport(
            long totalBytes)
        {
            return new OptimizationBuildReportStore.StoredReport
            {
                schemaVersion =
                    OptimizationBuildReportStore.CurrentSchemaVersion,
                succeeded = true,
                hasPackedAssetDetails = true,
                target = (int)BuildTarget.StandaloneWindows64,
                group = (int)BuildTargetGroup.Standalone,
                targetName = BuildTarget.StandaloneWindows64.ToString(),
                buildEndedAtUtcTicks =
                    new DateTime(2026, 8, 31, 12, 0, 0, DateTimeKind.Utc)
                        .Ticks,
                totalBytes = totalBytes,
                outputPath = "Build/Example",
                assets = new List<
                    OptimizationBuildReportStore.StoredAsset>
                {
                    new OptimizationBuildReportStore.StoredAsset
                    {
                        assetPath = "Assets/Textures/Hero.png",
                        packedBytes = 512L
                    }
                }
            };
        }

        private static string CreateTemporaryDirectory()
        {
            return Path.Combine(
                Path.GetTempPath(),
                "UnityArchitect-Optimization-" +
                Guid.NewGuid().ToString("N"));
        }

        private static void DeleteTemporaryDirectory(string directory)
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
