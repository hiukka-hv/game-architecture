using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.Adjust
{
    /// <summary>
    /// Sends purchase revenue straight to Adjust, for games that do not verify purchases on their own server. The
    /// transaction id deduplicates a purchase reported twice. A report waits while Adjust has not started and is
    /// dropped when collection is off, so revenue never reaches Adjust without consent.
    /// </summary>
    internal sealed class AdjustPurchaseReporter : IIAPPurchaseReporter
    {
        private readonly AdjustRuntime _runtime;
        private readonly Action<string> _warn;

        public AdjustPurchaseReporter(AdjustRuntime runtime, Action<string> warn)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _warn = warn ?? throw new ArgumentNullException(nameof(warn));
        }

        public Task<IAPPurchaseReportOutcome> ReportAsync(IAPPurchaseReport report, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (report == null)
            {
                throw new ArgumentNullException(nameof(report));
            }

            if (!_runtime.IsStarted)
            {
                return Task.FromResult(IAPPurchaseReportOutcome.RetryLater);
            }

            if (report.Price <= 0d || string.IsNullOrEmpty(report.CurrencyCode))
            {
                // Retrying cannot add a price, and holding it would stop the reports queued behind it.
                _warn($"Purchase {report.OrderId} has no store price; Adjust did not record its revenue.");
                return Task.FromResult(IAPPurchaseReportOutcome.Discard);
            }

            string id = string.IsNullOrEmpty(report.TransactionId) ? report.OrderId : report.TransactionId;
            var purchase = new AdjustEventRequest(_runtime.Settings.PurchaseEventToken)
            {
                TransactionId = report.TransactionId,
                ProductId = report.ProductId,
                DeduplicationId = id,
            }.WithRevenue(report.Price, report.CurrencyCode);
            bool tracked = _runtime.TrackEvent(purchase);
            return Task.FromResult(tracked ? IAPPurchaseReportOutcome.Sent : IAPPurchaseReportOutcome.Discard);
        }
    }
}
