using System;
using UnityEngine;

namespace Game.Persistent.IAP
{
    /// <summary>
    /// Asset that creates the game's <see cref="IIAPPurchaseReporter"/>. A game derives one for its backend and
    /// assigns it to the pack purchase processor; the factory receives the application services.
    /// </summary>
    public abstract class IAPPurchaseReporterFactoryAsset : ScriptableObject
    {
        public abstract IIAPPurchaseReporter CreateReporter(IServiceProvider services);

        public virtual void Validate()
        {
        }
    }
}
