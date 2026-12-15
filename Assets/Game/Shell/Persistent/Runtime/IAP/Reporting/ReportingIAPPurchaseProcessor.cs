using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Logging;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Queues a report for every new purchase the inner processor fulfills, then sends the queue in the
    /// background. Restored orders are not new revenue and are not reported. A report that cannot be queued is
    /// logged and never turns a fulfilled order into a failed one: the player already has the pack.
    /// </summary>
    internal sealed class ReportingIAPPurchaseProcessor : IIAPPurchaseProcessor
    {
        private readonly IIAPPurchaseProcessor _inner;
        private readonly IAPPurchaseReportQueue _queue;
        private readonly Func<IAPServiceSnapshot> _store;
        private readonly ILogService _logging;

        /// <param name="store">Reads the store's products for the price; resolved when an order arrives, because
        /// the IAP service that owns them is built from this processor.</param>
        public ReportingIAPPurchaseProcessor(IIAPPurchaseProcessor inner, IAPPurchaseReportQueue queue,
            Func<IAPServiceSnapshot> store, ILogService logging)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _logging = logging?.For<ReportingIAPPurchaseProcessor>()
                ?? throw new ArgumentNullException(nameof(logging));
        }

        public async Task<IAPPurchaseProcessingResult> ProcessAsync(IAPPurchaseOrder order,
            CancellationToken cancellationToken = default)
        {
            IAPPurchaseProcessingResult result = await _inner.ProcessAsync(order, cancellationToken);
            if (result?.Decision != IAPPurchaseProcessingDecision.Fulfilled || order.IsRestored)
            {
                return result;
            }

            try
            {
                IAPProductSnapshot product = null;
                _store()?.TryGetProduct(order.ProductIds[0], out product);
                await _queue.EnqueueAsync(IAPPurchaseReport.From(order, product), CancellationToken.None);
                _queue.FlushInBackground();
            }
            catch (Exception exception)
            {
                _logging.Error($"IAP order '{order.OrderId}' was fulfilled but could not be queued for reporting.",
                    exception);
            }

            return result;
        }
    }
}
