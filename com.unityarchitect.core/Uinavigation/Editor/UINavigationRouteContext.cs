using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [InitializeOnLoad]
    internal sealed class UINavigationRouteContext
    {
        private static readonly GUIContent ContextLabel = new GUIContent(
            "Installer Context",
            "Editor-only context. Select the loaded scene installer " +
            "that supplies navigation to this consumer.");
        private static int _revision;
        private readonly Dictionary<string, int> _popupCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<Type, UINavigationCatalogEditorUtility.PopupOption[]> _typedPopups =
            new Dictionary<Type, UINavigationCatalogEditorUtility.PopupOption[]>();
        private int _cachedRevision = -1;
        private UnityUINavigationInstaller _installer;
        private UINavigationRouteEditorUtility.ScreenOption[] _screens =
            Array.Empty<UINavigationRouteEditorUtility.ScreenOption>();
        private UINavigationCatalogEditorUtility.PopupOption[] _popups =
            Array.Empty<UINavigationCatalogEditorUtility.PopupOption>();

        static UINavigationRouteContext()
        {
            EditorApplication.projectChanged += Invalidate;
            EditorApplication.hierarchyChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            Undo.postprocessModifications += OnModified;
        }

        /// <summary>
        /// True for consumers that pick from every UI navigation catalog in the project (popup routes, which live in
        /// catalog assets) instead of the catalogs of a loaded scene installer; no installer needs to be chosen.
        /// </summary>
        internal bool UsesProjectCatalogs { get; set; }

        internal UnityUINavigationInstaller Installer
        {
            get => _installer;
            set
            {
                if (_installer == value)
                {
                    return;
                }

                _installer = value;
                _cachedRevision = -1;
            }
        }

        internal bool IsReady => UsesProjectCatalogs || IsInstallerReady;

        private bool IsInstallerReady => _installer != null &&
            !EditorUtility.IsPersistent(_installer) &&
            _installer.gameObject.scene.IsValid() &&
            _installer.gameObject.scene.isLoaded;

        internal void Draw(ref Rect position)
        {
            if (UsesProjectCatalogs)
            {
                return;
            }

            float height = EditorGUIUtility.singleLineHeight;
            using (EditorUiProperty.AuthoringBusyScope())
            {
                Installer = (UnityUINavigationInstaller)EditorGUI.ObjectField(
                    new Rect(position.x, position.y, position.width, height),
                    ContextLabel,
                    Installer, typeof(UnityUINavigationInstaller), true);
            }

            float offset = height + EditorGUIUtility.standardVerticalSpacing;
            position.y += offset;
            position.height -= offset;
        }

        internal UINavigationRouteEditorUtility.ScreenOption[] GetScreens(
            bool refresh = false)
        {
            Refresh(refresh);
            return _screens;
        }

        internal UINavigationCatalogEditorUtility.PopupOption[] GetPopups(
            Type requiredType, bool refresh = false)
        {
            Refresh(refresh);
            if (requiredType == null || requiredType == typeof(UnityUINavigationPopup))
            {
                return _popups;
            }

            if (!_typedPopups.TryGetValue(requiredType, out var options))
            {
                options = Array.FindAll(_popups, option => option.Target != null &&
                    requiredType.IsAssignableFrom(option.Target.GetType()));
                _typedPopups.Add(requiredType, options);
            }

            return options;
        }

        internal int CountPopupMatches(string route)
        {
            return route != null && _popupCounts.TryGetValue(route, out int count)
                ? count
                : 0;
        }

        internal Func<bool> CaptureGuard()
        {
            UnityUINavigationInstaller installer = Installer;
            List<UnityEngine.Object> sources = new List<UnityEngine.Object>();
            if (installer != null)
            {
                sources.Add(installer);
            }

            foreach (UINavigationCatalog catalog in GetCatalogs())
            {
                if (catalog != null && !sources.Contains(catalog))
                {
                    sources.Add(catalog);
                }
            }

            foreach (UINavigationRouteEditorUtility.ScreenOption screen in _screens)
            {
                if (screen.Target != null && !sources.Contains(screen.Target))
                {
                    sources.Add(screen.Target);
                }
            }

            EditorUiSelectionSnapshot snapshot =
                new EditorUiSelectionSnapshot(sources.ToArray());
            return () => IsReady && Installer == installer && snapshot.IsCurrent();
        }

        private UINavigationCatalog[] GetCatalogs()
        {
            if (UsesProjectCatalogs)
            {
                string[] guids = AssetDatabase.FindAssets("t:" + nameof(UINavigationCatalog));
                var found = new List<UINavigationCatalog>(guids.Length);
                foreach (string guid in guids)
                {
                    var catalog = AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                    if (catalog != null)
                    {
                        found.Add(catalog);
                    }
                }

                return found.ToArray();
            }

            if (!IsReady)
            {
                return Array.Empty<UINavigationCatalog>();
            }

            using (SerializedObject owner = new SerializedObject(Installer))
            {
                SerializedProperty catalogs = owner.FindProperty("catalogs");
                UINavigationCatalog[] result = new UINavigationCatalog[catalogs.arraySize];
                for (int index = 0; index < result.Length; index++)
                {
                    result[index] = catalogs.GetArrayElementAtIndex(index)
                        .objectReferenceValue as UINavigationCatalog;
                }

                return result;
            }
        }

        private void Refresh(bool force)
        {
            if (!IsReady)
            {
                _cachedRevision = -1;
                _popupCounts.Clear();
                _typedPopups.Clear();
                _screens = Array.Empty<UINavigationRouteEditorUtility.ScreenOption>();
                _popups = Array.Empty<UINavigationCatalogEditorUtility.PopupOption>();
                return;
            }

            if (!force && _cachedRevision == _revision)
            {
                return;
            }

            _screens = Array.Empty<UINavigationRouteEditorUtility.ScreenOption>();
            if (IsInstallerReady)
            {
                UINavigationRouteEditorUtility.RefreshRegisteredScreenOptions();
                using (SerializedObject owner = new SerializedObject(Installer))
                {
                    _screens = UINavigationRouteEditorUtility.GetAssignedScreenOptions(
                        owner.FindProperty("targets"));
                }
            }

            UINavigationCatalog[] catalogs = GetCatalogs();
            _popups = UINavigationCatalogEditorUtility.GetCatalogPopupOptions(catalogs);
            _typedPopups.Clear();
            _popupCounts.Clear();
            foreach (UINavigationCatalog catalog in catalogs)
            {
                if (catalog == null)
                {
                    continue;
                }

                foreach (UINavigationCatalogEntry entry in catalog.Entries)
                {
                    if (entry == null || string.IsNullOrEmpty(entry.Route))
                    {
                        continue;
                    }

                    _popupCounts.TryGetValue(entry.Route, out int count);
                    _popupCounts[entry.Route] = count + 1;
                }
            }
            _cachedRevision = _revision;
        }

        private static void Invalidate() => _revision++;

        private static UndoPropertyModification[] OnModified(
            UndoPropertyModification[] modifications)
        {
            Invalidate();
            return modifications;
        }
    }
}
