using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Network;

namespace UnityArchitect.Systems.Network.Tests
{
    public sealed class UnityConnectivityBackoffTests
    {
        [TestCase(1, 3d)]
        [TestCase(2, 6d)]
        [TestCase(3, 12d)]
        [TestCase(4, 24d)]
        [TestCase(5, 48d)]
        [TestCase(6, 60d)]
        [TestCase(16, 60d)]
        public void OfflineRetryDelay_DoublesUpToCap(int failedProbes, double expected)
        {
            Assert.That(
                UnityConnectivityMonitor.GetOfflineRetryDelaySeconds(3d, failedProbes),
                Is.EqualTo(expected));
        }

        [Test]
        public void OfflineRetryDelay_WhenBaseExceedsCap_UsesBase()
        {
            Assert.That(
                UnityConnectivityMonitor.GetOfflineRetryDelaySeconds(90d, 4),
                Is.EqualTo(90d));
        }
    }
}
