using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static class UINavigationRouteEditorUtility
    {
        private static ScreenOption[] _registeredScreenOptions;
        private static UnityUINavigationScreen[] _loadedScreens;
        private static bool _refreshScheduled;

        static UINavigationRouteEditorUtility()
        {
            EditorApplication.hierarchyChanged += InvalidateSceneCache;
            EditorApplication.projectChanged += InvalidateSceneCache;
            EditorApplication.playModeStateChanged +=
                HandlePlayModeStateChanged;
            Undo.undoRedoPerformed += InvalidateSceneCache;
            Undo.postprocessModifications += HandlePostprocessModifications;
            ScheduleSceneCacheRefresh();
        }

        public static ScreenOption[] GetRegisteredScreenOptions()
        {
            if (_registeredScreenOptions == null)
            {
                ScheduleSceneCacheRefresh();
                return Array.Empty<ScreenOption>();
            }

            return _registeredScreenOptions;
        }

        internal static bool TryGetCachedRegisteredScreenOptions(
            out ScreenOption[] options)
        {
            options = _registeredScreenOptions ?? Array.Empty<ScreenOption>();
            if (_registeredScreenOptions != null)
            {
                return true;
            }

            ScheduleSceneCacheRefresh();
            return false;
        }

        internal static ScreenOption[] RefreshRegisteredScreenOptions()
        {
            RefreshSceneCache();
            return _registeredScreenOptions;
        }

        private static ScreenOption[] BuildRegisteredScreenOptions()
        {
            UnityUINavigationInstaller[] installers =
                Resources.FindObjectsOfTypeAll<UnityUINavigationInstaller>();
            List<ScreenOption> options = new List<ScreenOption>();

            for (int index = 0; index < installers.Length; index++)
            {
                UnityUINavigationInstaller installer = installers[index];

                if (installer == null ||
                    EditorUtility.IsPersistent(installer) ||
                    !installer.gameObject.scene.IsValid() ||
                    !installer.gameObject.scene.isLoaded)
                {
                    continue;
                }

                using (SerializedObject serializedInstaller =
                       new SerializedObject(installer))
                {
                    SerializedProperty targets =
                        serializedInstaller.FindProperty("targets");
                    AddInstallerScreenOptions(options, targets, installer);
                }
            }

            return Sort(options);
        }

        public static ScreenOption[] GetAssignedScreenOptions(
            SerializedProperty targets)
        {
            if (targets == null || !targets.isArray)
            {
                return Array.Empty<ScreenOption>();
            }

            List<ScreenOption> options = new List<ScreenOption>();
            AddInstallerScreenOptions(
                options,
                targets,
                targets.serializedObject.targetObject as
                    UnityUINavigationInstaller);
            return Sort(options);
        }

        public static bool IsRegistered(UnityUINavigationScreen target)
        {
            if (target == null)
            {
                return false;
            }

            ScreenOption[] options = GetRegisteredScreenOptions();

            for (int index = 0; index < options.Length; index++)
            {
                if (options[index].Target == target)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool TryGetLoadedScreenRouteOwner(
            string route,
            UnityUINavigationScreen ignoredTarget,
            out string owner)
        {
            UnityUINavigationScreen[] targets = GetLoadedScreens();

            for (int index = 0; index < targets.Length; index++)
            {
                UnityUINavigationScreen target = targets[index];

                if (target == null || target == ignoredTarget ||
                    EditorUtility.IsPersistent(target) ||
                    !target.gameObject.scene.IsValid() ||
                    !target.gameObject.scene.isLoaded ||
                    !string.Equals(
                        target.Route,
                        route,
                        StringComparison.Ordinal))
                {
                    continue;
                }

                owner = $"{target.gameObject.scene.name}/{target.name}";
                return true;
            }

            owner = null;
            return false;
        }

        internal static void InvalidateSceneCache()
        {
            _registeredScreenOptions = null;
            _loadedScreens = null;
            ScheduleSceneCacheRefresh();
        }

        private static UnityUINavigationScreen[] GetLoadedScreens()
        {
            if (_loadedScreens == null)
            {
                ScheduleSceneCacheRefresh();
                return Array.Empty<UnityUINavigationScreen>();
            }

            return _loadedScreens;
        }

        private static void ScheduleSceneCacheRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RefreshSceneCache;
        }

        private static void RefreshSceneCache()
        {
            EditorApplication.delayCall -= RefreshSceneCache;
            _refreshScheduled = false;
            _loadedScreens =
                Resources.FindObjectsOfTypeAll<UnityUINavigationScreen>();
            _registeredScreenOptions = BuildRegisteredScreenOptions();
        }

        private static void HandlePlayModeStateChanged(
            PlayModeStateChange state) => InvalidateSceneCache();

        private static UndoPropertyModification[]
            HandlePostprocessModifications(
                UndoPropertyModification[] modifications)
        {
            for (int index = 0; index < modifications.Length; index++)
            {
                UnityEngine.Object target =
                    modifications[index].currentValue.target;
                if (target is UnityUINavigationScreen ||
                    target is UnityUINavigationInstaller)
                {
                    InvalidateSceneCache();
                    break;
                }
            }

            return modifications;
        }

        public static string BuildDefaultScreenRoute(string targetName)
        {
            return "screens/" + BuildSlug(targetName, "screen");
        }

        public static string BuildSlug(
            string value,
            string fallback)
        {
            string name = (value ?? string.Empty).Trim();
            StringBuilder result = new StringBuilder(name.Length);
            bool pendingSeparator = false;

            for (int index = 0; index < name.Length; index++)
            {
                char character = name[index];

                if (!char.IsLetterOrDigit(character))
                {
                    pendingSeparator = result.Length > 0;
                    continue;
                }

                bool startsWord = char.IsUpper(character) &&
                                  index > 0 &&
                                  char.IsLower(name[index - 1]);

                if ((pendingSeparator || startsWord) &&
                    result.Length > 0 &&
                    result[result.Length - 1] != '-')
                {
                    result.Append('-');
                }

                result.Append(char.ToLowerInvariant(character));
                pendingSeparator = false;
            }

            return result.Length > 0 ? result.ToString() : fallback;
        }

        public static int FindRouteIndex(
            ScreenOption[] options,
            string route)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Route,
                        route,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        public static int CountRouteMatches(
            ScreenOption[] options,
            string route)
        {
            int matches = 0;
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Route,
                        route,
                        StringComparison.Ordinal))
                {
                    matches++;
                }
            }

            return matches;
        }

        internal static UINavigationRoutePicker.Option[] GetInitialRouteOptions(ScreenOption[] screens)
        {
            var options = new UINavigationRoutePicker.Option[screens.Length];
            for (int index = 0; index < screens.Length; index++)
            {
                ScreenOption screen = screens[index];
                options[index] = new UINavigationRoutePicker.Option(
                    screen.Route, screen.Label, screen.Label, CountRouteMatches(screens, screen.Route));
            }
            return options;
        }

        public static GUIContent[] BuildLabels(
            ScreenOption[] options,
            string currentRoute,
            bool includeMissing)
        {
            int extra = includeMissing ? 2 : 1;
            GUIContent[] labels = new GUIContent[options.Length + extra];
            labels[0] = new GUIContent("<None>");

            for (int index = 0; index < options.Length; index++)
            {
                labels[index + 1] = new GUIContent(options[index].Label);
            }

            if (includeMissing)
            {
                labels[labels.Length - 1] =
                    new GUIContent($"<Missing: {currentRoute}>");
            }

            return labels;
        }

        private static void AddInstallerScreenOptions(
            List<ScreenOption> options,
            SerializedProperty targets,
            UnityUINavigationInstaller installer)
        {
            HashSet<UnityUINavigationScreen> uniqueTargets =
                new HashSet<UnityUINavigationScreen>();

            AddAssignedScreenOptions(
                options,
                uniqueTargets,
                targets,
                installer);

            if (installer == null)
            {
                return;
            }

            UnitySceneRoot sceneRoot =
                installer.GetComponentInParent<UnitySceneRoot>(true);
            if (sceneRoot == null)
            {
                return;
            }

            UnityUINavigationScreen[] loadedScreens = GetLoadedScreens();

            for (int index = 0;
                 index < loadedScreens.Length;
                 index++)
            {
                UnityUINavigationScreen target = loadedScreens[index];

                if (target == null ||
                    EditorUtility.IsPersistent(target) ||
                    !target.gameObject.scene.IsValid() ||
                    !target.gameObject.scene.isLoaded ||
                    string.IsNullOrWhiteSpace(target.Route) ||
                    !ReferenceEquals(
                        target.GetComponentInParent<UnitySceneRoot>(true),
                        sceneRoot) ||
                    !uniqueTargets.Add(target))
                {
                    continue;
                }

                options.Add(
                    new ScreenOption(
                        target.Route,
                        target.Route,
                        $"{target.gameObject.scene.name}  ·  " +
                        installer.name,
                        target,
                        installer));
            }
        }

        private static void AddAssignedScreenOptions(
            List<ScreenOption> options,
            HashSet<UnityUINavigationScreen> uniqueTargets,
            SerializedProperty targets,
            UnityUINavigationInstaller installer)
        {
            if (targets == null || !targets.isArray)
            {
                return;
            }

            for (int index = 0; index < targets.arraySize; index++)
            {
                UnityUINavigationScreen target = targets
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue as UnityUINavigationScreen;

                if (target == null ||
                    string.IsNullOrWhiteSpace(target.Route) ||
                    !uniqueTargets.Add(target))
                {
                    continue;
                }

                options.Add(
                    new ScreenOption(
                        target.Route,
                        target.Route,
                        $"{target.gameObject.scene.name}  ·  " +
                        (installer == null ? "Unassigned" : installer.name),
                        target,
                        installer));
            }
        }

        private static ScreenOption[] Sort(List<ScreenOption> options)
        {
            options.Sort(
                (left, right) => string.Compare(
                    left.Label,
                    right.Label,
                    StringComparison.OrdinalIgnoreCase));
            return options.ToArray();
        }

        internal readonly struct ScreenOption
        {
            public string Route { get; }
            public string Label { get; }
            public string Detail { get; }
            public UnityUINavigationScreen Target { get; }
            public UnityUINavigationInstaller Installer { get; }

            public ScreenOption(
                string route,
                string label,
                string detail,
                UnityUINavigationScreen target,
                UnityUINavigationInstaller installer)
            {
                Route = route;
                Label = label;
                Detail = detail;
                Target = target;
                Installer = installer;
            }
        }
    }
}
