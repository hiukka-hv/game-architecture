using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupAuthoringWindow : EditorWindow
    {
        private const string DefaultFolder = "Assets/Game/UI/Popups";

        [SerializeField]
        private UINavigationCatalog catalog;

        [SerializeField]
        private string popupName = "NewPopup";

        [SerializeField]
        private string prefabFolder = DefaultFolder;

        [SerializeField]
        private string address = "UI/Popups/NewPopup";

        [SerializeField]
        private int groupIndex;

        [SerializeField]
        private int screenTypeIndex;

        [SerializeField]
        private bool addFadeTransition = true;

        [SerializeField]
        private UINavigationLoadPolicy loadPolicy =
            UINavigationLoadPolicy.KeepAlive;

        [SerializeField]
        private UINavigationPreloadMode preloadMode =
            UINavigationPreloadMode.None;

        private AddressableAssetGroup[] _groups =
            Array.Empty<AddressableAssetGroup>();
        private string[] _groupNames = Array.Empty<string>();
        private Type[] _screenTypes = Array.Empty<Type>();
        private string[] _screenTypeNames = Array.Empty<string>();

        public static void Open(UINavigationCatalog targetCatalog)
        {
            UINavigationPopupAuthoringWindow window =
                GetWindow<UINavigationPopupAuthoringWindow>(true);
            window.titleContent = new GUIContent("Create UI Popup");
            window.minSize = new Vector2(420f, 390f);
            window.catalog = targetCatalog;
            window.RefreshOptions();
            window.Show();
        }

        private void OnEnable()
        {
            RefreshOptions();
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Creates an inactive Popup prefab, registers it as " +
                "Addressable, and adds one stable entry to this catalog.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Catalog",
                    catalog,
                    typeof(UINavigationCatalog),
                    false);
            }

            string previousName = popupName;
            popupName = EditorGUILayout.TextField("Popup Name", popupName);

            if (!string.Equals(previousName, popupName, StringComparison.Ordinal) &&
                (string.IsNullOrWhiteSpace(address) ||
                 string.Equals(
                     address,
                     BuildDefaultAddress(previousName),
                     StringComparison.Ordinal)))
            {
                address = BuildDefaultAddress(popupName);
            }

            prefabFolder = EditorGUILayout.TextField(
                "Prefab Folder",
                prefabFolder);
            address = EditorGUILayout.TextField("Address", address);

            DrawOptions();

            addFadeTransition = EditorGUILayout.Toggle(
                "Add Fade Transition",
                addFadeTransition);
            loadPolicy = (UINavigationLoadPolicy)EditorGUILayout.EnumPopup(
                "Load Policy",
                loadPolicy);
            preloadMode = (UINavigationPreloadMode)EditorGUILayout.EnumPopup(
                "Preload Mode",
                preloadMode);

            EditorGUILayout.Space(10f);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       catalog == null ||
                       _groups.Length == 0 ||
                       _screenTypes.Length == 0))
            {
                if (GUILayout.Button("Create Popup", GUILayout.Height(34f)))
                {
                    CreatePopup();
                }
            }
        }

        private void DrawOptions()
        {
            if (_groups.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No Addressables group is available.",
                    MessageType.Error);
            }
            else
            {
                groupIndex = Mathf.Clamp(
                    groupIndex,
                    0,
                    _groups.Length - 1);
                groupIndex = EditorGUILayout.Popup(
                    "Addressables Group",
                    groupIndex,
                    _groupNames);
            }

            if (_screenTypes.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No concrete UnityUINavigationScreen type is available.",
                    MessageType.Error);
            }
            else
            {
                screenTypeIndex = Mathf.Clamp(
                    screenTypeIndex,
                    0,
                    _screenTypes.Length - 1);
                screenTypeIndex = EditorGUILayout.Popup(
                    "Screen Component",
                    screenTypeIndex,
                    _screenTypeNames);
            }
        }

        private void CreatePopup()
        {
            try
            {
                UINavigationPopupAuthoringResult result =
                    UINavigationPopupAuthoringService.Execute(
                        new UINavigationPopupAuthoringRequest(
                            catalog,
                            popupName,
                            prefabFolder,
                            address,
                            _groups[groupIndex],
                            _screenTypes[screenTypeIndex],
                            addFadeTransition,
                            loadPolicy,
                            preloadMode));

                Selection.activeObject = result.Prefab;
                EditorGUIUtility.PingObject(result.Prefab);
                EditorUtility.DisplayDialog(
                    "Create UI Popup",
                    $"Created '{result.Prefab.name}' with stable ID " +
                    $"'{result.PopupId}'.",
                    "OK");
                Close();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(
                    "Create UI Popup",
                    exception.Message,
                    "OK");
            }
        }

        private void RefreshOptions()
        {
            RefreshGroups();
            RefreshScreenTypes();
            Repaint();
        }

        private void RefreshGroups()
        {
            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            List<AddressableAssetGroup> groups =
                new List<AddressableAssetGroup>();

            if (settings != null)
            {
                IReadOnlyList<AddressableAssetGroup> configured =
                    settings.groups;

                if (settings.DefaultGroup != null)
                {
                    groups.Add(settings.DefaultGroup);
                }

                for (int index = 0; index < configured.Count; index++)
                {
                    AddressableAssetGroup group = configured[index];

                    if (group != null && !groups.Contains(group))
                    {
                        groups.Add(group);
                    }
                }
            }

            _groups = groups.ToArray();
            _groupNames = new string[_groups.Length];

            for (int index = 0; index < _groups.Length; index++)
            {
                _groupNames[index] = _groups[index].Name;
            }
        }

        private void RefreshScreenTypes()
        {
            List<Type> derivedTypes = new List<Type>();

            foreach (Type type in
                     TypeCache.GetTypesDerivedFrom<UnityUINavigationScreen>())
            {
                if (!type.IsAbstract &&
                    !type.ContainsGenericParameters &&
                    typeof(MonoBehaviour).IsAssignableFrom(type))
                {
                    derivedTypes.Add(type);
                }
            }

            derivedTypes.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));
            derivedTypes.Insert(0, typeof(UnityUINavigationScreen));
            _screenTypes = derivedTypes.ToArray();
            _screenTypeNames = new string[_screenTypes.Length];

            for (int index = 0; index < _screenTypes.Length; index++)
            {
                _screenTypeNames[index] = _screenTypes[index].FullName;
            }
        }

        private static string BuildDefaultAddress(string name)
        {
            return "UI/Popups/" + (name ?? string.Empty).Trim();
        }
    }
}
