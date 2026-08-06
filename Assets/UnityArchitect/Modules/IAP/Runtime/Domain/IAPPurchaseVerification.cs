using System;

namespace UnityArchitect.Systems.IAP
{
    public enum IAPPurchaseVerificationDecision
    {
        Deferred = 0,
        Verified = 1,
        Rejected = 2
    }

    public sealed class IAPPurchaseVerificationResult
    {
        public IAPPurchaseVerificationDecision Decision { get; }
        public string Message { get; }

        public IAPPurchaseVerificationResult(
            IAPPurchaseVerificationDecision decision,
            string message = null)
        {
            if (!Enum.IsDefined(
                    typeof(IAPPurchaseVerificationDecision),
                    decision))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(decision),
                    decision,
                    "Unsupported IAP verification decision.");
            }

            Decision = decision;
            Message = message ?? string.Empty;
        }

        public static IAPPurchaseVerificationResult Verified(
            string message = null)
        {
            return new IAPPurchaseVerificationResult(
                IAPPurchaseVerificationDecision.Verified,
                message);
        }

        public static IAPPurchaseVerificationResult Deferred(
            string message = null)
        {
            return new IAPPurchaseVerificationResult(
                IAPPurchaseVerificationDecision.Deferred,
                message);
        }

        public static IAPPurchaseVerificationResult Rejected(
            string message = null)
        {
            return new IAPPurchaseVerificationResult(
                IAPPurchaseVerificationDecision.Rejected,
                message);
        }
    }
}
