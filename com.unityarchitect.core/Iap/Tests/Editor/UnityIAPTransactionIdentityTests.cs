using NUnit.Framework;
using UnityArchitect.Platforms.Unity.IAP;

namespace UnityArchitect.IAP.Tests
{
    public sealed class UnityIAPTransactionIdentityTests
    {
        [TestCase("transaction-123", "transaction-123")]
        [TestCase("  transaction-123  ", "transaction-123")]
        [TestCase("\ttransaction-123\r\n", "transaction-123")]
        [TestCase("Transaction-ABC", "Transaction-ABC")]
        [TestCase("000123", "000123")]
        public void TryResolve_WhenTransactionIdExists_PreservesCanonicalToken(string transactionId, string expected)
        {
            Assert.That(UnityIAPTransactionIdentity.TryResolve(transactionId, out string token), Is.True);
            Assert.That(token, Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \t\r\n ")]
        public void TryResolve_WhenTransactionIdMissing_RejectsIdentity(string transactionId)
        {
            Assert.That(UnityIAPTransactionIdentity.TryResolve(transactionId, out string token), Is.False);
            Assert.That(token, Is.Empty);
        }

        [Test]
        public void TryResolve_WhenRenewalTransactionsDiffer_PreservesDistinctTokens()
        {
            Assert.That(UnityIAPTransactionIdentity.TryResolve("initial-transaction", out string original), Is.True);
            Assert.That(UnityIAPTransactionIdentity.TryResolve("renewal-transaction", out string renewal), Is.True);
            Assert.That(renewal, Is.Not.EqualTo(original));
        }

        [Test]
        public void TryResolve_WhenIdentityDiffersByCase_PreservesOrdinalIdentity()
        {
            Assert.That(UnityIAPTransactionIdentity.TryResolve("transaction-a", out string lower), Is.True);
            Assert.That(UnityIAPTransactionIdentity.TryResolve("transaction-A", out string upper), Is.True);
            Assert.That(upper, Is.Not.EqualTo(lower));
        }
    }
}
