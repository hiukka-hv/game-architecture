using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Asset that creates an <see cref="IIAPPurchaseReporter"/>. A game derives one for its server, or uses an
    /// attribution provider's, and assigns it where purchases are reported; it receives the application services.
    /// </summary>
    public abstract class IAPPurchaseReporterFactoryAsset : ScriptableObject
    {
        public abstract IIAPPurchaseReporter CreateReporter(IServiceProvider services);

        public virtual void Validate()
        {
        }
    }
}
