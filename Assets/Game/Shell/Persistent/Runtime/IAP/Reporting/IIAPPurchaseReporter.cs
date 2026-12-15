using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Systems.IAP;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// A fulfilled purchase as the game's backend receives it: the store proof plus the price the player saw.
    /// Serializable so it waits in the report queue's save until it is sent.
    /// </summary>
    [Serializable]
    public sealed class IAPPurchaseReport
    {
        public string OrderId;
        public string TransactionId;
        public string ProductId;
        public string Platform;
        public string Receipt;
        public string AppleJwsRepresentation;
        public double Price;
        public string CurrencyCode;

        public static IAPPurchaseReport From(IAPPurchaseOrder order, IAPProductSnapshot product)
        {
            if (order == null)
            {
                throw new ArgumentNullException(nameof(order));
            }

            return new IAPPurchaseReport
            {
                OrderId = order.OrderId,
                TransactionId = order.TransactionId,
                ProductId = order.ProductIds[0],
                Platform = order.Platform,
                Receipt = order.Receipt,
                AppleJwsRepresentation = order.AppleJwsRepresentation,
                Price = product == null ? 0d : (double)product.Price,
                CurrencyCode = product?.CurrencyCode ?? string.Empty,
            };
        }
    }

    /// <summary>What happened to one report.</summary>
    public enum IAPPurchaseReportOutcome
    {
        /// <summary>The backend accepted it; it leaves the queue.</summary>
        Sent,

        /// <summary>A network or backend problem; it stays queued and is sent again later.</summary>
        RetryLater,

        /// <summary>The backend will never accept it (malformed, refused); it leaves the queue.</summary>
        Discard,
    }

    /// <summary>
    /// Sends a purchase to the game's backend (revenue, attribution). Reporting never blocks the purchase: the
    /// pack is already granted and confirmed. Implement one per backend contract and supply it with an
    /// <see cref="IAPPurchaseReporterFactoryAsset"/>; it must hold no secret the client should not ship.
    /// </summary>
    public interface IIAPPurchaseReporter
    {
        Task<IAPPurchaseReportOutcome> ReportAsync(IAPPurchaseReport report, CancellationToken cancellationToken);
    }
}
