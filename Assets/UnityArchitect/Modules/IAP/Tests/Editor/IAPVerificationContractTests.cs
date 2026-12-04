using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPVerificationContractTests
    {
        [TestCase(IAPPurchaseVerificationDecision.Deferred)]
        [TestCase(IAPPurchaseVerificationDecision.Rejected)]
        public async Task ProcessAsync_WhenNotVerified_SkipsFulfillment(
            IAPPurchaseVerificationDecision decision)
        {
            var verifier = new RecordingVerifier
            {
                Result = new IAPPurchaseVerificationResult(decision)
            };
            var fulfillment = new RecordingProcessor();
            var processor = new IAPVerifyingPurchaseProcessor(
                verifier,
                fulfillment);

            IAPPurchaseProcessingResult result =
                await processor.ProcessAsync(CreateOrder(true));

            Assert.That(fulfillment.ProcessCount, Is.Zero);
            Assert.That(
                result.Decision,
                Is.EqualTo(
                    decision == IAPPurchaseVerificationDecision.Rejected
                        ? IAPPurchaseProcessingDecision.Rejected
                        : IAPPurchaseProcessingDecision.Deferred));
        }

        [Test]
        public async Task ProcessAsync_WhenVerified_ReturnsFulfillmentResult()
        {
            var verifier = new RecordingVerifier
            {
                Result = IAPPurchaseVerificationResult.Verified()
            };
            var fulfillment = new RecordingProcessor
            {
                Result = IAPPurchaseProcessingResult.Fulfilled("granted")
            };
            var processor = new IAPVerifyingPurchaseProcessor(
                verifier,
                fulfillment);

            IAPPurchaseProcessingResult result =
                await processor.ProcessAsync(CreateOrder(true));

            Assert.That(fulfillment.ProcessCount, Is.EqualTo(1));
            Assert.That(result.Message, Is.EqualTo("granted"));
        }

        [TestCase(IAPPurchaseVerificationDecision.Verified)]
        [TestCase(IAPPurchaseVerificationDecision.Deferred)]
        [TestCase(IAPPurchaseVerificationDecision.Rejected)]
        public void ProcessAsync_WhenVerifierCancelsBeforeReturning_DoesNotFulfill(IAPPurchaseVerificationDecision decision)
        {
            using var cancellation = new CancellationTokenSource();
            var verifier = new RecordingVerifier
            {
                Result = new IAPPurchaseVerificationResult(decision),
                OnVerify = cancellation.Cancel
            };
            var fulfillment = new RecordingProcessor();
            var processor = new IAPVerifyingPurchaseProcessor(verifier, fulfillment);

            Assert.CatchAsync<OperationCanceledException>(async () => await processor.ProcessAsync(CreateOrder(true), cancellation.Token).ConfigureAwait(false));
            Assert.That(fulfillment.ProcessCount, Is.Zero);
        }

        [Test]
        public void ProcessAsync_WhenVerifierReturnsNull_FailsClosed()
        {
            var processor = new IAPVerifyingPurchaseProcessor(
                new RecordingVerifier(),
                new RecordingProcessor());

            Assert.ThrowsAsync<InvalidOperationException>(
                async () => await processor.ProcessAsync(CreateOrder(true)).ConfigureAwait(false));
        }

        [Test]
        public async Task ServerAsset_WhenProofMissing_DefersWithoutBackendCall()
        {
            TestServerVerificationAsset asset =
                ScriptableObject.CreateInstance<
                    TestServerVerificationAsset>();

            try
            {
                IAPPurchaseVerificationResult result =
                    await asset.VerifyAsync(CreateOrder(false));

                Assert.That(
                    result.Decision,
                    Is.EqualTo(IAPPurchaseVerificationDecision.Deferred));
                Assert.That(asset.VerifyCount, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public async Task ServerAsset_WhenProofPresent_DelegatesToBackend()
        {
            TestServerVerificationAsset asset =
                ScriptableObject.CreateInstance<
                    TestServerVerificationAsset>();
            asset.Result = IAPPurchaseVerificationResult.Verified();

            try
            {
                IAPPurchaseVerificationResult result =
                    await asset.VerifyAsync(CreateOrder(true));

                Assert.That(
                    result.Decision,
                    Is.EqualTo(IAPPurchaseVerificationDecision.Verified));
                Assert.That(asset.VerifyCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void ServerAsset_WhenBackendReturnsNull_FailsClosed()
        {
            TestServerVerificationAsset asset =
                ScriptableObject.CreateInstance<
                    TestServerVerificationAsset>();

            try
            {
                Assert.ThrowsAsync<InvalidOperationException>(
                    async () =>
                        await asset.VerifyAsync(CreateOrder(true)).ConfigureAwait(false));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        private static IAPPurchaseOrder CreateOrder(bool hasProof)
        {
            return new IAPPurchaseOrder(
                "order-1",
                "transaction-1",
                new[] { "coins_small" },
                "test",
                hasProof ? "receipt" : string.Empty,
                string.Empty,
                false,
                true);
        }

        private sealed class RecordingVerifier : IIAPPurchaseVerifier
        {
            public IAPPurchaseVerificationResult Result { get; set; }
            public Action OnVerify { get; set; }

            public Task<IAPPurchaseVerificationResult> VerifyAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                OnVerify?.Invoke();
                return Task.FromResult(Result);
            }
        }

        private sealed class RecordingProcessor : IIAPPurchaseProcessor
        {
            public IAPPurchaseProcessingResult Result { get; set; } =
                IAPPurchaseProcessingResult.Fulfilled();
            public int ProcessCount { get; private set; }

            public Task<IAPPurchaseProcessingResult> ProcessAsync(
                IAPPurchaseOrder order,
                CancellationToken cancellationToken = default)
            {
                ProcessCount++;
                return Task.FromResult(Result);
            }
        }

        private sealed class TestServerVerificationAsset :
            UnityIAPServerVerificationAsset
        {
            public IAPPurchaseVerificationResult Result { get; set; }
            public int VerifyCount { get; private set; }

            protected override Task<IAPPurchaseVerificationResult>
                VerifyWithServerAsync(
                    IAPPurchaseOrder order,
                    CancellationToken cancellationToken)
            {
                VerifyCount++;
                return Task.FromResult(Result);
            }
        }
    }
}
