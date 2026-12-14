namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// How a product behaves after purchase.
    /// </summary>
    public enum IAPProductType
    {
        /// <summary>Can be bought repeatedly.</summary>
        Consumable = 0,
        /// <summary>Bought once and restorable.</summary>
        NonConsumable = 1,
        /// <summary>Renews until cancelled.</summary>
        Subscription = 2
    }
}
