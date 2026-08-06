using System;
using UnityEngine;
using UnityArchitect.Systems.Entitlements;

namespace UnityArchitect.Platforms.Unity.Entitlements
{
    public abstract class UnityEntitlementProviderFactoryAsset :
        ScriptableObject
    {
        public abstract IEntitlementProvider CreateProvider(
            IServiceProvider services);

        public virtual void Validate(EntitlementCatalog catalog)
        {
        }
    }
}
