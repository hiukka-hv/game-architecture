using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingCatalog))]
    public sealed class AdvertisingCatalogEditor : UnityEditor.Editor
    {
        private SerializedProperty _placements;
        private SerializedProperty _providers;
        private UnityAdvertisingProviderFactoryAsset _providerToAdd;

        private void OnEnable()
        {
            _placements = serializedObject.FindProperty("placements");
            _providers = serializedObject.FindProperty("providers");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.HelpBox(
                "Concrete ad assets declare Provider and Ad Format identity. " +
                "Gameplay keeps stable Placement Keys; provider bindings " +
                "own platform Ad Unit IDs.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(
                    _placements,
                    new GUIContent("Registered Placements"),
                    true);
                EditorGUILayout.PropertyField(
                    _providers,
                    new GUIContent("Registered Providers"),
                    true);
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox(
                "Catalog routes are managed as a unit. Add an existing provider below or use Advertising Manager to create providers and placements.",
                MessageType.None);
            EditorUiLayout.DrawSectionHeader("Catalog Actions");

            using (new EditorGUILayout.HorizontalScope(
                       EditorStyles.helpBox))
            {
                _providerToAdd =
                    (UnityAdvertisingProviderFactoryAsset)
                    EditorGUILayout.ObjectField(
                        new GUIContent(
                            "Add Existing Provider",
                            "Registers the provider and every placement already referenced by its bindings."),
                        _providerToAdd,
                        typeof(UnityAdvertisingProviderFactoryAsset),
                        false);

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode ||
                           _providerToAdd == null))
                {
                    if (EditorUiLayout.CompactButton("Add", 54f))
                    {
                        AddExistingProvider();
                    }
                }
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);

            var catalog = (AdvertisingCatalog)target;

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Advertising Manager",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Repair Invalid Bindings",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Create Placement...",
                EditorUiStyles.CompactButton,
                128f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate Catalog",
                EditorUiStyles.CompactButton,
                112f);

            if (EditorUiLayout.PrimaryButton(
                    "Open Advertising Manager",
                    actionWidth))
            {
                AdvertisingManagerWindow.Open(catalog);
            }

            List<string> creationErrors =
                AdvertisingCatalogEditorUtility.GetCreationBlockingErrors(
                    catalog);

            if (creationErrors.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    "Create is blocked until invalid provider bindings are repaired.\n\n" +
                    string.Join("\n", creationErrors),
                    MessageType.Error);

                using (new EditorGUI.DisabledScope(
                           EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (EditorUiLayout.PrimaryButton(
                            "Repair Invalid Bindings",
                            actionWidth))
                    {
                        int removed =
                            AdvertisingCatalogEditorUtility.RepairInvalidBindings(
                                catalog);
                        EditorUtility.DisplayDialog(
                            "Repair Advertising Bindings",
                            removed > 0
                                ? $"Removed {removed} invalid provider binding(s)."
                                : "No repairable binding was found. Fix missing provider references above.",
                            "OK");
                    }
                }
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       catalog.Providers.Count == 0 ||
                       creationErrors.Count > 0))
            {
                if (EditorUiLayout.CompactButton(
                        "Create Placement...",
                        actionWidth,
                        "Create an Advertising placement."))
                {
                    EditorUiLayout.ShowCenteredPopup(
                        new AdvertisingPlacementCreatePopup(
                            catalog));
                }
            }

            if (catalog.Providers.Count == 0)
            {
                EditorGUILayout.HelpBox(
                    "Assign a provider first. Use the Simulation provider " +
                    "to test without a vendor SDK.",
                    MessageType.Warning);
            }

            if (EditorUiLayout.CompactButton(
                    "Validate Catalog",
                    actionWidth))
            {
                ValidateCatalog();
            }
        }

        private void AddExistingProvider()
        {
            var catalog = (AdvertisingCatalog)target;

            if (!AdvertisingCatalogEditorUtility.TryAdoptExistingProvider(
                    catalog,
                    _providerToAdd,
                    out string error))
            {
                EditorUtility.DisplayDialog(
                    "Add Existing Advertising Provider",
                    error,
                    "OK");
                return;
            }

            _providerToAdd = null;
            serializedObject.Update();
            Repaint();
        }

        private void ValidateCatalog()
        {
            AdvertisingCatalogEditorUtility.Invalidate();
            List<string> errors =
                AdvertisingCatalogEditorUtility.ValidateCatalog(
                    (AdvertisingCatalog)target);

            EditorUtility.DisplayDialog(
                "Advertising Catalog Validation",
                errors.Count == 0
                    ? "Placements, provider bindings, formats, and platform Ad Unit IDs are valid."
                    : string.Join("\n\n", errors),
                "OK");
        }
    }

    internal sealed class AdvertisingPlacementCreatePopup :
        PopupWindowContent
    {
        private const float Width = 480f;
        private const float Height = 440f;

        private readonly AdvertisingCatalog _catalog;
        private readonly UnityAdvertisingProviderFactoryAsset[] _providers;
        private readonly string[] _providerNames;
        private int _providerIndex;
        private readonly UnityAdvertisingProviderFactoryAsset _lockedProvider;
        private readonly Type _lockedAdAssetType;
        private int _adTypeIndex;
        private string _placementName = string.Empty;
        private string _placementKey = string.Empty;
        private bool _keyWasEdited;
        private bool _sameAdUnitId;
        private string _androidAdUnitId = string.Empty;
        private string _appleAdUnitId = string.Empty;
        private bool _autoPreload = true;
        private float _minimumIntervalSeconds;
        private bool _limitShowsPerSession;
        private int _maxShowsPerSession;
        private string _error = string.Empty;

        public AdvertisingPlacementCreatePopup(AdvertisingCatalog catalog)
            : this(catalog, null, null)
        {
        }

        public AdvertisingPlacementCreatePopup(
            AdvertisingCatalog catalog,
            UnityAdvertisingProviderFactoryAsset provider,
            Type adAssetType)
        {
            _catalog = catalog
                ? catalog
                : throw new ArgumentNullException(nameof(catalog));
            _lockedProvider = provider;
            _lockedAdAssetType = adAssetType;
            _providers = new UnityAdvertisingProviderFactoryAsset[
                catalog.Providers.Count];
            _providerNames = new string[_providers.Length];

            for (int index = 0; index < _providers.Length; index++)
            {
                _providers[index] = catalog.Providers[index];
                AdvertisingProviderAttribute metadata =
                    AdvertisingAdMetadata.GetProvider(
                        _providers[index]?.GetType());
                _providerNames[index] = _providers[index] == null
                    ? "Missing Provider"
                    : metadata?.DisplayName ?? _providers[index].name;

                if (ReferenceEquals(_providers[index], provider))
                {
                    _providerIndex = index;
                }
            }
        }

        public override Vector2 GetWindowSize()
        {
            return new Vector2(Width, Height);
        }

        public override void OnGUI(Rect rect)
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawPageHeader(
                "Create Advertising Placement",
                "Create one provider-owned placement and its platform " +
                "binding.");

            List<string> creationErrors =
                AdvertisingCatalogEditorUtility.GetCreationBlockingErrors(
                    _catalog);

            if (creationErrors.Count > 0)
            {
                EditorGUILayout.HelpBox(
                    "Repair invalid provider bindings in Advertising Manager before creating a placement.\n\n" +
                    string.Join("\n", creationErrors),
                    MessageType.Error);
                return;
            }

            if (_providers.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "Assign a provider to the catalog first.",
                    MessageType.Error);
                return;
            }

            UnityAdvertisingProviderFactoryAsset provider;

            if (_lockedProvider != null)
            {
                provider = _lockedProvider;
                EditorGUILayout.ObjectField(
                    "Provider",
                    provider,
                    provider.GetType(),
                    false);
            }
            else
            {
                EditorGUI.BeginChangeCheck();
                _providerIndex = EditorGUILayout.Popup(
                    "Provider",
                    _providerIndex,
                    _providerNames);

                if (EditorGUI.EndChangeCheck())
                {
                    _adTypeIndex = 0;
                }

                _providerIndex = Mathf.Clamp(
                    _providerIndex,
                    0,
                    _providers.Length - 1);
                provider = _providers[_providerIndex];
            }

            AdvertisingCatalogEditorUtility.AdTypeOption[] adTypes =
                AdvertisingCatalogEditorUtility.GetAdTypeOptions(provider);

            if (provider == null || adTypes.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "The selected provider does not register any concrete ad types.",
                    MessageType.Error);
                return;
            }

            string previousName = _placementName;
            _placementName = EditorGUILayout.TextField(
                "Name",
                _placementName);

            if (!_keyWasEdited && previousName != _placementName)
            {
                _placementKey = CreateKey(_placementName);
            }

            EditorGUI.BeginChangeCheck();
            _placementKey = EditorGUILayout.TextField(
                "Placement Key",
                _placementKey);

            if (EditorGUI.EndChangeCheck())
            {
                _keyWasEdited = true;
            }

            string[] adTypeNames = new string[adTypes.Length];
            bool lockedTypeFound = _lockedAdAssetType == null;

            for (int index = 0; index < adTypes.Length; index++)
            {
                AdvertisingCatalogEditorUtility.AdTypeOption option =
                    adTypes[index];
                adTypeNames[index] = option.Format.DisplayName;

                if (option.Type == _lockedAdAssetType)
                {
                    _adTypeIndex = index;
                    lockedTypeFound = true;
                }
            }

            if (!lockedTypeFound)
            {
                EditorGUILayout.HelpBox(
                    $"Ad type '{_lockedAdAssetType.Name}' is not registered by provider '{provider.name}'.",
                    MessageType.Error);
                return;
            }

            _adTypeIndex = Mathf.Clamp(
                _adTypeIndex,
                0,
                adTypes.Length - 1);

            if (_lockedAdAssetType == null)
            {
                _adTypeIndex = EditorGUILayout.Popup(
                    new GUIContent(
                        "Ad Type",
                        "Concrete ad types are registered by the selected provider."),
                    _adTypeIndex,
                    adTypeNames);
            }
            else
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField(
                        "Ad Type",
                        adTypeNames[_adTypeIndex]);
                }
            }

            AdvertisingCatalogEditorUtility.AdTypeOption selectedAdType =
                adTypes[_adTypeIndex];

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(
                    "Behavior",
                    selectedAdType.Format.Behavior.ToString());
            }

            if (provider.RequiresPlatformAdUnitId)
            {
                _sameAdUnitId = EditorGUILayout.Toggle(
                    "Same Ad Unit ID",
                    _sameAdUnitId);
                _androidAdUnitId = EditorGUILayout.TextField(
                    _sameAdUnitId ? "Ad Unit ID" : "Android Ad Unit ID",
                    _androidAdUnitId);

                if (!_sameAdUnitId)
                {
                    _appleAdUnitId = EditorGUILayout.TextField(
                        "Apple Ad Unit ID",
                        _appleAdUnitId);
                }
            }

            _autoPreload = EditorGUILayout.Toggle(
                "Auto Preload",
                _autoPreload);

            if (selectedAdType.Format.Behavior !=
                AdvertisingBehavior.Display)
            {
                _minimumIntervalSeconds = Mathf.Max(
                    0f,
                    EditorGUILayout.FloatField(
                        new GUIContent(
                            "Minimum Interval (s)",
                            "Cooldown after a successful show. Zero disables the cooldown."),
                        _minimumIntervalSeconds));
                _limitShowsPerSession = EditorGUILayout.Toggle(
                    new GUIContent(
                        "Limit Shows Per Session",
                        "Disabled stores zero, which means Unlimited."),
                    _limitShowsPerSession);

                if (_limitShowsPerSession)
                {
                    _maxShowsPerSession = Mathf.Max(
                        1,
                        EditorGUILayout.IntField(
                            "Maximum Shows",
                            Mathf.Max(1, _maxShowsPerSession)));
                }
            }

            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Error);
            }

            GUILayout.FlexibleSpace();

            using (new EditorGUILayout.HorizontalScope())
            {
                if (EditorUiLayout.CompactButton(
                        "Cancel",
                        EditorUiMetrics.StandardActionWidth))
                {
                    editorWindow.Close();
                }

                using (new EditorGUI.DisabledScope(
                           string.IsNullOrWhiteSpace(_placementName) ||
                           string.IsNullOrWhiteSpace(_placementKey)))
                {
                    if (EditorUiLayout.CompactButton(
                            "Create",
                            EditorUiMetrics.StandardActionWidth,
                            "Create the configured Advertising placement."))
                    {
                        TryCreate(provider, selectedAdType.Type);
                    }
                }
            }
        }

        private void TryCreate(
            UnityAdvertisingProviderFactoryAsset provider,
            Type adAssetType)
        {
            List<string> creationErrors =
                AdvertisingCatalogEditorUtility.GetCreationBlockingErrors(
                    _catalog);

            if (creationErrors.Count > 0)
            {
                _error = string.Join("\n", creationErrors);
                return;
            }

            string appleId = _sameAdUnitId
                ? _androidAdUnitId
                : _appleAdUnitId;
            string conflict =
                AdvertisingCatalogEditorUtility.FindPlacementConflict(
                    _placementKey,
                    _androidAdUnitId,
                    appleId,
                    provider);

            if (!string.IsNullOrEmpty(conflict))
            {
                _error = conflict;
                return;
            }

            string path = ChooseAssetPath(_catalog, _placementName);

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var placement = ScriptableObject.CreateInstance(adAssetType)
                as AdvertisingPlacementAsset;

            if (placement == null)
            {
                _error =
                    $"Ad type '{adAssetType?.Name}' did not create an AdvertisingPlacementAsset.";
                return;
            }
            bool addedToCatalog = false;
            bool addedToProvider = false;

            try
            {
                var serialized = new SerializedObject(placement);
                serialized.FindProperty("placementKey").stringValue =
                    _placementKey.Trim();
                serialized.FindProperty("autoPreload").boolValue =
                    _autoPreload;
                serialized.FindProperty("minimumIntervalSeconds").floatValue =
                    placement.Behavior == AdvertisingBehavior.Display
                        ? 0f
                        : Mathf.Max(0f, _minimumIntervalSeconds);
                serialized.FindProperty("maxShowsPerSession").intValue =
                    placement.Behavior == AdvertisingBehavior.Display ||
                    !_limitShowsPerSession
                        ? 0
                        : Mathf.Max(1, _maxShowsPerSession);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                placement.Validate();
                AssetDatabase.CreateAsset(placement, path);
                Undo.RegisterCreatedObjectUndo(
                    placement,
                    "Create Advertising Placement");
                AddReference(_catalog, "placements", placement);
                addedToCatalog = true;
                AddBinding(
                    provider,
                    placement,
                    _androidAdUnitId,
                    appleId);
                addedToProvider = true;
                ValidateCreatedProviderRoute(provider);
                AssetDatabase.SaveAssets();
                AdvertisingCatalogEditorUtility.Invalidate();
                Selection.activeObject = placement;
                editorWindow.Close();
            }
            catch (Exception exception)
            {
                _error = exception.Message;

                if (addedToProvider)
                {
                    RemoveBinding(provider, placement);
                }

                if (addedToCatalog)
                {
                    RemoveReference(_catalog, "placements", placement);
                }

                if (AssetDatabase.Contains(placement))
                {
                    AssetDatabase.DeleteAsset(
                        AssetDatabase.GetAssetPath(placement));
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(placement);
                }

                EditorUtility.DisplayDialog(
                    "Create Advertising Placement Failed",
                    $"{_error}\n\nThe incomplete placement was rolled back and no asset was kept.",
                    "OK");
            }
        }

        private void ValidateCreatedProviderRoute(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            var placements = new List<AdvertisingPlacementAsset>(
                provider.Bindings.Count);

            for (int index = 0; index < provider.Bindings.Count; index++)
            {
                AdvertisingPlacementAsset placement =
                    provider.Bindings[index]?.Placement;

                if (placement == null || !_catalog.Contains(placement))
                {
                    throw new InvalidOperationException(
                        $"Provider '{provider.name}' contains an invalid placement binding.");
                }

                placements.Add(placement);
            }

            provider.Validate(placements);
        }

        internal static string ChooseAssetPath(
            UnityEngine.Object owner,
            string defaultName)
        {
            string ownerPath = AssetDatabase.GetAssetPath(owner);
            string directory = string.IsNullOrEmpty(ownerPath)
                ? "Assets"
                : Path.GetDirectoryName(ownerPath)?.Replace('\\', '/');
            return EditorUtility.SaveFilePanelInProject(
                "Create Advertising Placement",
                string.IsNullOrWhiteSpace(defaultName)
                    ? "AdvertisingPlacement"
                    : defaultName.Trim(),
                "asset",
                "Choose where to save the placement asset.",
                string.IsNullOrEmpty(directory) ? "Assets" : directory);
        }

        internal static void AddReference(
            AdvertisingCatalog catalog,
            string propertyName,
            UnityEngine.Object value)
        {
            Undo.RecordObject(catalog, "Add Advertising Placement");
            var serialized = new SerializedObject(catalog);
            serialized.Update();
            SerializedProperty array = serialized.FindProperty(propertyName);
            int index = array.arraySize;
            array.arraySize++;
            array.GetArrayElementAtIndex(index).objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(catalog);
        }

        internal static void RemoveReference(
            AdvertisingCatalog catalog,
            string propertyName,
            UnityEngine.Object value)
        {
            RemoveObjectReference(catalog, propertyName, value);
        }

        private static void AddBinding(
            UnityAdvertisingProviderFactoryAsset provider,
            AdvertisingPlacementAsset placement,
            string androidAdUnitId,
            string appleAdUnitId)
        {
            Undo.RecordObject(provider, "Add Advertising Provider Binding");
            var serialized = new SerializedObject(provider);
            serialized.Update();
            SerializedProperty bindings = serialized.FindProperty("bindings");
            int index = bindings.arraySize;
            bindings.arraySize++;
            SerializedProperty binding = bindings.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("placement").objectReferenceValue =
                placement;
            binding.FindPropertyRelative("androidAdUnitId").stringValue =
                androidAdUnitId?.Trim() ?? string.Empty;
            binding.FindPropertyRelative("appleAdUnitId").stringValue =
                appleAdUnitId?.Trim() ?? string.Empty;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(provider);
        }

        private static void RemoveBinding(
            UnityAdvertisingProviderFactoryAsset provider,
            AdvertisingPlacementAsset placement)
        {
            RemoveObjectReference(provider, "bindings", placement);
        }

        private static void RemoveObjectReference(
            UnityEngine.Object owner,
            string propertyName,
            UnityEngine.Object value)
        {
            Undo.RecordObject(owner, "Rollback Advertising Asset");
            var serialized = new SerializedObject(owner);
            serialized.Update();
            SerializedProperty array = serialized.FindProperty(propertyName);

            for (int index = array.arraySize - 1; index >= 0; index--)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(index);
                SerializedProperty reference =
                    element.propertyType == SerializedPropertyType.ObjectReference
                        ? element
                        : element.FindPropertyRelative("placement");

                if (reference?.objectReferenceValue != value)
                {
                    continue;
                }

                int previousSize = array.arraySize;
                array.DeleteArrayElementAtIndex(index);

                if (array.arraySize == previousSize)
                {
                    array.DeleteArrayElementAtIndex(index);
                }

                break;
            }

            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(owner);
        }

        private static string CreateKey(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var characters = new List<char>(value.Length + 8);
            bool separatorPending = false;
            char previousAlphaNumeric = '\0';

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];

                if (!char.IsLetterOrDigit(character))
                {
                    separatorPending = characters.Count > 0;
                    previousAlphaNumeric = '\0';
                    continue;
                }

                bool wordBoundary = false;

                if (previousAlphaNumeric != '\0')
                {
                    if (char.IsUpper(character))
                    {
                        bool nextIsLower = index + 1 < value.Length &&
                                           char.IsLower(value[index + 1]);
                        wordBoundary =
                            char.IsLower(previousAlphaNumeric) ||
                            char.IsDigit(previousAlphaNumeric) ||
                            (char.IsUpper(previousAlphaNumeric) &&
                             nextIsLower);
                    }
                    else if (char.IsDigit(character))
                    {
                        wordBoundary = char.IsLetter(previousAlphaNumeric);
                    }
                    else if (char.IsLetter(character))
                    {
                        wordBoundary = char.IsDigit(previousAlphaNumeric);
                    }
                }

                if ((separatorPending || wordBoundary) &&
                    characters.Count > 0 &&
                    characters[characters.Count - 1] != '_')
                {
                    characters.Add('_');
                }

                characters.Add(char.ToLowerInvariant(character));
                separatorPending = false;
                previousAlphaNumeric = character;
            }

            return new string(characters.ToArray());
        }
    }
}
