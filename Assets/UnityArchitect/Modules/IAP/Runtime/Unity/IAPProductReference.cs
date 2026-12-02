using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Serializable reference to a catalog product by id.
    /// </summary>
    [Serializable]
    public struct IAPProductReference
    {
        [IAPProductId]
        [SerializeField]
        private string productId;

        public string ProductId => productId ?? string.Empty;
        public bool IsAssigned =>
            !string.IsNullOrWhiteSpace(productId);

        public IAPProductReference(string productId)
        {
            this.productId = IAPProductId.Require(productId);
        }

        public string RequireProductId()
        {
            return IAPProductId.Require(productId);
        }

        public override string ToString()
        {
            return ProductId;
        }
    }
}
