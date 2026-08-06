using System;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    public abstract class UnityPrivacyConsentProviderFactoryAsset :
        ScriptableObject
    {
        public abstract IPrivacyConsentProvider CreateProvider(
            IServiceProvider services);

        public virtual void Validate(PrivacyConsentCatalog catalog)
        {
        }
    }
}
