using System;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class UnityAdvertisingAccessPolicyFactoryAsset :
        ScriptableObject
    {
        public abstract IAdvertisingAccessPolicy CreatePolicy(
            IServiceProvider services,
            AdvertisingCatalog catalog);

        public virtual void Validate(AdvertisingCatalog catalog)
        {
        }
    }
}
