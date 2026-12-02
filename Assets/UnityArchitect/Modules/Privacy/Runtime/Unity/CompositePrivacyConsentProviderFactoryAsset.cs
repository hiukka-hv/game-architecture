using System;
using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy
{
    [CreateAssetMenu(
        fileName = "CompositePrivacyProvider",
        menuName = "Unity Architect/Privacy/Providers/Composite")]
    public sealed class CompositePrivacyConsentProviderFactoryAsset :
        UnityPrivacyConsentProviderFactoryAsset
    {
        [Tooltip(
            "Each child provider owns a disjoint set of catalog purposes. " +
            "Together they must cover the complete catalog.")]
        [SerializeField]
        private UnityPrivacyConsentProviderFactoryAsset[] providers =
            Array.Empty<UnityPrivacyConsentProviderFactoryAsset>();

        public override IReadOnlyList<string> PurposeIds
        {
            get
            {
                var result = new List<string>();

                if (providers == null)
                {
                    return result.AsReadOnly();
                }

                for (int index = 0; index < providers.Length; index++)
                {
                    UnityPrivacyConsentProviderFactoryAsset provider =
                        providers[index];

                    if (provider == null)
                    {
                        continue;
                    }

                    IReadOnlyList<string> ids = provider.PurposeIds;

                    if (ids == null)
                    {
                        continue;
                    }

                    for (int idIndex = 0;
                         idIndex < ids.Count;
                         idIndex++)
                    {
                        result.Add(ids[idIndex]);
                    }
                }

                return result.AsReadOnly();
            }
        }

        public override PrivacyConsentInteractionMode InteractionMode
        {
            get
            {
                if (providers == null)
                {
                    return PrivacyConsentInteractionMode.Passive;
                }

                for (int index = 0; index < providers.Length; index++)
                {
                    UnityPrivacyConsentProviderFactoryAsset provider =
                        providers[index];

                    if (provider != null &&
                        provider.InteractionMode ==
                        PrivacyConsentInteractionMode.Interactive)
                    {
                        return PrivacyConsentInteractionMode.Interactive;
                    }
                }

                return PrivacyConsentInteractionMode.Passive;
            }
        }

        public override IPrivacyConsentProvider CreateProvider(IServiceProvider services, PrivacyConsentCatalog catalog)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            Validate(catalog);
            IReadOnlyList<PrivacyConsentDefinition> definitions =
                catalog.GetPurposes();
            var definitionsById =
                new Dictionary<string, PrivacyConsentDefinition>(StringComparer.Ordinal);

            for (int index = 0; index < definitions.Count; index++)
            {
                definitionsById.Add(definitions[index].Id, definitions[index]);
            }

            var registrations =
                new List<CompositePrivacyConsentProviderRegistration>(providers.Length);

            try
            {
                for (int index = 0; index < providers.Length; index++)
                {
                    UnityPrivacyConsentProviderFactoryAsset factory =
                        providers[index];
                    IReadOnlyList<string> ids = factory.PurposeIds;
                    var owned = new PrivacyConsentDefinition[ids.Count];

                    for (int idIndex = 0;
                         idIndex < ids.Count;
                         idIndex++)
                    {
                        string id = PrivacyPurposeId.Require(ids[idIndex]);
                        owned[idIndex] = definitionsById[id];
                    }

                    IPrivacyConsentProvider provider =
                        factory.CreateProvider(services, catalog)
                        ?? throw new InvalidOperationException(
                            $"Privacy provider factory '{factory.name}' " +
                            "returned no provider.");
                    registrations.Add(
                        new CompositePrivacyConsentProviderRegistration(
                            provider,
                            owned,
                            factory.InteractionMode ==
                            PrivacyConsentInteractionMode.Interactive));
                }

                return new CompositePrivacyConsentProvider(registrations);
            }
            catch
            {
                for (int index = registrations.Count - 1;
                     index >= 0;
                     index--)
                {
                    registrations[index].Provider.Dispose();
                }

                throw;
            }
        }

        public override void Validate(PrivacyConsentCatalog catalog)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            catalog.Validate();

            if (providers == null || providers.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Composite Privacy provider '{name}' requires at " +
                    "least one child provider.");
            }

            var factories = new HashSet<UnityPrivacyConsentProviderFactoryAsset>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            UnityPrivacyConsentProviderFactoryAsset interactiveProvider = null;

            for (int index = 0; index < providers.Length; index++)
            {
                UnityPrivacyConsentProviderFactoryAsset provider = providers[index]
                    ?? throw new InvalidOperationException(
                        $"Composite Privacy provider '{name}' child at index {index} is missing.");
                ValidateChild(provider, catalog, factories);
                interactiveProvider = ValidateInteraction(provider, interactiveProvider);
                ValidateChildPurposes(provider, catalog, ids);
            }

            PrivacyConsentProviderFactoryValidation.ValidateCoverage(this, catalog);
        }

        private void ValidateChild(
            UnityPrivacyConsentProviderFactoryAsset provider,
            PrivacyConsentCatalog catalog,
            HashSet<UnityPrivacyConsentProviderFactoryAsset> factories)
        {
            if (ReferenceEquals(provider, this))
            {
                throw new InvalidOperationException($"Composite Privacy provider '{name}' cannot contain itself.");
            }

            if (!factories.Add(provider))
            {
                throw new InvalidOperationException(
                    $"Composite Privacy provider '{name}' contains factory '{provider.name}' more than once.");
            }

            provider.Validate(catalog);

            if (!Enum.IsDefined(typeof(PrivacyConsentInteractionMode), provider.InteractionMode))
            {
                throw new InvalidOperationException(
                    $"Privacy provider '{provider.name}' declares an invalid consent interaction mode.");
            }
        }

        // Returns the interactive provider seen so far; at most one child may present consent UI.
        private UnityPrivacyConsentProviderFactoryAsset ValidateInteraction(
            UnityPrivacyConsentProviderFactoryAsset provider,
            UnityPrivacyConsentProviderFactoryAsset interactiveProvider)
        {
            if (provider.InteractionMode != PrivacyConsentInteractionMode.Interactive)
            {
                return interactiveProvider;
            }

            if (interactiveProvider != null)
            {
                throw new InvalidOperationException(
                    $"Composite Privacy provider '{name}' cannot contain more than one interactive consent " +
                    $"provider. '{interactiveProvider.name}' and '{provider.name}' would both be allowed to " +
                    "present consent UI.");
            }

            return provider;
        }

        private static void ValidateChildPurposes(
            UnityPrivacyConsentProviderFactoryAsset provider,
            PrivacyConsentCatalog catalog,
            HashSet<string> ids)
        {
            IReadOnlyList<string> childIds = provider.PurposeIds;

            if (childIds == null || childIds.Count == 0)
            {
                throw new InvalidOperationException($"Privacy provider '{provider.name}' declares no owned purpose.");
            }

            for (int idIndex = 0; idIndex < childIds.Count; idIndex++)
            {
                string id = PrivacyPurposeId.Require(childIds[idIndex]);

                if (!catalog.Contains(id))
                {
                    throw new InvalidOperationException(
                        $"Privacy provider '{provider.name}' owns purpose '{id}', which is missing from " +
                        $"catalog '{catalog.name}'.");
                }

                if (!ids.Add(id))
                {
                    throw new InvalidOperationException(
                        $"Privacy purpose '{id}' is owned by more than one child provider.");
                }
            }
        }
    }
}
