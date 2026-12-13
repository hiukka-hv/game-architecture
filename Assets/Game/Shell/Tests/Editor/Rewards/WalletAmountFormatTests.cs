using Game.Rewards;
using NUnit.Framework;

namespace Game.Tests.Rewards
{
    public sealed class WalletAmountFormatTests
    {
        [TestCase(7600, 0, "7,600")]
        [TestCase(99999, 100000, "99,999")]
        [TestCase(100000, 100000, "100K")]
        [TestCase(12999, 10000, "12.9K")]
        [TestCase(1250000, 100000, "1.2M")]
        [TestCase(3000000000, 100000, "3B")]
        public void Format_WritesInFullBelowTheThresholdAndShortensFromIt(long amount, long compactFrom, string text)
        {
            Assert.That(WalletAmountFormat.Format(amount, compactFrom), Is.EqualTo(text));
        }
    }
}
