using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Privacy.Tests")]

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public static partial class PrivacyManagerEditorUtility
    {
        public const string DefaultAdsPurposeId = "ads_personalization";

        private static readonly Dictionary<string, string[]>
            ReferencingScenesByAssetPath =
                new Dictionary<string, string[]>(StringComparer.Ordinal);

        private static ProviderOption[] _basicProviderOptions;
        private static ProviderOption[] _advancedProviderOptions;
        private static UnityPrivacyConsentProviderFactoryAsset[]
            _activeProviders;
        private static PrivacyConfiguration[] _activeConfigurations;
        private static SceneDependencyEntry[] _sceneDependencySnapshot;

        internal static int SceneReferenceScanCountForTests { get; private set; }

        public sealed class ProviderOption
        {
            public Type Type { get; }
            public string DisplayName { get; }

            public ProviderOption(Type type, string displayName)
            {
                Type = type ?? throw new ArgumentNullException(nameof(type));
                DisplayName = string.IsNullOrWhiteSpace(displayName)
                    ? type.Name
                    : displayName.Trim();
            }
        }

        public static ProviderOption[] GetProviderOptions(bool includeAdvanced = false)
        {
            ProviderOption[] cached = includeAdvanced
                ? _advancedProviderOptions
                : _basicProviderOptions;

            if (cached != null)
            {
                return cached;
            }

            var options = new List<ProviderOption>();
            TypeCache.TypeCollection types =
                TypeCache.GetTypesDerivedFrom<
                    UnityPrivacyConsentProviderFactoryAsset>();

            for (int index = 0; index < types.Count; index++)
            {
                Type type = types[index];

                if (type == null ||
                    type.IsAbstract ||
                    type.IsGenericTypeDefinition ||
                    !typeof(ScriptableObject).IsAssignableFrom(type) ||
                    IsTestAssembly(type.Assembly.GetName().Name) ||
                    (!includeAdvanced &&
                     type == typeof(
                         CompositePrivacyConsentProviderFactoryAsset)))
                {
                    continue;
                }

                options.Add(new ProviderOption(type, CreateProviderDisplayName(type)));
            }

            options.Sort(
                (left, right) => string.Compare(
                    left.DisplayName,
                    right.DisplayName,
                    StringComparison.OrdinalIgnoreCase));
            ProviderOption[] result = options.ToArray();

            if (includeAdvanced)
            {
                _advancedProviderOptions = result;
            }
            else
            {
                _basicProviderOptions = result;
            }

            return result;
        }

        public static UnityPrivacyConsentProviderFactoryAsset[]
            GetActiveProviders()
        {
            if (_activeProviders != null)
            {
                return _activeProviders;
            }

            var active = new List<
                UnityPrivacyConsentProviderFactoryAsset>();
            var seen = new HashSet<
                UnityPrivacyConsentProviderFactoryAsset>();
            PrivacyConfiguration[] configurations =
                GetActiveConfigurations();

            for (int configurationIndex = 0;
                 configurationIndex < configurations.Length;
                 configurationIndex++)
            {
                PrivacyConfiguration configuration =
                    configurations[configurationIndex];

                if (!configuration.ConsentFlowEnabled ||
                    configuration.ProviderFactory == null)
                {
                    continue;
                }

                UnityPrivacyConsentProviderFactoryAsset[] configured =
                    GetConfiguredInteractiveProviders(configuration);

                for (int dependencyIndex = 0;
                     dependencyIndex < configured.Length;
                     dependencyIndex++)
                {
                    UnityPrivacyConsentProviderFactoryAsset provider =
                        configured[dependencyIndex];

                    if (seen.Add(provider))
                    {
                        active.Add(provider);
                    }
                }
            }

            active.Sort(
                (left, right) => string.Compare(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right),
                    StringComparison.Ordinal));
            _activeProviders = active.ToArray();
            return _activeProviders;
        }

        public static UnityPrivacyConsentProviderFactoryAsset[]
            GetConfiguredInteractiveProviders(PrivacyConfiguration configuration)
        {
            if (configuration == null ||
                configuration.ProviderFactory == null)
            {
                return Array.Empty<
                    UnityPrivacyConsentProviderFactoryAsset>();
            }

            string configurationPath =
                AssetDatabase.GetAssetPath(configuration);

            if (string.IsNullOrWhiteSpace(configurationPath))
            {
                UnityPrivacyConsentProviderFactoryAsset direct =
                    configuration.ProviderFactory;
                return direct.InteractionMode ==
                           PrivacyConsentInteractionMode.Interactive &&
                       direct is not
                           CompositePrivacyConsentProviderFactoryAsset
                    ? new[] { direct }
                    : Array.Empty<
                        UnityPrivacyConsentProviderFactoryAsset>();
            }

            string[] dependencies = AssetDatabase.GetDependencies(configurationPath, true);
            var result = new List<
                UnityPrivacyConsentProviderFactoryAsset>();

            for (int index = 0; index < dependencies.Length; index++)
            {
                var provider = AssetDatabase.LoadAssetAtPath<
                    UnityPrivacyConsentProviderFactoryAsset>(dependencies[index]);

                if (provider != null &&
                    provider.InteractionMode ==
                        PrivacyConsentInteractionMode.Interactive &&
                    provider is not
                        CompositePrivacyConsentProviderFactoryAsset)
                {
                    result.Add(provider);
                }
            }

            result.Sort(
                (left, right) => string.Compare(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right),
                    StringComparison.Ordinal));
            return result.ToArray();
        }

        public static string CreateProviderDisplayName(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            const string suffix = "PrivacyConsentProviderFactoryAsset";
            string name = type.Name.EndsWith(suffix, StringComparison.Ordinal)
                ? type.Name.Substring(0, type.Name.Length - suffix.Length)
                : type.Name;
            return ObjectNames.NicifyVariableName(name);
        }

        public static void InitializeCatalog(PrivacyConsentCatalog catalog, string purposeId = DefaultAdsPurposeId)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            string normalized = PrivacyPurposeId.Require(purposeId, nameof(purposeId));
            Undo.RegisterCompleteObjectUndo(catalog, "Initialize Privacy Consent Catalog");
            using (SerializedObject serialized = new SerializedObject(catalog))
            {
                SerializedProperty purposes =
                    serialized.FindProperty("purposes")
                    ?? throw new InvalidOperationException("PrivacyConsentCatalog purposes field was not found.");
                purposes.arraySize = 1;
                SerializedProperty id = purposes
                    .GetArrayElementAtIndex(0)
                    .FindPropertyRelative("id")
                    ?? throw new InvalidOperationException("PrivacyConsentEntry id field was not found.");
                id.stringValue = normalized;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(catalog);
        }

        public static string[] ValidateConfiguration(PrivacyConfiguration configuration)
        {
            if (configuration == null)
            {
                return new[]
                {
                    "Select or create a Privacy Configuration."
                };
            }

            try
            {
                configuration.Validate();
                return Array.Empty<string>();
            }
            catch (Exception exception)
            {
                return new[] { exception.Message };
            }
        }

        public static string[] ValidateConfiguration(
            PrivacyConsentCatalog catalog,
            UnityPrivacyConsentProviderFactoryAsset provider)
        {
            var errors = new List<string>();

            if (catalog == null)
            {
                errors.Add("Select or create a Privacy Consent Catalog.");
            }

            if (provider == null)
            {
                errors.Add("Select or create a Primary Consent Provider.");
            }

            if (errors.Count > 0)
            {
                return errors.ToArray();
            }

            try
            {
                catalog.Validate();
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
                return errors.ToArray();
            }

            try
            {
                provider.Validate(catalog);
                ValidateCoverage(catalog, provider);
            }
            catch (Exception exception)
            {
                errors.Add(exception.Message);
            }

            return errors.ToArray();
        }

        public static T FindFirstAsset<T>()
            where T : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");

            if (guids.Length != 1)
            {
                return null;
            }

            Array.Sort(guids, StringComparer.Ordinal);
            return AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        public static UnityPrivacyConsentProviderFactoryAsset
            FindFirstProviderAsset(Type providerType)
        {
            UnityPrivacyConsentProviderFactoryAsset[] providers = FindProviderAssets(providerType);
            return providers.Length == 1 ? providers[0] : null;
        }

        internal static UnityPrivacyConsentProviderFactoryAsset[] FindProviderAssets(Type providerType)
        {
            if (providerType == null ||
                !typeof(UnityPrivacyConsentProviderFactoryAsset).IsAssignableFrom(providerType))
            {
                return Array.Empty<UnityPrivacyConsentProviderFactoryAsset>();
            }
            string[] guids = AssetDatabase.FindAssets($"t:{providerType.Name}");
            Array.Sort(guids, StringComparer.Ordinal);
            var providers = new List<UnityPrivacyConsentProviderFactoryAsset>();
            foreach (string guid in guids)
            {
                var provider = AssetDatabase.LoadAssetAtPath<UnityPrivacyConsentProviderFactoryAsset>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if (provider != null && providerType.IsInstanceOfType(provider))
                {
                    providers.Add(provider);
                }
            }
            return providers.ToArray();
        }

        private static void ValidateCoverage(
            PrivacyConsentCatalog catalog,
            UnityPrivacyConsentProviderFactoryAsset provider)
        {
            IReadOnlyList<string> owned = provider.PurposeIds;

            if (owned == null || owned.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Privacy provider '{provider.name}' declares no owned purpose.");
            }

            var ids = new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < owned.Count; index++)
            {
                string id = PrivacyPurposeId.Require(owned[index], nameof(provider.PurposeIds));

                if (!ids.Add(id))
                {
                    throw new InvalidOperationException(
                        $"Privacy provider '{provider.name}' declares purpose '{id}' more than once.");
                }

                if (!catalog.Contains(id))
                {
                    throw new InvalidOperationException(
                        $"Privacy provider '{provider.name}' owns purpose '{id}', which is missing from catalog '{catalog.name}'.");
                }
            }

            for (int index = 0; index < catalog.Purposes.Count; index++)
            {
                string id = catalog.Purposes[index].Id;

                if (!ids.Contains(id))
                {
                    throw new InvalidOperationException(
                        $"No configured Privacy provider owns catalog purpose '{id}'.");
                }
            }
        }

        private static bool IsTestAssembly(string assemblyName)
        {
            return !string.IsNullOrWhiteSpace(assemblyName) &&
                   assemblyName.IndexOf(
                       ".Tests",
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
