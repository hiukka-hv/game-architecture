using System;
using UnityEngine;
using UnityArchitect.Systems.IAP;

namespace UnityArchitect.Platforms.Unity.IAP
{
    /// <summary>
    /// Asset that creates the purchase verifier.
    /// </summary>
    public abstract class UnityIAPServerVerificationFactoryAsset :
        ScriptableObject
    {
        public abstract IIAPPurchaseVerifier CreateVerifier(IServiceProvider services);

        public virtual void Validate()
        {
        }
    }
}
