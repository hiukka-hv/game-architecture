using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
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
        private string popupRoute = "new-popup";

        [SerializeField]
        private UINavigationPopupAuthoringMode architecture =
            UINavigationPopupAuthoringMode.NavigationOnly;

        [SerializeField]
        private string scriptClassName = "NewPopupTarget";

        [SerializeField]
        private string scriptNamespace = "Game.UI.Popups";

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
            "UnityUIFadeNavigationTransition";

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
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);
            EditorUiLayout.DrawPageHeader(
                "Create UI Popup",
                GetArchitectureHelp());

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            _scrollPosition =
                EditorGUILayout.BeginScrollView(_scrollPosition);
            EditorUiLayout.DrawSectionHeader("Popup Definition");

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Catalog",
                    catalog,
                    typeof(UINavigationCatalog),
                    false);
                EditorGUILayout.LabelField("Layer", "Popup");
            }

            architecture = (UINavigationPopupAuthoringMode)
                EditorGUILayout.Popup(
                    "Architecture",
                    (int)architecture,
                    new[]
                    {
                        "Navigation Only",
                        "MVP",
                        "Custom Target"
                    });
            DrawPopupIdentity();

            if (architecture == UINavigationPopupAuthoringMode.Mvp)
            {
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorUiLayout.DrawSectionHeader("Generated MVP Code");

                if (!_mvpAvailable)
                {
                    EditorGUILayout.HelpBox(
                        "MVP mode requires com.unityarchitect.mvp. Import " +
                        "that package into this project, then reopen this " +
                        "window.",
                        MessageType.Error);
                }

                codePrefix = EditorGUILayout.TextField(
                    "Code Prefix",
                    codePrefix);
                scriptNamespace = EditorGUILayout.TextField(
                    "Script Namespace",
                    scriptNamespace);
                DrawScriptsFolder();
            }
            else if (architecture ==
                     UINavigationPopupAuthoringMode.CustomTarget)
            {
                EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
                EditorUiLayout.DrawSectionHeader("Generated Target Code");

                scriptClassName = EditorGUILayout.TextField(
                    "Target Class Name",
                    scriptClassName);
                scriptNamespace = EditorGUILayout.TextField(
                    "Script Namespace",
                    scriptNamespace);
                DrawScriptPath();
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorUiLayout.DrawSectionHeader("Prefab and Navigation");
            DrawPrefabPath();
            address = EditorGUILayout.TextField("Address", address);
            DrawGroup();
            DrawTransitionType();
            loadPolicy = (UINavigationLoadPolicy)EditorGUILayout.EnumPopup(
                "Load Policy",
                loadPolicy);
            preloadMode = (UINavigationPreloadMode)EditorGUILayout.EnumPopup(
                "Preload Mode",
                preloadMode);

            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       EditorApplication.isCompiling ||
                       catalog == null ||
                       (architecture == UINavigationPopupAuthoringMode.Mvp &&
                        !_mvpAvailable) ||
                       _groups.Length == 0 ||
                       _transitionTypes.Length == 0))
            {
                if (EditorUiLayout.PrimaryButton("Create Popup"))
                {
                    CreatePopup();
                }
            }
        }

        private void DrawPopupIdentity()
        {
            string previousName = popupName;
            string previousClass = BuildDefaultClassName(previousName);
            string previousPrefix = BuildDefaultCodePrefix(previousName);
            string previousScriptsFolder =
                BuildDefaultScriptsFolder(previousName);
            popupName = EditorGUILayout.TextField("Popup Name", popupName);

            if (!string.Equals(
                    previousName,
                    popupName,
                    StringComparison.Ordinal))
            {
                popupRoute =
                    UINavigationCatalogEditorUtility.BuildDefaultPopupRoute(
                        popupName);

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
                        BuildDefaultScriptPath(
                            previousName,
                            previousClass),
                        StringComparison.Ordinal))
                {
                    scriptPath = BuildDefaultScriptPath(
                        popupName,
                        scriptClassName);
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
                    EditorGUILayout.TextField(
                        "Scripts Folder",
                        scriptsFolder);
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
                        popupName = Path.GetFileNameWithoutExtension(
                            selectedPath);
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
                                BuildDefaultScriptPath(
                                    previousName,
                                    previousClass),
                                StringComparison.Ordinal))
                        {
                            scriptPath = BuildScriptPathBesidePrefab(
                                selectedPath,
                                scriptClassName);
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
                EditorGUILayout.HelpBox(
                    "No Addressables group is available.",
                    MessageType.Error);
                return;
            }

            groupIndex = Mathf.Clamp(groupIndex, 0, _groups.Length - 1);
            groupIndex = EditorGUILayout.Popup(
                "Addressables Group",
                groupIndex,
                _groupNames);
        }

        private void DrawTransitionType()
        {
            if (_transitionTypes.Length == 0)
            {
                EditorGUILayout.HelpBox(
                    "No transition option is available.",
                    MessageType.Error);
                return;
            }

            _transitionTypeIndex = Mathf.Clamp(
                _transitionTypeIndex,
                0,
                _transitionTypes.Length - 1);
            _transitionTypeIndex = EditorGUILayout.Popup(
                "Transition",
                _transitionTypeIndex,
                _transitionTypeNames);
            transitionTypeName = _transitionTypes[_transitionTypeIndex]
                ?.FullName ?? string.Empty;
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
                EditorUtility.DisplayDialog(
                    "Create UI Popup",
                    exception.Message,
                    "OK");
            }
        }

        private void RefreshOptions()
        {
            popupRoute =
                UINavigationCatalogEditorUtility.BuildDefaultPopupRoute(
                    popupName);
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

                if (string.Equals(
                        transitionTypeName,
                        type.FullName,
                        StringComparison.Ordinal))
                {
                    _transitionTypeIndex = index;
                }
            }
        }

        private static string BuildDefaultClassName(string name)
        {
            string value = BuildDefaultCodePrefix(name);

            if (!value.EndsWith("Target", StringComparison.Ordinal))
            {
                value += "Target";
            }

            return value;
        }

        private static string BuildDefaultCodePrefix(string name)
        {
            string value = (name ?? string.Empty).Trim();
            StringBuilder result = new StringBuilder(value.Length + 6);
            bool capitalize = true;

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];

                if (!char.IsLetterOrDigit(character))
                {
                    capitalize = true;
                    continue;
                }

                result.Append(
                    capitalize
                        ? char.ToUpperInvariant(character)
                        : character);
                capitalize = false;
            }

            if (result.Length == 0 || !char.IsLetter(result[0]))
            {
                result.Insert(0, "Popup");
            }

            return result.ToString();
        }

        private static string BuildDefaultAddress(string name)
        {
            return "UI/Popups/" + (name ?? string.Empty).Trim();
        }

        private static string BuildDefaultPrefabPath(string name)
        {
            string requiredName = (name ?? string.Empty).Trim();
            return DefaultFolder + "/" + requiredName + "/" +
                   requiredName + ".prefab";
        }

        private static string BuildDefaultScriptsFolder(string popupName)
        {
            return DefaultFolder + "/" +
                   (popupName ?? string.Empty).Trim() + "/Scripts";
        }

        private static string BuildDefaultScriptPath(
            string popupName,
            string className)
        {
            return BuildDefaultScriptsFolder(popupName) + "/" +
                   (className ?? string.Empty).Trim() + ".cs";
        }

        private static string BuildScriptsFolderBesidePrefab(
            string selectedPrefabPath)
        {
            return GetInitialFolder(selectedPrefabPath) + "/Scripts";
        }

        private static string BuildScriptPathBesidePrefab(
            string selectedPrefabPath,
            string className)
        {
            return BuildScriptsFolderBesidePrefab(selectedPrefabPath) + "/" +
                   (className ?? string.Empty).Trim() + ".cs";
        }

        private static string GetInitialFolder(string path)
        {
            string normalized = (path ?? string.Empty).Replace('\\', '/');
            int separator = normalized.LastIndexOf('/');

            return separator > 0
                ? normalized.Substring(0, separator)
                : DefaultFolder;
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

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                ?.FullName ?? throw new InvalidOperationException(
                    "Unity project root is unavailable.");
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
        }

        private static string ToAssetsFolder(string absolutePath)
        {
            string selected = Path.GetFullPath(absolutePath)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);
            string assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);

            if (string.Equals(
                    selected,
                    assetsRoot,
                    StringComparison.OrdinalIgnoreCase))
            {
                return "Assets";
            }

            string prefix = assetsRoot + Path.DirectorySeparatorChar;

            if (!selected.StartsWith(
                    prefix,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Scripts Folder must be inside the project's Assets " +
                    "folder.");
            }

            return "Assets/" + selected
                .Substring(prefix.Length)
                .Replace('\\', '/');
        }
    }
}
