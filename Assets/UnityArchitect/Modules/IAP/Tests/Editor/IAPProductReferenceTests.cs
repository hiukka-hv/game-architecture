using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.IAP;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.IAP.Tests
{
    [Timeout(5000)]
    public sealed class IAPProductReferenceTests
    {
        [Test]
        public void Constructor_NormalizesProductId()
        {
            IAPProductReference reference =
                new IAPProductReference("  remove_ads  ");

            Assert.That(reference.ProductId, Is.EqualTo("remove_ads"));
            Assert.That(reference.IsAssigned, Is.True);
        }

        [Test]
        public void DefaultReference_IsUnassignedAndRejected()
        {
            IAPProductReference reference = default;

            Assert.That(reference.IsAssigned, Is.False);
            Assert.Throws<ArgumentException>(
                () => reference.RequireProductId());
        }

        [Test]
        public async Task PurchaseAsync_DelegatesSelectedProductId()
        {
            RecordingService service = new RecordingService();
            IAPProductReference reference =
                new IAPProductReference("remove_ads");

            IAPPurchaseResult result = await service.PurchaseAsync(reference);

            Assert.That(service.LastProductId, Is.EqualTo("remove_ads"));
            Assert.That(result.Succeeded, Is.True);
        }

        private sealed class RecordingService : IIAPService
        {
            public IAPServiceSnapshot Current => null;
            public string LastProductId { get; private set; }

            public event Action<IAPServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<IAPPurchaseResult> PurchaseCompleted
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task<IAPPurchaseResult> PurchaseAsync(
                string productId,
                CancellationToken cancellationToken = default)
            {
                LastProductId = productId;
                return Task.FromResult(
                    new IAPPurchaseResult(
                        IAPPurchaseStatus.Succeeded,
                        productId));
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new IAPRestoreResult(true));
            }

            public Task RetryPendingAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }
    }
}
