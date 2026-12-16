using System;
using System.Collections.Generic;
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
        private const string DefaultFolder = "Assets/Game/UI/Popups";

        [SerializeField]
        private UINavigationCatalog catalog;

        [SerializeField]
        private string popupName = "NewPopup";

        [SerializeField]
        private string popupRoute = "new-popup";

        [SerializeField]
        private UINavigationPopupAuthoringMode architecture =
            UINavigationPopupAuthoringMode.NavigationOnly;

        [SerializeField]
        private string scriptClassName = "NewPopupTarget";

        [SerializeField]
        private string scriptNamespace = "Popups";

        [SerializeField]
        private string scriptPath =
            DefaultFolder + "/NewPopup/Scripts/NewPopupTarget.cs";

        [SerializeField]
        private string codePrefix = "NewPopup";

        [SerializeField]
        private string scriptsFolder =
            DefaultFolder + "/NewPopup/Scripts";

        [SerializeField]
        private string prefabPath =
            DefaultFolder + "/NewPopup/NewPopup.prefab";

        [SerializeField]
        private string address = "UI/Popups/NewPopup";

        [SerializeField]
        private int groupIndex;

        [SerializeField]
        private string transitionTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation." +
            "UnityUIPopupNavigationTransition";

        [SerializeField]
        private UINavigationLoadPolicy loadPolicy =
            UINavigationLoadPolicy.KeepAlive;

        [SerializeField]
        private UINavigationPreloadMode preloadMode =
            UINavigationPreloadMode.None;

        private AddressableAssetGroup[] _groups =
            Array.Empty<AddressableAssetGroup>();
        private string[] _groupNames = Array.Empty<string>();
        private Type[] _transitionTypes = Array.Empty<Type>();
        private string[] _transitionTypeNames = Array.Empty<string>();
        private int _transitionTypeIndex;
        private bool _mvpAvailable;
        private Vector2 _scrollPosition;

        public static void Open(UINavigationCatalog targetCatalog)
        {
            UINavigationPopupAuthoringWindow window =
                GetWindow<UINavigationPopupAuthoringWindow>(true);
            window.titleContent = new GUIContent("Create UI Popup");
            window.minSize = EditorUiMetrics.DefaultManagerMinSize;
            window.catalog = targetCatalog;
            window.RefreshOptions();
            window.Show();
        }

        private void OnEnable()
        {
            minSize = EditorUiMetrics.DefaultManagerMinSize;
            RefreshOptions();
        }

        private void OnGUI()
        {
            using (EditorUiPage.Page())
            {
                DrawWindow();
            }
        }

        private void DrawWindow()
        {
            EditorUiLayout.DrawPageHeader("Create UI Popup", GetArchitectureHelp());

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition);
            DrawDefinition();
            DrawGeneratedCode();
            DrawPrefabAndNavigation();
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            DrawCreateButton();
        }

        private void DrawDefinition()
        {
            using (EditorUiPage.Card("Popup Definition"))
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.ObjectField("Catalog", catalog, typeof(UINavigationCatalog), false);
                    EditorGUILayout.LabelField("Layer", "Popup");
                }

                architecture = (UINavigationPopupAuthoringMode)EditorGUILayout.Popup(
                    "Architecture",
                    (int)architecture,
                    new[] { "Navigation Only", "MVP", "Custom Target" });
                DrawPopupIdentity();
            }
        }

        private void DrawGeneratedCode()
        {
            if (architecture == UINavigationPopupAuthoringMode.Mvp)
            {
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorUiLayout.DrawSectionHeader("Generated MVP Code");

                if (!_mvpAvailable)
                {
                    EditorGUILayout.HelpBox(
                        "MVP mode requires com.unityarchitect.mvp. Import that package into this project, " +
                        "then reopen this window.",
                        MessageType.Error);
                }

                codePrefix = EditorGUILayout.TextField("Code Prefix", codePrefix);
                scriptNamespace = EditorGUILayout.TextField("Script Namespace", scriptNamespace);
                DrawScriptsFolder();
            }
            else if (architecture == UINavigationPopupAuthoringMode.CustomTarget)
            {
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorUiLayout.DrawSectionHeader("Generated Target Code");

                scriptClassName = EditorGUILayout.TextField("Target Class Name", scriptClassName);
                scriptNamespace = EditorGUILayout.TextField("Script Namespace", scriptNamespace);
                DrawScriptPath();
            }
        }

        private void DrawPrefabAndNavigation()
        {
            using (EditorUiPage.Card("Prefab and Navigation"))
            {
                DrawPrefabPath();
                address = EditorGUILayout.TextField("Address", address);
                DrawGroup();
                DrawTransitionType();
                loadPolicy = (UINavigationLoadPolicy)EditorGUILayout.EnumPopup("Load Policy", loadPolicy);
                preloadMode = (UINavigationPreloadMode)EditorGUILayout.EnumPopup("Preload Mode", preloadMode);
            }
        }

        private bool CanCreate =>
            !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling &&
            catalog != null &&
            (architecture != UINavigationPopupAuthoringMode.Mvp || _mvpAvailable) &&
            _groups.Length > 0 &&
            _transitionTypes.Length > 0;

        private void DrawCreateButton()
        {
            using (new EditorGUI.DisabledScope(!CanCreate))
            {
                if (EditorUiLayout.PrimaryButton("Create Popup"))
                {
                    CreatePopup();
                }
            }
        }

        private void CreatePopup()
        {
            try
            {
                UINavigationPopupAuthoringCoordinator.Begin(
                    new UINavigationPopupAuthoringDraft(
                        architecture,
                        catalog,
                        popupName,
                        popupRoute,
                        scriptClassName,
                        scriptNamespace,
                        scriptPath,
                        codePrefix,
                        scriptsFolder,
                        prefabPath,
                        address,
                        _groups[groupIndex],
                        _transitionTypes[_transitionTypeIndex],
                        loadPolicy,
                        preloadMode));

                if (architecture !=
                    UINavigationPopupAuthoringMode.NavigationOnly)
                {
                    string generatedLocation = architecture ==
                        UINavigationPopupAuthoringMode.Mvp
                            ? scriptsFolder
                            : scriptPath;
                    EditorUtility.DisplayDialog(
                        "Create UI Popup",
                        $"Created popup scripts at " +
                        $"'{generatedLocation}'. Popup creation will " +
                        "continue automatically after Unity compiles them.",
                        "OK");
                }

                Close();
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Create UI Popup", exception.Message, "OK");
            }
        }

        private void RefreshOptions()
        {
            popupRoute =
                UINavigationCatalogEditorUtility.BuildDefaultPopupRoute(popupName);
            RefreshGroups();
            RefreshTransitionTypes();
            _mvpAvailable = IsMvpAvailable();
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

        private void RefreshTransitionTypes()
        {
            List<Type> derivedTypes = new List<Type>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         UnityUINavigationTransition>())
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
            derivedTypes.Insert(0, null);
            _transitionTypes = derivedTypes.ToArray();
            _transitionTypeNames = new string[_transitionTypes.Length];
            _transitionTypeNames[0] = "None (Immediate)";
            _transitionTypeIndex = 0;

            for (int index = 1; index < _transitionTypes.Length; index++)
            {
                Type type = _transitionTypes[index];
                _transitionTypeNames[index] = type.FullName;

                if (string.Equals(transitionTypeName, type.FullName, StringComparison.Ordinal))
                {
                    _transitionTypeIndex = index;
                }
            }
        }

        private string GetArchitectureHelp()
        {
            switch (architecture)
            {
                case UINavigationPopupAuthoringMode.Mvp:
                    return "Generates View, Presenter, and PresenterBinder " +
                           "scripts. After compilation the tool creates a " +
                           "navigation/lifecycle shell, View/VisualRoot, " +
                           "MvpScope/Presenter composition, Addressable " +
                           "entry, and catalog route.";
                case UINavigationPopupAuthoringMode.CustomTarget:
                    return "Generates a custom UnityUINavigationPopup target " +
                           "script. After compilation the tool resumes and " +
                           "creates the Addressable prefab and catalog route.";
                default:
                    return "Creates an Addressable popup with the built-in " +
                           "UnityUINavigationPopup target and catalog route " +
                           "without generating a script.";
            }
        }

        private static bool IsMvpAvailable()
        {
            return Type.GetType(
                       "UnityArchitect.Platforms.Unity.MVP.IPresenterView, " +
                       "UnityArchitect.Platforms.Unity.MVP",
                       false) != null &&
                   Type.GetType(
                       "UnityArchitect.Platforms.Unity.MVP.PresenterBinder, " +
                       "UnityArchitect.Platforms.Unity.MVP",
                       false) != null &&
                   Type.GetType(
                       "UnityArchitect.Platforms.Unity.MVP.ViewRoot, " +
                       "UnityArchitect.Platforms.Unity.MVP",
                       false) != null;
        }
    }
}
