#if UNITY_EDITOR
using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.IAP.Editor")]
[assembly: InternalsVisibleTo("UnityArchitect.IAP.Tests")]

namespace UnityArchitect.Platforms.Unity.IAP
{
    internal static class IAPEditorPurchaseSimulation
    {
        internal enum Decision
        {
            Confirmed,
            Cancelled
        }

        internal const string Platform = "editor-simulator";

        private static readonly object Sync = new object();
        private static Func<
            IAPProductSnapshot,
            CancellationToken,
            Task<Decision>> _handler;

        internal static Func<
            IAPProductSnapshot,
            CancellationToken,
            Task<Decision>> SetHandler(
                Func<
                    IAPProductSnapshot,
                    CancellationToken,
                    Task<Decision>> handler)
        {
            lock (Sync)
            {
                Func<
                    IAPProductSnapshot,
                    CancellationToken,
                    Task<Decision>> previous = _handler;
                _handler = handler;
                return previous;
            }
        }

        internal static Task<Decision> RequestAsync(
            IAPProductSnapshot product,
            CancellationToken cancellationToken)
        {
            if (product == null)
            {
                throw new ArgumentNullException(nameof(product));
            }

            cancellationToken.ThrowIfCancellationRequested();
            Func<
                IAPProductSnapshot,
                CancellationToken,
                Task<Decision>> handler;

            lock (Sync)
            {
                handler = _handler;
            }

            if (handler == null)
            {
                return Task.FromException<Decision>(
                    new InvalidOperationException(
                        "The Unity Architect Editor purchase simulator " +
                        "is not available."));
            }

            try
            {
                Task<Decision> request = handler(
                    product,
                    cancellationToken);
                return request ??
                       Task.FromException<Decision>(
                           new InvalidOperationException(
                               "The Editor purchase simulator returned " +
                               "no purchase request."));
            }
            catch (Exception exception)
            {
                return Task.FromException<Decision>(
                    exception);
            }
        }

        internal static IAPStoreOrder CreateOrder(string productId)
        {
            string normalized = IAPProductId.Require(productId);
            string identity = Guid.NewGuid().ToString("N");
            string token = "editor-order-" + identity;

            return new IAPStoreOrder(
                token,
                new IAPPurchaseOrder(
                    token,
                    "editor-transaction-" + identity,
                    new[] { normalized },
                    Platform,
                    string.Empty,
                    string.Empty,
                    false,
                    true));
        }
    }
}
#endif
