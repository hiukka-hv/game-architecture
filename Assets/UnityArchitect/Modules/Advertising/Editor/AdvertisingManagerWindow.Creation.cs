using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Editor.PackageManagement;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    public sealed partial class AdvertisingManagerWindow : EditorWindow
    {
        private void CreateCatalog()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Advertising Catalog",
                "AdvertisingCatalog",
                "asset",
                "Choose where to save the Advertising Catalog.");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            _catalog = CreateInstance<AdvertisingCatalog>();
            AssetDatabase.CreateAsset(_catalog, path);
            Undo.RegisterCreatedObjectUndo(_catalog, "Create Advertising Catalog");
            AssetDatabase.SaveAssets();
            Selection.activeObject = _catalog;
            _providerIndex = 0;

            if (_configuration != null)
            {
                var serialized = new SerializedObject(_configuration);
                serialized.FindProperty("catalog").objectReferenceValue =
                    _catalog;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(_configuration);
                AssetDatabase.SaveAssets();
            }
        }

        private void CreateConfiguration()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Advertising Configuration",
                "AdvertisingConfiguration",
                "asset",
                "Choose where to save the Advertising Configuration.");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            _configuration = CreateInstance<AdvertisingConfiguration>();
            AssetDatabase.CreateAsset(_configuration, path);
            Undo.RegisterCreatedObjectUndo(_configuration, "Create Advertising Configuration");

            if (_catalog != null)
            {
                var serialized = new SerializedObject(_configuration);
                serialized.FindProperty("catalog").objectReferenceValue =
                    _catalog;
                serialized.ApplyModifiedProperties();
            }

            EditorUtility.SetDirty(_configuration);
            AssetDatabase.SaveAssets();
            Selection.activeObject = _configuration;
        }

        private void CreateProvider(Type providerType, string displayName)
        {
            if (_catalog == null ||
                providerType == null ||
                ContainsProviderType(providerType))
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {displayName} Provider",
                CreateProviderFileName(displayName),
                "asset",
                $"Choose where to save the {displayName} provider.");

            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var provider = ScriptableObject.CreateInstance(providerType)
                as UnityAdvertisingProviderFactoryAsset;

            if (provider == null)
            {
                EditorUtility.DisplayDialog(
                    "Create Advertising Provider",
                    $"Type '{providerType.Name}' did not create a Unity advertising provider.",
                    "OK");
                return;
            }

            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(provider, "Create Advertising Provider");
            AdvertisingPlacementCreatePopup.AddReference(_catalog, "providers", provider);
            AssetDatabase.SaveAssets();
            _providerIndex = _catalog.Providers.Count - 1;
            Selection.activeObject = provider;
        }

        private static string CreateProviderFileName(string displayName)
        {
            string compact = string.IsNullOrWhiteSpace(displayName)
                ? "Advertising"
                : displayName.Replace(" ", string.Empty);
            return $"{compact}AdvertisingProvider";
        }

        private void AddExistingProvider()
        {
            UnityAdvertisingProviderFactoryAsset provider = _providerToAdd;

            if (!AdvertisingCatalogEditorUtility.TryAdoptExistingProvider(_catalog, provider, out string error))
            {
                EditorUtility.DisplayDialog("Add Existing Advertising Provider", error, "OK");
                return;
            }

            for (int index = 0; index < _catalog.Providers.Count; index++)
            {
                if (ReferenceEquals(_catalog.Providers[index], provider))
                {
                    _providerIndex = index;
                    break;
                }
            }

            _providerToAdd = null;
            Selection.activeObject = provider;
            Repaint();
        }

        private void ShowAddProviderMenu(Rect anchor)
        {
            AdvertisingCatalogEditorUtility.ProviderTypeOption[] options =
                AdvertisingCatalogEditorUtility.GetProviderTypeOptions();
            var menu = new GenericMenu();

            if (options.Length == 0)
            {
                menu.AddDisabledItem(new GUIContent("No provider packages found"));
            }

            for (int index = 0; index < options.Length; index++)
            {
                AdvertisingCatalogEditorUtility.ProviderTypeOption option =
                    options[index];
                bool exists = ContainsProviderType(option.Type);

                if (exists)
                {
                    menu.AddDisabledItem(
                        new GUIContent($"{option.DisplayName} (Added)"));
                }
                else
                {
                    Type providerType = option.Type;
                    string displayName = option.DisplayName;
                    menu.AddItem(new GUIContent(displayName), false, () => CreateProvider(providerType, displayName));
                }
            }

            menu.DropDown(anchor);
        }

        private bool ContainsProviderType(Type providerType)
        {
            for (int index = 0; index < _catalog.Providers.Count; index++)
            {
                UnityAdvertisingProviderFactoryAsset provider =
                    _catalog.Providers[index];

                if (provider != null && provider.GetType() == providerType)
                {
                    return true;
                }
            }

            return false;
        }

        private static T FindFirstAsset<T>()
            where T : UnityEngine.Object
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}");

            if (guids.Length != 1)
            {
                return null;
            }

            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
    }
}
