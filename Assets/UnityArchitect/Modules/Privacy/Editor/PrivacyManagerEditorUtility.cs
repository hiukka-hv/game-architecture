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
    public static class PrivacyManagerEditorUtility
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

        private sealed class SceneDependencyEntry
        {
            public string ScenePath { get; }
            public string[] Dependencies { get; }

            public SceneDependencyEntry(
                string scenePath,
                string[] dependencies)
            {
                ScenePath = scenePath;
                Dependencies = dependencies;
            }
        }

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

        public static ProviderOption[] GetProviderOptions(
            bool includeAdvanced = false)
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

                options.Add(
                    new ProviderOption(type, CreateProviderDisplayName(type)));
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
            GetConfiguredInteractiveProviders(
                PrivacyConfiguration configuration)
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

            string[] dependencies = AssetDatabase.GetDependencies(
                configurationPath,
                true);
            var result = new List<
                UnityPrivacyConsentProviderFactoryAsset>();

            for (int index = 0; index < dependencies.Length; index++)
            {
                var provider = AssetDatabase.LoadAssetAtPath<
                    UnityPrivacyConsentProviderFactoryAsset>(
                    dependencies[index]);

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

        public static PrivacyConfiguration[] GetActiveConfigurations()
        {
            if (_activeConfigurations != null)
            {
                return _activeConfigurations;
            }

            string[] guids = AssetDatabase.FindAssets(
                $"t:{nameof(PrivacyConfiguration)}");
            var active = new List<PrivacyConfiguration>();

            for (int index = 0; index < guids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[index]);
                var configuration = AssetDatabase.LoadAssetAtPath<
                    PrivacyConfiguration>(path);

                if (configuration != null &&
                    GetReferencingScenes(configuration).Length > 0)
                {
                    active.Add(configuration);
                }
            }

            active.Sort(
                (left, right) => string.Compare(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right),
                    StringComparison.Ordinal));
            _activeConfigurations = active.ToArray();
            return _activeConfigurations;
        }

        public static void InvalidateProjectStateCache()
        {
            _activeProviders = null;
            _activeConfigurations = null;
            _sceneDependencySnapshot = null;
            ReferencingScenesByAssetPath.Clear();
        }

        public static string CreateProviderDisplayName(Type type)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }

            const string suffix = "PrivacyConsentProviderFactoryAsset";
            string name = type.Name.EndsWith(
                    suffix,
                    StringComparison.Ordinal)
                ? type.Name.Substring(0, type.Name.Length - suffix.Length)
                : type.Name;
            return ObjectNames.NicifyVariableName(name);
        }

        public static void InitializeCatalog(
            PrivacyConsentCatalog catalog,
            string purposeId = DefaultAdsPurposeId)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            string normalized = PrivacyPurposeId.Require(
                purposeId,
                nameof(purposeId));
            Undo.RegisterCompleteObjectUndo(
                catalog,
                "Initialize Privacy Consent Catalog");
            using (SerializedObject serialized = new SerializedObject(catalog))
            {
                SerializedProperty purposes =
                    serialized.FindProperty("purposes")
                    ?? throw new InvalidOperationException(
                        "PrivacyConsentCatalog purposes field was not found.");
                purposes.arraySize = 1;
                SerializedProperty id = purposes
                    .GetArrayElementAtIndex(0)
                    .FindPropertyRelative("id")
                    ?? throw new InvalidOperationException(
                        "PrivacyConsentEntry id field was not found.");
                id.stringValue = normalized;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(catalog);
        }

        public static string[] ValidateConfiguration(
            PrivacyConfiguration configuration)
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

        public static string[] GetReferencingScenes(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return Array.Empty<string>();
            }

            string assetPath = AssetDatabase.GetAssetPath(asset);

            if (string.IsNullOrWhiteSpace(assetPath))
            {
                return Array.Empty<string>();
            }

            if (ReferencingScenesByAssetPath.TryGetValue(
                    assetPath,
                    out string[] cached))
            {
                return cached;
            }

            EnsureSceneDependencySnapshot();
            var result = new List<string>();

            for (int index = 0;
                 index < _sceneDependencySnapshot.Length;
                 index++)
            {
                SceneDependencyEntry scene =
                    _sceneDependencySnapshot[index];

                for (int dependencyIndex = 0;
                     dependencyIndex < scene.Dependencies.Length;
                     dependencyIndex++)
                {
                    if (!string.Equals(
                            scene.Dependencies[dependencyIndex],
                            assetPath,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    result.Add(scene.ScenePath);
                    break;
                }
            }

            result.Sort(StringComparer.Ordinal);
            string[] scenePaths = result.ToArray();
            ReferencingScenesByAssetPath.Add(assetPath, scenePaths);
            return scenePaths;
        }

        private static void EnsureSceneDependencySnapshot()
        {
            if (_sceneDependencySnapshot != null)
            {
                return;
            }

            SceneReferenceScanCountForTests++;
            string[] sceneGuids = AssetDatabase.FindAssets(
                "t:Scene",
                new[] { "Assets" });
            var scenes = new List<SceneDependencyEntry>(sceneGuids.Length);

            for (int index = 0; index < sceneGuids.Length; index++)
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(
                    sceneGuids[index]);
                scenes.Add(
                    new SceneDependencyEntry(
                        scenePath,
                        AssetDatabase.GetDependencies(scenePath, true)));
            }

            scenes.Sort(
                (left, right) => string.Compare(
                    left.ScenePath,
                    right.ScenePath,
                    StringComparison.Ordinal));
            _sceneDependencySnapshot = scenes.ToArray();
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
            return AssetDatabase.LoadAssetAtPath<T>(
                AssetDatabase.GUIDToAssetPath(guids[0]));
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
                string id = PrivacyPurposeId.Require(
                    owned[index],
                    nameof(provider.PurposeIds));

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

    // Provider packages implement this bridge without coupling base Privacy
    // to any vendor SDK settings type.
    public abstract class PrivacyPrimaryCmpEditorAdapter
    {
        public abstract Type ProviderType { get; }

        public abstract string DisplayName { get; }

        public abstract void ApplyActiveState(bool isActive);

        public abstract bool TryValidateActiveState(
            bool shouldBeActive,
            out string error);
    }

    [InitializeOnLoad]
    public static class PrivacyPrimaryCmpEditorCoordinator
    {
        private static bool _scheduled;
        private static bool _synchronizing;
        private static PrivacyPrimaryCmpEditorAdapter[] _adapters;

        static PrivacyPrimaryCmpEditorCoordinator()
        {
            EditorApplication.projectChanged += HandleProjectChanged;
            ScheduleSynchronize();
        }

        public static UnityPrivacyConsentProviderFactoryAsset[]
            GetActiveProviders()
        {
            return PrivacyManagerEditorUtility.GetActiveProviders();
        }

        public static string[] Validate()
        {
            PrivacyConfiguration[] configurations =
                PrivacyManagerEditorUtility.GetActiveConfigurations();
            UnityPrivacyConsentProviderFactoryAsset[] active =
                GetActiveProviders();
            var errors = new List<string>();

            if (configurations.Length == 0)
            {
                errors.Add(
                    "No Privacy Configuration is referenced by a project scene.");
            }
            else if (configurations.Length > 1)
            {
                errors.Add(
                    "More than one Privacy Configuration is referenced by " +
                    "project scenes. Keep exactly one configuration active.");
            }

            bool flowEnabled = configurations.Length == 1 &&
                               configurations[0].ConsentFlowEnabled;

            if (flowEnabled && active.Length == 0)
            {
                errors.Add(
                    "Consent Flow is enabled, but no Primary CMP is active.");
            }
            else if (active.Length > 1)
            {
                errors.Add(
                    "More than one Primary CMP is active. Keep exactly one " +
                    "interactive provider in the selected configuration.");
            }

            if (configurations.Length == 1)
            {
                errors.AddRange(
                    PrivacyManagerEditorUtility.ValidateConfiguration(
                        configurations[0]));
            }

            PrivacyPrimaryCmpEditorAdapter[] adapters = GetAdapters();
            Type activeType = flowEnabled && active.Length == 1
                ? active[0].GetType()
                : null;

            for (int index = 0; index < adapters.Length; index++)
            {
                PrivacyPrimaryCmpEditorAdapter adapter = adapters[index];
                bool shouldBeActive = activeType == adapter.ProviderType;

                if (!adapter.TryValidateActiveState(
                        shouldBeActive,
                        out string error))
                {
                    errors.Add(error);
                }
            }

            return errors.ToArray();
        }

        public static void Synchronize()
        {
            if (_synchronizing ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            _synchronizing = true;

            try
            {
                UnityPrivacyConsentProviderFactoryAsset[] active =
                    GetActiveProviders();
                Type activeType = active.Length == 1
                    ? active[0].GetType()
                    : null;
                PrivacyPrimaryCmpEditorAdapter[] adapters = GetAdapters();

                for (int index = 0; index < adapters.Length; index++)
                {
                    PrivacyPrimaryCmpEditorAdapter adapter = adapters[index];
                    adapter.ApplyActiveState(
                        activeType == adapter.ProviderType);
                }
            }
            finally
            {
                _synchronizing = false;
            }
        }

        private static void ScheduleSynchronize()
        {
            if (_scheduled)
            {
                return;
            }

            _scheduled = true;
            EditorApplication.delayCall += () =>
            {
                _scheduled = false;
                Synchronize();
            };
        }

        private static void HandleProjectChanged()
        {
            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
            ScheduleSynchronize();
        }

        private static PrivacyPrimaryCmpEditorAdapter[] GetAdapters()
        {
            if (_adapters != null)
            {
                return _adapters;
            }

            TypeCache.TypeCollection types =
                TypeCache.GetTypesDerivedFrom<
                    PrivacyPrimaryCmpEditorAdapter>();
            var adapters = new List<PrivacyPrimaryCmpEditorAdapter>();

            for (int index = 0; index < types.Count; index++)
            {
                Type type = types[index];

                if (type == null || type.IsAbstract ||
                    type.IsGenericTypeDefinition)
                {
                    continue;
                }

                if (Activator.CreateInstance(type) is
                    PrivacyPrimaryCmpEditorAdapter adapter)
                {
                    adapters.Add(adapter);
                }
            }

            adapters.Sort(
                (left, right) => string.Compare(
                    left.DisplayName,
                    right.DisplayName,
                    StringComparison.OrdinalIgnoreCase));
            _adapters = adapters.ToArray();
            return _adapters;
        }
    }
}
