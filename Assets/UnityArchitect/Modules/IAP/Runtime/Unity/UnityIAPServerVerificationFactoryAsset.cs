using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    public abstract class UnityIAPServerVerificationFactoryAsset :
        ScriptableObject
    {
        public abstract IIAPPurchaseVerifier CreateVerifier(
            IServiceProvider services);

        public virtual void Validate()
        {
        }
    }
}
