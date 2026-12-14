using Game.Editor;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Analytics;

namespace Game.Bootstrap.Tests
{
    [NUnit.Framework.Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class AnalyticsConsentBuildValidatorTests
    {
        [TestCase(AnalyticsConsentMode.NeverAsk, true, true)]
        [TestCase(AnalyticsConsentMode.NeverAsk, false, false)]
        [TestCase(AnalyticsConsentMode.AlwaysAsk, true, false)]
        public void FindWarning_OnlyWhenAdsAskAndAnalyticsNeverAsks(
            AnalyticsConsentMode mode, bool adsAsk, bool warns)
        {
            string warning = AnalyticsConsentBuildValidator.FindWarning(new[] { mode }, adsAsk);

            Assert.That(string.IsNullOrEmpty(warning), Is.EqualTo(!warns));
        }
    }
}
