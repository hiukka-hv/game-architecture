using System;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// A processor decision with an optional message.
    /// </summary>
    public sealed class IAPPurchaseProcessingResult
    {
        public IAPPurchaseProcessingDecision Decision { get; }
        public string Message { get; }

        public IAPPurchaseProcessingResult(IAPPurchaseProcessingDecision decision, string message = null)
        {
            if (!Enum.IsDefined(typeof(IAPPurchaseProcessingDecision), decision))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(decision),
                    decision,
                    "Unsupported IAP processing decision.");
            }

            Decision = decision;
            Message = message ?? string.Empty;
        }

        public static IAPPurchaseProcessingResult Fulfilled(string message = null)
        {
            return new IAPPurchaseProcessingResult(IAPPurchaseProcessingDecision.Fulfilled, message);
        }

        public static IAPPurchaseProcessingResult Deferred(string message = null)
        {
            return new IAPPurchaseProcessingResult(IAPPurchaseProcessingDecision.Deferred, message);
        }

        public static IAPPurchaseProcessingResult Rejected(string message = null)
        {
            return new IAPPurchaseProcessingResult(IAPPurchaseProcessingDecision.Rejected, message);
        }
    }
}
