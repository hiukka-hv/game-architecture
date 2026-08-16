using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    public enum PrivacyConsentInteractionMode
    {
        Passive = 0,
        Interactive = 1
    }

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

    internal static class PrivacyConsentProviderFactoryValidation
    {
        public static void ValidateCoverage(
            UnityPrivacyConsentProviderFactoryAsset factory,
            PrivacyConsentCatalog catalog)
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            IReadOnlyList<string> ids = factory.PurposeIds;

            if (ids == null || ids.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Privacy provider factory '{factory.name}' does not " +
                    "declare any owned purpose.");
            }

            var owned = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < ids.Count; index++)
            {
                string id = PrivacyPurposeId.Require(
                    ids[index],
                    nameof(factory.PurposeIds));

                if (!catalog.Contains(id))
                {
                    throw new InvalidOperationException(
                        $"Privacy provider factory '{factory.name}' owns " +
                        $"purpose '{id}', which is missing from catalog " +
                        $"'{catalog.name}'.");
                }

                if (!owned.Add(id))
                {
                    throw new InvalidOperationException(
                        $"Privacy provider factory '{factory.name}' declares " +
                        $"purpose '{id}' more than once.");
                }
            }

            if (owned.Count != catalog.Purposes.Count)
            {
                for (int index = 0;
                     index < catalog.Purposes.Count;
                     index++)
                {
                    string id = catalog.Purposes[index].Id;

                    if (!owned.Contains(id))
                    {
                        throw new InvalidOperationException(
                            $"No configured Privacy provider owns catalog " +
                            $"purpose '{id}'.");
                    }
                }

                throw new InvalidOperationException(
                    "Privacy provider purpose coverage does not match the catalog.");
            }
        }
    }
}
