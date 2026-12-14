using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed partial class UINavigationPopupAuthoringWindow : EditorWindow
    {
        private void DrawPopupIdentity()
        {
            string previousName = popupName;
            string previousClass = BuildDefaultClassName(previousName);
            string previousPrefix = BuildDefaultCodePrefix(previousName);
            string previousScriptsFolder =
                BuildDefaultScriptsFolder(previousName);
            popupName = EditorGUILayout.TextField("Popup Name", popupName);

            if (!string.Equals(previousName, popupName, StringComparison.Ordinal))
            {
                popupRoute =
                    UINavigationCatalogEditorUtility.BuildDefaultPopupRoute(popupName);

                if (string.IsNullOrWhiteSpace(scriptClassName) ||
                    string.Equals(
                        scriptClassName,
                        previousClass,
                        StringComparison.Ordinal))
                {
                    scriptClassName = BuildDefaultClassName(popupName);
                }

                if (string.IsNullOrWhiteSpace(codePrefix) ||
                    string.Equals(
                        codePrefix,
                        previousPrefix,
                        StringComparison.Ordinal))
                {
                    codePrefix = BuildDefaultCodePrefix(popupName);
                }

                if (string.IsNullOrWhiteSpace(scriptPath) ||
                    string.Equals(
                        scriptPath,
                        BuildDefaultScriptPath(previousName, previousClass),
                        StringComparison.Ordinal))
                {
                    scriptPath = BuildDefaultScriptPath(popupName, scriptClassName);
                }

                if (string.IsNullOrWhiteSpace(scriptsFolder) ||
                    string.Equals(
                        scriptsFolder,
                        previousScriptsFolder,
                        StringComparison.Ordinal))
                {
                    scriptsFolder = BuildDefaultScriptsFolder(popupName);
                }

                if (string.IsNullOrWhiteSpace(prefabPath) ||
                    string.Equals(
                        prefabPath,
                        BuildDefaultPrefabPath(previousName),
                        StringComparison.Ordinal))
                {
                    prefabPath = BuildDefaultPrefabPath(popupName);
                }

                if (string.IsNullOrWhiteSpace(address) ||
                    string.Equals(
                        address,
                        BuildDefaultAddress(previousName),
                        StringComparison.Ordinal))
                {
                    address = BuildDefaultAddress(popupName);
                }
            }

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.Popup(
                    "Route ID",
                    0,
                    string.IsNullOrWhiteSpace(popupRoute)
                        ? new[] { "<None>" }
                        : new[] { popupRoute });
            }
        }

        private void DrawScriptPath()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField("Script Path", scriptPath);
                }

                if (EditorUiLayout.CompactButton("Select...", 76f))
                {
                    string selectedPath = EditorUtility.SaveFilePanelInProject(
                        "Select New Popup Script",
                        string.IsNullOrWhiteSpace(scriptClassName)
                            ? "NewPopupTarget"
                            : scriptClassName,
                        "cs",
                        "Choose the new popup script file to create.",
                        GetInitialFolder(scriptPath));

                    if (!string.IsNullOrEmpty(selectedPath))
                    {
                        scriptPath = selectedPath;
                        scriptClassName =
                            Path.GetFileNameWithoutExtension(selectedPath);
                    }
                }
            }
        }

        private void DrawScriptsFolder()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField("Scripts Folder", scriptsFolder);
                }

                if (EditorUiLayout.CompactButton("Select...", 76f))
                {
                    string initialFolder = ToAbsoluteProjectPath(
                        string.IsNullOrWhiteSpace(scriptsFolder)
                            ? DefaultFolder
                            : scriptsFolder);
                    string selected = EditorUtility.OpenFolderPanel(
                        "Select MVP Popup Scripts Folder",
                        initialFolder,
                        string.Empty);

                    if (!string.IsNullOrEmpty(selected))
                    {
                        scriptsFolder = ToAssetsFolder(selected);
                    }
                }
            }

            EditorGUILayout.LabelField(
                "Generated",
                $"{codePrefix}View, {codePrefix}Presenter, " +
                $"{codePrefix}PresenterBinder");
        }

        private void DrawPrefabPath()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField("Prefab Path", prefabPath);
                }

                if (EditorUiLayout.CompactButton("Select...", 76f))
                {
                    string selectedPath = EditorUtility.SaveFilePanelInProject(
                        "Select Popup Prefab",
                        string.IsNullOrWhiteSpace(popupName)
                            ? "NewPopup"
                            : popupName,
                        "prefab",
                        "Choose the popup prefab file to create.",
                        GetInitialFolder(prefabPath));

                    if (!string.IsNullOrEmpty(selectedPath))
                    {
                        prefabPath = selectedPath;
                        string previousName = popupName;
                        string previousClass =
                            BuildDefaultClassName(previousName);
                        string previousPrefix =
                            BuildDefaultCodePrefix(previousName);
                        string previousScriptsFolder =
                            BuildDefaultScriptsFolder(previousName);
                        popupName = Path.GetFileNameWithoutExtension(selectedPath);
                        popupRoute = UINavigationCatalogEditorUtility
                            .BuildDefaultPopupRoute(popupName);

                        if (string.IsNullOrWhiteSpace(scriptClassName) ||
                            string.Equals(
                                scriptClassName,
                                previousClass,
                                StringComparison.Ordinal))
                        {
                            scriptClassName =
                                BuildDefaultClassName(popupName);
                        }

                        if (string.IsNullOrWhiteSpace(codePrefix) ||
                            string.Equals(
                                codePrefix,
                                previousPrefix,
                                StringComparison.Ordinal))
                        {
                            codePrefix = BuildDefaultCodePrefix(popupName);
                        }

                        if (string.IsNullOrWhiteSpace(scriptPath) ||
                            string.Equals(
                                scriptPath,
                                BuildDefaultScriptPath(previousName, previousClass),
                                StringComparison.Ordinal))
                        {
                            scriptPath = BuildScriptPathBesidePrefab(selectedPath, scriptClassName);
                        }

                        if (string.IsNullOrWhiteSpace(scriptsFolder) ||
                            string.Equals(
                                scriptsFolder,
                                previousScriptsFolder,
                                StringComparison.Ordinal))
                        {
                            scriptsFolder =
                                BuildScriptsFolderBesidePrefab(selectedPath);
                        }

                        if (string.IsNullOrWhiteSpace(address) ||
                            string.Equals(
                                address,
                                BuildDefaultAddress(previousName),
                                StringComparison.Ordinal))
                        {
                            address = BuildDefaultAddress(popupName);
                        }
                    }
                }
            }
        }

        private void DrawGroup()
        {
            if (_groups.Length == 0)
            {
                EditorGUILayout.HelpBox("No Addressables group is available.", MessageType.Error);
                return;
            }

            groupIndex = Mathf.Clamp(groupIndex, 0, _groups.Length - 1);
            groupIndex = EditorGUILayout.Popup("Addressables Group", groupIndex, _groupNames);
        }

        private void DrawTransitionType()
        {
            if (_transitionTypes.Length == 0)
            {
                EditorGUILayout.HelpBox("No transition option is available.", MessageType.Error);
                return;
            }

            _transitionTypeIndex = Mathf.Clamp(_transitionTypeIndex, 0, _transitionTypes.Length - 1);
            _transitionTypeIndex = EditorGUILayout.Popup("Transition", _transitionTypeIndex, _transitionTypeNames);
            transitionTypeName = _transitionTypes[_transitionTypeIndex]
                ?.FullName ?? string.Empty;
        }
    }
}
