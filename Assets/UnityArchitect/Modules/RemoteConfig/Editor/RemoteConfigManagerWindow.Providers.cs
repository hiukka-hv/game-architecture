using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    public sealed partial class RemoteConfigManagerWindow : EditorWindow
    {
        private void DrawProviderAndCache()
        {
            EditorGUILayout.Space(6f);
            _showProviderAndCache = EditorGUILayout.Foldout(_showProviderAndCache, "Provider & Cache — Advanced", true);
            if (!_showProviderAndCache)
            {
                return;
            }

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                DrawProvider(_serializedConfig.FindProperty("source"));
                SerializedProperty isCacheDisabled =
                    _serializedConfig.FindProperty("isCacheDisabled");
                bool isCacheEnabled = !isCacheDisabled.boolValue;
                bool nextCacheEnabled = EditorGUILayout.Toggle(SaveLastValuesContent, isCacheEnabled);
                if (nextCacheEnabled != isCacheEnabled)
                {
                    isCacheDisabled.boolValue = !nextCacheEnabled;
                    isCacheEnabled = nextCacheEnabled;
                }

                if (isCacheEnabled)
                {
                    EditorGUILayout.PropertyField(_serializedConfig.FindProperty("cacheKey"), CacheKeyContent);
                }
                else
                {
                    EditorGUILayout.LabelField(
                        "Remote Config runs without Save when caching is " +
                        "disabled.",
                        EditorStyles.miniLabel);
                }
            }
        }

        private void DrawProvider(SerializedProperty source)
        {
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                using (new EditorGUILayout.VerticalScope())
                {
                    EditorGUILayout.PropertyField(source, ProviderContent);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        DrawProviderAction(source);
                    }
                }
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(source, ProviderContent);
                DrawProviderAction(source);
            }
        }

        private void DrawProviderAction(SerializedProperty source)
        {
            if (source.objectReferenceValue != null)
            {
                if (EditorUiLayout.CompactButton("Ping", 58f))
                {
                    Selection.activeObject = source.objectReferenceValue;
                    EditorGUIUtility.PingObject(source.objectReferenceValue);
                }
                return;
            }

            if (_providerTypes.Count == 0)
            {
                if (EditorUiLayout.CompactButton("Package Setup", 96f))
                {
                    EditorApplication.ExecuteMenuItem("Tools/Unity Architect/Package Setup");
                }
                return;
            }

            if (EditorUiLayout.CompactButton("Create", 58f))
            {
                ShowCreateProviderMenu();
            }
        }

        private void ShowCreateProviderMenu()
        {
            var menu = new GenericMenu();
            for (int index = 0; index < _providerTypes.Count; index++)
            {
                Type providerType = _providerTypes[index];
                string label = _providerLabels[index];
                menu.AddItem(new GUIContent(label), false, () => CreateProvider(providerType));
            }
            menu.ShowAsContext();
        }

        private void CreateProvider(Type providerType)
        {
            if (providerType == null ||
                providerType.IsAbstract ||
                !typeof(RemoteConfigSourceAsset).IsAssignableFrom(
                    providerType))
            {
                throw new InvalidOperationException("Remote Config provider type is invalid.");
            }

            string configPath = AssetDatabase.GetAssetPath(_selected);
            string directory = string.IsNullOrEmpty(configPath)
                ? "Assets"
                : Path.GetDirectoryName(configPath)?.Replace('\\', '/');
            string defaultName = providerType.Name.Replace("Asset", string.Empty);
            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {_providerLabels[_providerTypes.IndexOf(providerType)]}",
                defaultName,
                "asset",
                "Select where to save the Remote Config provider asset.",
                directory);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var provider = CreateInstance(providerType) as
                RemoteConfigSourceAsset;
            if (provider == null)
            {
                throw new InvalidOperationException(
                    $"Type '{providerType.FullName}' could not create a " +
                    "Remote Config provider asset.");
            }

            provider.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(provider, path);
            Undo.RegisterCreatedObjectUndo(provider, "Create Remote Config Provider");
            Undo.RecordObject(_selected, "Assign Remote Config Provider");
            _serializedConfig.Update();
            _serializedConfig.FindProperty("source")
                .objectReferenceValue = provider;
            _serializedConfig.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            CaptureSelectedDirtyCount();
            ValidateSelected();
            Selection.activeObject = provider;
            EditorGUIUtility.PingObject(provider);
        }

        private void CreateConfig()
        {
            string path = EditorUtility.SaveFilePanelInProject(
                "Create Remote Config Asset",
                "RemoteConfig",
                "asset",
                "Select where to save the Remote Config asset.",
                "Assets");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            var config = CreateInstance<RemoteConfigConfig>();
            config.name = Path.GetFileNameWithoutExtension(path);
            AssetDatabase.CreateAsset(config, path);
            Undo.RegisterCreatedObjectUndo(config, "Create Remote Config");
            AssetDatabase.SaveAssets();
            RemoteConfigKeyCache.Invalidate();
            RefreshConfigs();
            Select(config);
            EditorGUIUtility.PingObject(config);
        }

        private void RefreshProviderTypes()
        {
            _providerTypes.Clear();
            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         RemoteConfigSourceAsset>())
            {
                if (!type.IsAbstract &&
                    !type.IsGenericTypeDefinition &&
                    typeof(ScriptableObject).IsAssignableFrom(type))
                {
                    _providerTypes.Add(type);
                }
            }

            _providerTypes.Sort(
                (left, right) => string.Compare(
                    GetProviderDisplayName(left),
                    GetProviderDisplayName(right),
                    StringComparison.OrdinalIgnoreCase));
            _providerLabels = new string[_providerTypes.Count];
            for (int index = 0; index < _providerTypes.Count; index++)
            {
                _providerLabels[index] =
                    GetProviderDisplayName(_providerTypes[index]);
            }
        }

        private static string GetProviderDisplayName(Type type)
        {
            string name = type.Name.Replace("SourceAsset", string.Empty);
            return ObjectNames.NicifyVariableName(name);
        }
    }
}
