namespace UnityArchitect.Systems.IAP
{
    /// <summary>What happened to one store order while it was processed and confirmed.</summary>
    internal readonly struct IAPOrderOutcome
    {
        internal IAPOrderOutcome(IAPPurchaseStatus status, string message, bool fulfilled, bool awaitingConfirmation = false)
        {
            Status = status;
            Message = message ?? string.Empty;
            Fulfilled = fulfilled;
            AwaitingConfirmation = awaitingConfirmation;
        }

        internal IAPPurchaseStatus Status { get; }

        internal string Message { get; }

        /// <summary>Gets whether the order is complete and can leave the pending set.</summary>
        internal bool Fulfilled { get; }

        /// <summary>Gets whether the processor accepted the order and only the store confirmation is missing.</summary>
        internal bool AwaitingConfirmation { get; }

        internal static IAPOrderOutcome NeedsConfirmation(string message)
        {
            return new IAPOrderOutcome(IAPPurchaseStatus.Deferred, message, false, true);
        }

        internal IAPOrderOutcome Confirmed()
        {
            return new IAPOrderOutcome(IAPPurchaseStatus.Succeeded, Message, true);
        }
    }
}
