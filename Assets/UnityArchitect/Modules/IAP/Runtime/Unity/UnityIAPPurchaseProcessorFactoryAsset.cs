using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Asset that creates the purchase processor.
    /// </summary>
    public abstract class UnityIAPPurchaseProcessorFactoryAsset :
        ScriptableObject
    {
        public abstract IIAPPurchaseProcessor CreateProcessor(IServiceProvider services);

        public virtual void Validate()
        {
        }
    }
}
