using System;

namespace UnityArchitect.Systems.IAP
{
    /// <summary>
    /// An order reported by the store together with the token used to confirm it.
    /// </summary>
    public sealed class IAPStoreOrder
    {
        public string Token { get; }
        public IAPPurchaseOrder Order { get; }

        public IAPStoreOrder(string token, IAPPurchaseOrder order)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new ArgumentException("IAP store order token cannot be empty.", nameof(token));
            }

            Token = token.Trim();
            Order = order
                ?? throw new ArgumentNullException(nameof(order));
        }
    }
}
