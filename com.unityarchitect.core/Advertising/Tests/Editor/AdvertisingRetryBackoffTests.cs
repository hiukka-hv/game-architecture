using NUnit.Framework;

namespace UnityArchitect.Systems.Advertising.Tests
{
    public sealed class AdvertisingRetryBackoffTests
    {
        [TestCase(1, 1d)]
        [TestCase(2, 2d)]
        [TestCase(3, 4d)]
        [TestCase(0, 1d)]
        public void GetDelaySeconds_DoublesPerAttempt(int attempt, double expected)
        {
            Assert.AreEqual(expected, AdvertisingRetryBackoff.GetDelaySeconds(attempt, 60d));
        }

        [Test]
        public void GetDelaySeconds_IsCappedByMaximum()
        {
            Assert.AreEqual(30d, AdvertisingRetryBackoff.GetDelaySeconds(10, 30d));
        }
    }
}
