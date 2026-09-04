using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    public abstract class UnityIAPPurchaseProcessorFactoryAsset :
        ScriptableObject
    {
        public abstract IIAPPurchaseProcessor CreateProcessor(
            IServiceProvider services);

        public virtual void Validate()
        {
        }
    }
}
