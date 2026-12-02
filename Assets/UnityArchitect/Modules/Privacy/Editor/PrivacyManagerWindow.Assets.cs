using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    public sealed partial class PrivacyManagerWindow : EditorWindow
    {
        private void CreateCatalog()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Privacy Consent Catalog",
                "PrivacyConsentCatalog",
                "asset",
                "Choose where to save the Privacy Consent Catalog.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            _catalog = CreateInstance<PrivacyConsentCatalog>();
            PrivacyManagerEditorUtility.InitializeCatalog(_catalog);
            AssetDatabase.CreateAsset(_catalog, path);
            Undo.RegisterCreatedObjectUndo(_catalog, "Create Privacy Consent Catalog");
            AssetDatabase.SaveAssets();
            AssignConfigurationReference("catalog", _catalog, "Assign Privacy Consent Catalog");
            Selection.activeObject = _catalog;
        }

        private void CreateConfiguration()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Privacy Configuration",
                "PrivacyConfiguration",
                "asset",
                "Choose where to save the Privacy Configuration.");

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            _configuration = CreateInstance<PrivacyConfiguration>();
            AssetDatabase.CreateAsset(_configuration, path);
            Undo.RegisterCreatedObjectUndo(_configuration, "Create Privacy Configuration");
            AssetDatabase.SaveAssets();
            SyncSelectedAssets();
            Selection.activeObject = _configuration;
        }

        private void AssignConfigurationReference(string propertyName, UnityEngine.Object value, string undoName)
        {
            if (_configuration == null || EditorUiProperty.IsAuthoringBusy())
            {
                return;
            }

            using var serialized = new SerializedObject(_configuration);
            Undo.RegisterCompleteObjectUndo(_configuration, undoName);
            serialized.Update();
            SerializedProperty property =
                serialized.FindProperty(propertyName)
                ?? throw new InvalidOperationException(
                    $"PrivacyConfiguration field '{propertyName}' was not found.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(_configuration);
            AssetDatabase.SaveAssets();
            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
            SyncSelectedAssets();
            PrivacyPrimaryCmpEditorCoordinator.Synchronize();
        }

        private void SyncSelectedAssets()
        {
            _catalog = _configuration == null
                ? null
                : _configuration.Catalog;
            _provider = _configuration == null
                ? null
                : _configuration.ProviderFactory;
            UnityPrivacyConsentProviderFactoryAsset[] interactive =
                PrivacyManagerEditorUtility
                    .GetConfiguredInteractiveProviders(_configuration);
            _settingsProvider = interactive.Length == 1
                ? interactive[0]
                : _provider;
        }

        private static bool SharesScene(string[] catalogScenes, string[] providerScenes)
        {
            for (int catalogIndex = 0;
                 catalogIndex < catalogScenes.Length;
                 catalogIndex++)
            {
                for (int providerIndex = 0;
                     providerIndex < providerScenes.Length;
                     providerIndex++)
                {
                    if (string.Equals(
                            catalogScenes[catalogIndex],
                            providerScenes[providerIndex],
                            StringComparison.Ordinal))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void HandleProjectChanged()
        {
            SyncSelectedAssets();
            RefreshProviderDiscovery();
            Repaint();
        }
    }
}
