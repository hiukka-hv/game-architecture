using System.IO;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.IAP.Editor
{
    public sealed partial class IAPManagerWindow : EditorWindow
    {
        private void CreateConfiguration()
        {
            if (IsEditorBusy())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create IAP Configuration",
                "IAPConfiguration",
                "asset",
                "Choose where to save the IAP Configuration.",
                GetDefaultDirectory());

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            IAPConfiguration configuration =
                CreateInstance<IAPConfiguration>();
            AssetDatabase.CreateAsset(configuration, path);
            Undo.RegisterCreatedObjectUndo(configuration, "Create IAP Configuration");
            AssetDatabase.SaveAssets();
            RefreshNow();
            SelectConfiguration(configuration);
            Selection.activeObject = configuration;
        }

        private void CreateCatalog(SerializedProperty catalogProperty)
        {
            if (IsEditorBusy())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create IAP Catalog",
                "IAPCatalog",
                "asset",
                "Choose where to save the IAP Catalog.",
                GetConfigurationDirectory());

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            IAPCatalog catalog = CreateInstance<IAPCatalog>();
            AssetDatabase.CreateAsset(catalog, path);
            Undo.RegisterCreatedObjectUndo(catalog, "Create IAP Catalog");
            catalogProperty.objectReferenceValue = catalog;
            _serializedConfiguration.ApplyModifiedProperties();
            EditorUtility.SetDirty(_configuration);
            AssetDatabase.SaveAssets();
            IAPCatalogEditorUtility.Invalidate();
            RefreshValidation();
            Selection.activeObject = catalog;
        }

        private void SelectConfiguration(IAPConfiguration configuration)
        {
            _selectionInitialized = true;
            _configuration = configuration;
            _serializedConfiguration?.Dispose();
            _serializedConfiguration = configuration == null
                ? null
                : new SerializedObject(configuration);
            RefreshValidation();
        }

        private void SelectCatalogConfiguration(IAPCatalog catalog)
        {
            if (catalog == null)
            {
                return;
            }

            IAPConfiguration match = null;
            int matches = 0;
            foreach (IAPConfiguration configuration in _configurations)
            {
                if (configuration != null && configuration.Catalog == catalog)
                {
                    match = configuration;
                    matches++;
                }
            }
            if (matches == 1)
            {
                SelectConfiguration(match);
                return;
            }
            SelectConfiguration(null);

            EditorUtility.DisplayDialog(
                "IAP Catalog",
                "This Catalog does not have one unambiguous IAP Configuration. " +
                "Assign it from the Products tab to edit it in context.",
                "OK");
        }

        private string GetConfigurationDirectory()
        {
            if (_configuration == null)
            {
                return GetDefaultDirectory();
            }

            string path = AssetDatabase.GetAssetPath(_configuration);
            string directory = Path.GetDirectoryName(path);
            return string.IsNullOrWhiteSpace(directory)
                ? "Assets"
                : directory.Replace('\\', '/');
        }

        private static string GetDefaultDirectory()
        {
            string selectedPath = Selection.activeObject == null
                ? string.Empty
                : AssetDatabase.GetAssetPath(Selection.activeObject);

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return "Assets";
            }

            if (AssetDatabase.IsValidFolder(selectedPath))
            {
                return selectedPath;
            }

            string directory = Path.GetDirectoryName(selectedPath);
            return string.IsNullOrWhiteSpace(directory)
                ? "Assets"
                : directory.Replace('\\', '/');
        }
    }
}
