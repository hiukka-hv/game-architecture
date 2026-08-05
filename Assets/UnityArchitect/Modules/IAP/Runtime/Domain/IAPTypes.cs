namespace UnityArchitect.Systems.IAP
{
    public enum IAPProductType
    {
        Consumable = 0,
        NonConsumable = 1,
        Subscription = 2
    }

    public enum IAPProductAvailability
    {
        Unknown = 0,
        Available = 1,
        Unavailable = 2
    }

    public enum IAPServiceState
    {
        Uninitialized = 0,
        Initializing = 1,
        Ready = 2,
        Degraded = 3,
        Failed = 4,
        Disposed = 5
    }

    public enum IAPPurchaseProcessingDecision
    {
        Fulfilled = 0,
        Deferred = 1,
        Rejected = 2
    }

    public enum IAPPurchaseStatus
    {
        Succeeded = 0,
        Deferred = 1,
        Cancelled = 2,
        Failed = 3,
        Unavailable = 4
    }
}
