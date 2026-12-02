using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    internal sealed partial class SceneAuthoringWizard
    {
        private void DrawCreateNameField()
        {
            EditorGUI.BeginChangeCheck();
            string newName =
                EditorGUILayout.TextField("Scene Name", _sceneName);
            if (EditorGUI.EndChangeCheck())
            {
                string previousName = _sceneName;
                _sceneName = newName;
                UpdateDerivedNames(previousName, newName);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (EditorUiLayout.CompactButton("Apply Naming Defaults", 142f))
                {
                    ApplyNamingDefaults(_sceneName);
                    GUI.FocusControl(null);
                }
            }
        }

        private void DrawExistingSceneField()
        {
            EditorGUI.BeginChangeCheck();
            SceneAsset selected =
                (SceneAsset)EditorGUILayout.ObjectField("Scene Asset", _sceneAsset, typeof(SceneAsset), false);
            if (!EditorGUI.EndChangeCheck())
            {
                return;
            }

            _sceneAsset = selected;
            if (selected == null)
            {
                return;
            }

            string path =
                AssetDatabase.GetAssetPath(selected);
            _scenePath = path;

            if (_mode == AuthoringMode.Repair)
            {
                return;
            }

            string name =
                Path.GetFileNameWithoutExtension(path);
            ApplyNamingDefaults(name);
            _scenePath = path;
        }

        private void DrawGroupPopup()
        {
            if (AddressableAssetSettingsDefaultObject.Settings == null)
            {
                EditorGUILayout.HelpBox("AddressableAssetSettings is not configured.", MessageType.Error);

                using (new EditorGUI.DisabledScope(
                           EditorApplication
                               .isPlayingOrWillChangePlaymode ||
                           EditorApplication.isCompiling ||
                           EditorApplication.isUpdating))
                {
                    if (EditorUiLayout.PrimaryButton("Create Addressables Settings"))
                    {
                        CreateAddressableSettings();
                    }
                }

                return;
            }

            if (_groupNames.Length == 0)
            {
                EditorGUILayout.HelpBox("No Addressable groups are available.", MessageType.Error);
                return;
            }

            int selectedIndex =
                Array.IndexOf(_groupNames, _groupName);
            if (selectedIndex < 0)
            {
                selectedIndex = 0;
            }

            selectedIndex =
                EditorGUILayout.Popup("Addressable Group", selectedIndex, _groupNames);
            _groupName =
                _groupNames[selectedIndex];
        }

        private void CreateAddressableSettings()
        {
            try
            {
                SceneCatalogEditorUtility
                    .CreateDefaultAddressableSettings();
                RefreshGroups();
                Repaint();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Create Addressables Settings", exception.Message, "OK");
            }
        }

        private static string DrawAssetPathField(
            string label,
            string currentPath,
            string extension,
            string title,
            string message)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string editedPath =
                    EditorGUILayout.TextField(label, currentPath);
                if (!EditorUiLayout.CompactButton("...", 30f))
                {
                    return editedPath;
                }

                string directory =
                    Path.GetDirectoryName(editedPath)?.Replace('\\', '/');
                if (string.IsNullOrEmpty(directory) ||
                    (!string.Equals(
                         directory,
                         "Assets",
                         StringComparison.Ordinal) &&
                     !directory.StartsWith(
                         "Assets/",
                         StringComparison.Ordinal)))
                {
                    directory = "Assets";
                }

                while (!AssetDatabase.IsValidFolder(directory) &&
                       !string.Equals(
                           directory,
                           "Assets",
                           StringComparison.Ordinal))
                {
                    directory =
                        Path.GetDirectoryName(directory)?.Replace('\\', '/') ??
                        "Assets";
                }

                string defaultName =
                    Path.GetFileNameWithoutExtension(editedPath);
                if (string.IsNullOrWhiteSpace(defaultName))
                {
                    defaultName = "NewScene";
                }

                string selectedPath =
                    EditorUtility.SaveFilePanelInProject(title, defaultName, extension, message, directory);
                return string.IsNullOrEmpty(selectedPath)
                    ? editedPath
                    : selectedPath;
            }
        }

        private void DrawPreview()
        {
            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorUiLayout.DrawSectionHeader("Setup Preview");
                EditorGUILayout.LabelField(
                    "Persistent",
                    (_template ==
                     SceneAuthoringTemplate.SharedPersistent)
                        ? "Yes"
                        : "No");
                EditorGUILayout.LabelField("Scene Root", _sceneName + "SceneRoot");
                EditorGUILayout.LabelField("Service Scope", GetScopeLabel(_template));
            }
        }

        private void DrawRuntimeIdentity()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Runtime Identity");

            using (new EditorGUI.DisabledScope(_mode == AuthoringMode.Repair))
            {
                _id = EditorGUILayout.TextField("Scene ID", _id);
                _address = EditorGUILayout.TextField("Address", _address);
            }

            _template = (SceneAuthoringTemplate)EditorGUILayout.EnumPopup("Template", _template);
            DrawGroupPopup();
        }

        private void DrawAssetPaths()
        {
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Asset Paths");

            using (new EditorGUI.DisabledScope(_mode != AuthoringMode.Create))
            {
                _scenePath = DrawAssetPathField(
                    "Scene",
                    _scenePath,
                    "unity",
                    "Choose Scene Path",
                    "Choose the project folder and filename for the scene.");
            }

            using (new EditorGUI.DisabledScope(_mode == AuthoringMode.Repair))
            {
                _configPath = DrawAssetPathField(
                    "GameScene Config",
                    _configPath,
                    "asset",
                    "Choose GameScene Config Path",
                    "Choose the project folder and filename for the GameScene config.");
            }
        }

        private void DrawActionFooter()
        {
            SceneAuthoringRequest request = CreateRequest();
            bool valid = SceneAuthoringService.TryValidate(request, out string validationError);

            if (!valid)
            {
                EditorGUILayout.HelpBox(validationError, MessageType.Error);
            }
            else
            {
                EditorGUILayout.HelpBox(
                    "Preflight passed. The operation will create or update the scene structure, Addressables " +
                    "entry, GameScene config, and catalog registration as one setup.",
                    MessageType.Info);
            }

            using (new EditorGUI.DisabledScope(!valid || EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (EditorUiLayout.PrimaryButton(GetActionLabel()))
                {
                    Execute(request);
                }
            }
        }
    }
}
