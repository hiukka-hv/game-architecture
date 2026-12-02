using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    public abstract class UnityPrivacyConsentProviderFactoryAsset :
        ScriptableObject
    {
        public abstract IReadOnlyList<string> PurposeIds { get; }

        public virtual PrivacyConsentInteractionMode InteractionMode =>
            PrivacyConsentInteractionMode.Interactive;

        public abstract IPrivacyConsentProvider CreateProvider(
            IServiceProvider services,
            PrivacyConsentCatalog catalog);

        public virtual void Validate(PrivacyConsentCatalog catalog)
        {
        }
    }
}
