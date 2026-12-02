using System;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupAuthoringDraft
    {
        public UINavigationPopupAuthoringMode Mode { get; }
        public UINavigationCatalog Catalog { get; }
        public string PopupName { get; }
        public string Route { get; }
        public string ScriptClassName { get; }
        public string ScriptNamespace { get; }
        public string ScriptPath { get; }
        public string CodePrefix { get; }
        public string ScriptsFolder { get; }
        public string PrefabPath { get; }
        public string Address { get; }
        public AddressableAssetGroup Group { get; }
        public Type TransitionType { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupAuthoringDraft(
            UINavigationPopupAuthoringMode mode,
            UINavigationCatalog catalog,
            string popupName,
            string route,
            string scriptClassName,
            string scriptNamespace,
            string scriptPath,
            string codePrefix,
            string scriptsFolder,
            string prefabPath,
            string address,
            AddressableAssetGroup group,
            Type transitionType,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Mode = mode;
            Catalog = catalog;
            PopupName = popupName;
            Route = route;
            ScriptClassName = scriptClassName;
            ScriptNamespace = scriptNamespace;
            ScriptPath = scriptPath;
            CodePrefix = codePrefix;
            ScriptsFolder = scriptsFolder;
            PrefabPath = prefabPath;
            Address = address;
            Group = group;
            TransitionType = transitionType;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }
}
