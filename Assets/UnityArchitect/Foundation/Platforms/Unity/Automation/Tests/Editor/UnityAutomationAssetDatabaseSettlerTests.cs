using System;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationAssetDatabaseSettlerTests
    {
        private static readonly TimeSpan QuietPeriod =
            TimeSpan.FromSeconds(2d);

        [Test]
        public void IsSettled_WhenVersionsRemainQuiet_ReturnsTrue()
        {
            DateTime startedUtc = DateTime.UtcNow;
            UnityAutomationAssetDatabaseSettler settler =
                new UnityAutomationAssetDatabaseSettler(QuietPeriod);

            bool initial = settler.IsSettled(
                "request-a",
                startedUtc,
                startedUtc,
                10,
                20);
            bool settled = settler.IsSettled(
                "request-a",
                startedUtc.Add(QuietPeriod),
                startedUtc,
                10,
                20);

            Assert.That(initial, Is.False);
            Assert.That(settled, Is.True);
        }

        [Test]
        public void IsSettled_BeforeMinimumSettleTime_ReturnsFalse()
        {
            DateTime startedUtc = DateTime.UtcNow;
            UnityAutomationAssetDatabaseSettler settler =
                new UnityAutomationAssetDatabaseSettler(QuietPeriod);

            settler.IsSettled(
                "request-a",
                startedUtc,
                startedUtc.AddSeconds(3d),
                10,
                20);

            bool settled = settler.IsSettled(
                "request-a",
                startedUtc.Add(QuietPeriod),
                startedUtc.AddSeconds(3d),
                10,
                20);

            Assert.That(settled, Is.False);
        }

        [Test]
        public void IsSettled_WhenDependencyVersionChanges_ResetsQuietPeriod()
        {
            AssertVersionChangeResetsQuietPeriod(
                initialDependencyVersion: 10,
                changedDependencyVersion: 11,
                initialProcessedVersion: 20,
                changedProcessedVersion: 20);
        }

        [Test]
        public void IsSettled_WhenProcessedVersionChanges_ResetsQuietPeriod()
        {
            AssertVersionChangeResetsQuietPeriod(
                initialDependencyVersion: 10,
                changedDependencyVersion: 10,
                initialProcessedVersion: 20,
                changedProcessedVersion: 21);
        }

        [Test]
        public void IsSettled_WhenRequestTokenChanges_ResetsQuietPeriod()
        {
            DateTime startedUtc = DateTime.UtcNow;
            UnityAutomationAssetDatabaseSettler settler =
                new UnityAutomationAssetDatabaseSettler(QuietPeriod);

            settler.IsSettled(
                "request-a",
                startedUtc,
                startedUtc,
                10,
                20);

            bool settled = settler.IsSettled(
                "request-b",
                startedUtc.Add(QuietPeriod),
                startedUtc,
                10,
                20);

            Assert.That(settled, Is.False);
        }

        private static void AssertVersionChangeResetsQuietPeriod(
            uint initialDependencyVersion,
            uint changedDependencyVersion,
            uint initialProcessedVersion,
            uint changedProcessedVersion)
        {
            DateTime startedUtc = DateTime.UtcNow;
            UnityAutomationAssetDatabaseSettler settler =
                new UnityAutomationAssetDatabaseSettler(QuietPeriod);

            settler.IsSettled(
                "request-a",
                startedUtc,
                startedUtc,
                initialDependencyVersion,
                initialProcessedVersion);

            bool settled = settler.IsSettled(
                "request-a",
                startedUtc.Add(QuietPeriod),
                startedUtc,
                changedDependencyVersion,
                changedProcessedVersion);

            Assert.That(settled, Is.False);
        }
    }
}
