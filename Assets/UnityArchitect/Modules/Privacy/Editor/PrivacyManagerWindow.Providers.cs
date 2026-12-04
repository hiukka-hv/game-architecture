using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public sealed partial class PrivacyManagerWindow : EditorWindow
    {
        private void DrawProvider()
        {
            using (EditorUiPage.Card("Primary CMP"))
            {
                UnityPrivacyConsentProviderFactoryAsset[] activeProviders =
                    PrivacyPrimaryCmpEditorCoordinator.GetActiveProviders();
                EditorGUILayout.HelpBox(
                    GetProviderStatusMessage(activeProviders),
                    !_configuration.ConsentFlowEnabled || activeProviders.Length == 1
                        ? MessageType.Info
                        : MessageType.Error);

                DrawProviderAssetField();

                if (_providerOptions.Length == 0)
                {
                    DrawNoProviderAvailable();
                    return;
                }

                DrawProviderTypePicker();

                if (_provider == null)
                {
                    EditorGUILayout.HelpBox(
                        "Create or select the one provider allowed to present consent UI. Use a Composite provider " +
                        "only when passive providers also own other purposes.",
                        MessageType.Warning);
                    return;
                }

                DrawProviderSettings();
            }
        }

        private string GetProviderStatusMessage(UnityPrivacyConsentProviderFactoryAsset[] activeProviders)
        {
            if (!_configuration.ConsentFlowEnabled)
            {
                return _provider == null
                    ? "Consent Flow is disabled. No Primary CMP will be initialized."
                    : $"Consent Flow is disabled. '{_provider.name}' is preserved but inactive.";
            }

            if (activeProviders.Length == 1)
            {
                return $"Active Primary CMP: {activeProviders[0].name}. The Privacy Configuration is the " +
                    "source of truth.";
            }

            return activeProviders.Length == 0
                ? "No provider asset is referenced by a project scene. Assign exactly one provider in " +
                  "project composition."
                : "Multiple provider assets are referenced by project scenes. Keep exactly one Primary CMP.";
        }

        private void DrawProviderAssetField()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                UnityPrivacyConsentProviderFactoryAsset selected = (UnityPrivacyConsentProviderFactoryAsset)
                    EditorGUILayout.ObjectField(
                        "Provider Asset",
                        _provider,
                        typeof(UnityPrivacyConsentProviderFactoryAsset),
                        false);

                if (EditorGUI.EndChangeCheck())
                {
                    AssignConfigurationReference("providerFactory", selected, "Select Privacy Provider");
                    ResetProviderEditor();
                }

                using (new EditorGUI.DisabledScope(_provider == null))
                {
                    if (EditorUiLayout.CompactButton("Select"))
                    {
                        Selection.activeObject = _provider;
                        EditorGUIUtility.PingObject(_provider);
                    }
                }
            }
        }

        private static void DrawNoProviderAvailable()
        {
            EditorGUILayout.HelpBox(
                "No concrete Privacy provider is available. Install a provider package and its required SDK first.",
                MessageType.Error);

            if (EditorUiLayout.PrimaryButton("Open Package Setup"))
            {
                EditorApplication.ExecuteMenuItem("Tools/Unity Architect/Package Setup");
            }
        }

        private void DrawProviderTypePicker()
        {
            _providerTypeIndex = Mathf.Clamp(_providerTypeIndex, 0, _providerOptions.Length - 1);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                _providerTypeIndex = EditorGUILayout.Popup("Available Type", _providerTypeIndex, _providerOptionNames);

                if (EditorGUI.EndChangeCheck())
                {
                    RefreshExistingProviderForSelectedType();
                }

                if (_existingProviders.Length > 0)
                {
                    if (EditorUiLayout.CompactButton(
                            "Use",
                            EditorUiMetrics.StandardActionWidth,
                            "Choose an existing provider asset by name and path."))
                    {
                        ShowProviderMenu();
                    }
                }
                else if (EditorUiLayout.CompactButton(
                    "Create",
                    EditorUiMetrics.StandardActionWidth,
                    "Create a provider of the selected type."))
                {
                    CreateProvider(_providerOptions[_providerTypeIndex]);
                }
            }
        }

        private void DrawProviderSettings()
        {
            using (EditorUiPage.Card(_settingsProvider == null
                    ? "Provider Settings"
                    : $"Primary CMP Settings — {_settingsProvider.name}"))
            {
                UnityEditor.Editor.CreateCachedEditor(_settingsProvider ?? _provider, null, ref _providerEditor);
                if (_providerEditor is PrivacyProviderEditor providerEditor)
                {
                    providerEditor.Configuration = _configuration;
                }

                _providerEditor?.OnInspectorGUI();
            }
        }

        private void DrawCompositionStatus()
        {
            using (EditorUiPage.Card("Project Composition"))
            {
                string[] configurationScenes =
                    PrivacyManagerEditorUtility.GetReferencingScenes(_configuration);
                bool active = configurationScenes.Length > 0;

                EditorGUILayout.HelpBox(
                    active
                        ? "The Privacy Configuration is referenced by project " +
                          "composition and is the source of truth."
                        : "The Privacy Configuration is not referenced by a " +
                          "project scene. Assign it to the Privacy Consent " +
                          "installer and register: new UnityPrivacyModule" +
                          "(configuration).",
                    active ? MessageType.Info : MessageType.Warning);
            }
        }

        private void CreateProvider(PrivacyManagerEditorUtility.ProviderOption option)
        {
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {option.DisplayName} Privacy Provider",
                option.Type.Name.Replace("FactoryAsset", string.Empty),
                "asset",
                $"Choose where to save the {option.DisplayName} provider.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            var provider = CreateInstance(option.Type) as
                UnityPrivacyConsentProviderFactoryAsset;

            if (provider == null)
            {
                EditorUtility.DisplayDialog(
                    "Create Privacy Provider",
                    $"Type '{option.Type.FullName}' is not a valid Privacy provider.",
                    "OK");
                return;
            }

            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(provider, "Create Privacy Provider");
            AssetDatabase.SaveAssets();
            _provider = provider;
            AssignConfigurationReference("providerFactory", provider, "Assign Privacy Provider");
            RefreshExistingProviderForSelectedType();
            ResetProviderEditor();
            Selection.activeObject = provider;
        }

        private void RefreshProviderDiscovery()
        {
            _providerOptions =
                PrivacyManagerEditorUtility.GetProviderOptions();
            _providerOptionNames = new string[_providerOptions.Length];

            for (int index = 0; index < _providerOptions.Length; index++)
            {
                _providerOptionNames[index] =
                    _providerOptions[index].DisplayName;
            }

            _providerTypeIndex = _providerOptions.Length == 0
                ? 0
                : Mathf.Clamp(_providerTypeIndex, 0, _providerOptions.Length - 1);
            RefreshExistingProviderForSelectedType();
        }

        private void RefreshExistingProviderForSelectedType()
        {
            _existingProviders = _providerOptions.Length == 0
                ? Array.Empty<UnityPrivacyConsentProviderFactoryAsset>()
                : PrivacyManagerEditorUtility.FindProviderAssets(_providerOptions[_providerTypeIndex].Type);
        }

        private void ShowProviderMenu()
        {
            PrivacyConfiguration owner = _configuration;
            Type providerType = _providerOptions[_providerTypeIndex].Type;
            EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(owner);
            GenericMenu menu = new GenericMenu();
            foreach (UnityPrivacyConsentProviderFactoryAsset provider in _existingProviders)
            {
                string path = AssetDatabase.GetAssetPath(provider);
                menu.AddItem(new GUIContent(provider.name + " — " + path.Replace('/', '∕')),
                    owner != null && owner.ProviderFactory == provider,
                    () => TryAssignProvider(owner, providerType, provider, snapshot));
            }
            menu.ShowAsContext();
        }

        private bool TryAssignProvider(
            PrivacyConfiguration owner,
            Type providerType,
            UnityPrivacyConsentProviderFactoryAsset provider,
            EditorUiSelectionSnapshot snapshot)
        {
            if (this == null || owner == null || owner != _configuration ||
                !snapshot.IsCurrent() || provider == null ||
                _providerOptions.Length == 0 || _providerTypeIndex >= _providerOptions.Length ||
                _providerOptions[_providerTypeIndex].Type != providerType ||
                Array.IndexOf(PrivacyManagerEditorUtility.FindProviderAssets(providerType), provider) < 0)
            {
                return false;
            }
            AssignConfigurationReference("providerFactory", provider, "Select Privacy Provider");
            ResetProviderEditor();
            Selection.activeObject = provider;
            return true;
        }

        private void ResetProviderEditor()
        {
            if (_providerEditor == null)
            {
                return;
            }

            DestroyImmediate(_providerEditor);
            _providerEditor = null;
        }
    }
}
