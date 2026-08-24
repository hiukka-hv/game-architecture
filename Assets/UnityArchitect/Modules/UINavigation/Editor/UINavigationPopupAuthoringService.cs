using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal enum UINavigationPopupAuthoringMode
    {
        NavigationOnly = 0,
        Mvp = 1,
        CustomTarget = 2
    }

    internal sealed class UINavigationPopupAuthoringRequest
    {
        public UINavigationPopupAuthoringMode Mode { get; }
        public UINavigationCatalog Catalog { get; }
        public string PopupName { get; }
        public string Route { get; }
        public string PrefabPath { get; }
        public string Address { get; }
        public AddressableAssetGroup Group { get; }
        public Type PopupType { get; }
        public Type ViewType { get; }
        public Type BinderType { get; }
        public Type TransitionType { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupAuthoringRequest(
            UINavigationPopupAuthoringMode mode,
            UINavigationCatalog catalog,
            string popupName,
            string route,
            string prefabPath,
            string address,
            AddressableAssetGroup group,
            Type popupType,
            Type viewType,
            Type binderType,
            Type transitionType,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Mode = mode;
            Catalog = catalog;
            PopupName = popupName;
            Route = route;
            PrefabPath = prefabPath;
            Address = address;
            Group = group;
            PopupType = popupType;
            ViewType = viewType;
            BinderType = binderType;
            TransitionType = transitionType;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }

    internal readonly struct UINavigationPopupAuthoringResult
    {
        public GameObject Prefab { get; }
        public string Route { get; }

        public UINavigationPopupAuthoringResult(
            GameObject prefab,
            string route)
        {
            Prefab = prefab;
            Route = route;
        }
    }

    internal static class UINavigationPopupAuthoringService
    {
        private const string PresenterViewTypeName =
            "UnityArchitect.Platforms.Unity.MVP.IPresenterView, " +
            "UnityArchitect.Platforms.Unity.MVP";
        private const string PresenterBinderTypeName =
            "UnityArchitect.Platforms.Unity.MVP.PresenterBinder, " +
            "UnityArchitect.Platforms.Unity.MVP";
        private const string ViewRootTypeName =
            "UnityArchitect.Platforms.Unity.MVP.ViewRoot, " +
            "UnityArchitect.Platforms.Unity.MVP";
        private const string MvpUiScopeParticipantTypeName =
            "UnityArchitect.Platforms.Unity.Presentation.MVP." +
            "UnityMvpUiScopeParticipant, " +
            "UnityArchitect.Platforms.Unity.Presentation.MVP";

        public static UINavigationPopupAuthoringResult Execute(
            UINavigationPopupAuthoringRequest request)
        {
            Validate(request);

            string prefabPath = NormalizePrefabPath(
                request.PrefabPath,
                request.PopupName);
            string folder = GetPrefabFolder(prefabPath);
            List<string> createdFolders = new List<string>();
            string route = null;
            GameObject transientRoot = null;

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Create UI Popup");

            try
            {
                EnsureFolder(folder, createdFolders);
                transientRoot = CreatePopupRoot(request);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(
                    transientRoot,
                    prefabPath,
                    out bool saved);

                if (!saved || prefab == null)
                {
                    throw new InvalidOperationException(
                        $"Failed to save popup prefab at '{prefabPath}'.");
                }

                UnityEngine.Object.DestroyImmediate(transientRoot);
                transientRoot = null;
                AssetDatabase.ImportAsset(
                    prefabPath,
                    ImportAssetOptions.ForceSynchronousImport);
                ValidateSavedPrefab(prefabPath, request.Mode);
                string prefabGuid = AssetDatabase.AssetPathToGUID(prefabPath);

                if (string.IsNullOrEmpty(prefabGuid))
                {
                    throw new InvalidOperationException(
                        $"Unity did not create a GUID for '{prefabPath}'.");
                }

                UINavigationPopupRegistrationResult registration =
                    UINavigationPopupRegistrationService.Execute(
                        new UINavigationPopupRegistrationRequest(
                            request.Catalog,
                            prefab,
                            request.Group,
                            request.Address,
                            request.Route,
                            request.LoadPolicy,
                            request.PreloadMode));
                route = registration.Route;

                Undo.CollapseUndoOperations(undoGroup);
                UINavigationCatalogEditorUtility.InvalidateCache();
                return new UINavigationPopupAuthoringResult(
                    AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath),
                    route);
            }
            catch
            {
                if (transientRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(transientRoot);
                }

                Undo.RevertAllDownToGroup(undoGroup);

                if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null)
                {
                    AssetDatabase.DeleteAsset(prefabPath);
                }

                DeleteCreatedFolders(createdFolders);
                AssetDatabase.SaveAssets();
                throw;
            }
        }

        internal static void Validate(UINavigationPopupAuthoringRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (!Enum.IsDefined(
                    typeof(UINavigationPopupAuthoringMode),
                    request.Mode))
            {
                throw new InvalidOperationException(
                    "Popup Architecture selection is invalid.");
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException(
                    "Popup authoring is disabled while entering or running " +
                    "Play Mode.");
            }

            if (request.Catalog == null)
            {
                throw new InvalidOperationException(
                    "A UI Navigation catalog is required.");
            }

            ValidateName(request.PopupName);
            UINavigationCatalogEditorUtility.ValidatePopupRouteAvailable(
                new SerializedObject(request.Catalog),
                request.Route);
            string prefabPath = NormalizePrefabPath(
                request.PrefabPath,
                request.PopupName);

            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(prefabPath) !=
                null)
            {
                throw new InvalidOperationException(
                    $"An asset already exists at '{prefabPath}'.");
            }

            if (string.IsNullOrWhiteSpace(request.Address))
            {
                throw new InvalidOperationException(
                    "An Addressables address is required.");
            }

            if (request.PopupType == null ||
                request.PopupType.IsAbstract ||
                request.PopupType.ContainsGenericParameters ||
                !typeof(UnityUINavigationPopup).IsAssignableFrom(
                    request.PopupType))
            {
                throw new InvalidOperationException(
                    "Popup Script must be a concrete " +
                    "UnityUINavigationPopup type.");
            }

            if (request.Mode == UINavigationPopupAuthoringMode.Mvp)
            {
                Type presenterViewType = RequireType(
                    PresenterViewTypeName,
                    "MVP IPresenterView");
                Type presenterBinderType = RequireType(
                    PresenterBinderTypeName,
                    "MVP PresenterBinder");
                _ = RequireType(ViewRootTypeName, "MVP ViewRoot");
                _ = RequireType(
                    MvpUiScopeParticipantTypeName,
                    "Presentation MVP UI participant",
                    "com.unityarchitect.presentation.mvp");

                if (request.ViewType == null ||
                    request.ViewType.IsAbstract ||
                    !typeof(MonoBehaviour).IsAssignableFrom(
                        request.ViewType) ||
                    !presenterViewType.IsAssignableFrom(request.ViewType))
                {
                    throw new InvalidOperationException(
                        "MVP View Script must be a concrete MonoBehaviour " +
                        "that implements IPresenterView.");
                }

                if (request.BinderType == null ||
                    request.BinderType.IsAbstract ||
                    !presenterBinderType.IsAssignableFrom(
                        request.BinderType))
                {
                    throw new InvalidOperationException(
                        "MVP Binder Script must be a concrete " +
                        "PresenterBinder.");
                }
            }
            else if (request.ViewType != null || request.BinderType != null)
            {
                throw new InvalidOperationException(
                    "MVP View and Binder types are only valid for MVP " +
                    "popup authoring.");
            }

            if (request.TransitionType != null &&
                (request.TransitionType.IsAbstract ||
                 request.TransitionType.ContainsGenericParameters ||
                 !typeof(UnityUINavigationTransition).IsAssignableFrom(
                     request.TransitionType)))
            {
                throw new InvalidOperationException(
                    "Transition must be None or a concrete " +
                    "UnityUINavigationTransition type.");
            }

            if (!Enum.IsDefined(
                    typeof(UINavigationLoadPolicy),
                    request.LoadPolicy) ||
                !Enum.IsDefined(
                    typeof(UINavigationPreloadMode),
                    request.PreloadMode))
            {
                throw new InvalidOperationException(
                    "Popup load or preload policy is invalid.");
            }

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                throw new InvalidOperationException(
                    "AddressableAssetSettings is not configured.");
            }

            if (request.Group == null ||
                !ContainsGroup(settings, request.Group))
            {
                throw new InvalidOperationException(
                    "The selected Addressables group is unavailable.");
            }

            ValidateUniqueAddress(settings, request.Address);
            List<string> catalogErrors =
                UINavigationCatalogEditorUtility.ValidateCatalog(
                    request.Catalog);

            if (catalogErrors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Fix the catalog before creating a popup:\n- " +
                    string.Join("\n- ", catalogErrors));
            }
        }

        private static GameObject CreatePopupRoot(
            UINavigationPopupAuthoringRequest request)
        {
            GameObject root = new GameObject(
                request.PopupName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster));
            GameObject presentationRoot = new GameObject(
                "PresentationRoot",
                typeof(RectTransform),
                typeof(CanvasGroup));
            GameObject visualRoot = new GameObject(
                "VisualRoot",
                typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");

            if (uiLayer >= 0)
            {
                root.layer = uiLayer;
                presentationRoot.layer = uiLayer;
                visualRoot.layer = uiLayer;
            }

            RectTransform rect = root.GetComponent<RectTransform>();
            RectTransform presentationRect =
                presentationRoot.GetComponent<RectTransform>();
            RectTransform visualRect =
                visualRoot.GetComponent<RectTransform>();
            ConfigureRootRect(rect);
            presentationRoot.transform.SetParent(root.transform, false);
            visualRoot.transform.SetParent(
                presentationRoot.transform,
                false);
            ConfigureRootRect(presentationRect);
            ConfigureRootRect(visualRect);

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;

            CanvasGroup canvasGroup =
                presentationRoot.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            UnityUINavigationTransition transition =
                request.TransitionType == null
                    ? null
                    : root.AddComponent(request.TransitionType) as
                        UnityUINavigationTransition;

            if (request.TransitionType != null && transition == null)
            {
                throw new InvalidOperationException(
                    $"Could not add transition " +
                    $"'{request.TransitionType.FullName}'.");
            }
            UnityUINavigationPopup popup =
                root.AddComponent(request.PopupType) as
                    UnityUINavigationPopup;

            if (popup == null)
            {
                throw new InvalidOperationException(
                    $"Could not add '{request.PopupType.FullName}'.");
            }

            SerializedObject serializedPopup = new SerializedObject(popup);
            serializedPopup.FindProperty("canvasGroup").objectReferenceValue =
                canvasGroup;
            serializedPopup.FindProperty("visualRoot").objectReferenceValue =
                presentationRoot;
            serializedPopup.FindProperty("transition").objectReferenceValue =
                transition;
            serializedPopup.FindProperty("hideWhenPaused").boolValue = true;
            serializedPopup.FindProperty("popupCanvas").objectReferenceValue =
                canvas;
            serializedPopup.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<UnityUIScope>();
            root.AddComponent<UnityUINavigationScopeLifecycleBridge>();

            if (request.Mode == UINavigationPopupAuthoringMode.Mvp)
            {
                ConfigureMvpComposition(
                    presentationRoot,
                    request);
            }

            // Adding Canvas and navigation components can update a root
            // RectTransform. Apply the authored layout last so the prefab
            // persists a visible, full-stretch local transform.
            ConfigureRootRect(rect);
            ConfigureRootRect(presentationRect);
            ConfigureRootRect(visualRect);
            presentationRoot.SetActive(false);
            return root;
        }

        private static void ConfigureRootRect(RectTransform rect)
        {
            if (rect == null)
            {
                throw new InvalidOperationException(
                    "Popup root requires a RectTransform.");
            }

            rect.localPosition = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void ConfigureMvpComposition(
            GameObject presentationRoot,
            UINavigationPopupAuthoringRequest request)
        {
            Type viewRootType = RequireType(
                ViewRootTypeName,
                "MVP ViewRoot");
            Type participantType = RequireType(
                MvpUiScopeParticipantTypeName,
                "Presentation MVP UI participant",
                "com.unityarchitect.presentation.mvp");
            Component view = presentationRoot.AddComponent(request.ViewType);
            Component binder = presentationRoot.AddComponent(
                request.BinderType);
            MonoBehaviour viewRoot =
                presentationRoot.AddComponent(viewRootType) as MonoBehaviour;
            MonoBehaviour participant =
                presentationRoot.AddComponent(participantType) as
                    MonoBehaviour;

            if (view == null ||
                binder == null ||
                viewRoot == null ||
                participant == null)
            {
                throw new InvalidOperationException(
                    "Could not add the generated MVP popup components.");
            }

            SetObjectReference(binder, "view", view);
            SetArrayReference(viewRoot, "binders", binder);
            SetObjectReference(participant, "viewRoot", viewRoot);
        }

        private static void SetObjectReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property =
                serialized.FindProperty(propertyName)
                ?? throw new InvalidOperationException(
                    $"Generated component '{target.GetType().FullName}' " +
                    $"has no serialized '{propertyName}' field.");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetArrayReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property =
                serialized.FindProperty(propertyName)
                ?? throw new InvalidOperationException(
                    $"Generated component '{target.GetType().FullName}' " +
                    $"has no serialized '{propertyName}' field.");

            if (!property.isArray)
            {
                throw new InvalidOperationException(
                    $"Generated component '{target.GetType().FullName}' " +
                    $"field '{propertyName}' is not an array.");
            }

            property.arraySize = 1;
            property.GetArrayElementAtIndex(0).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Type RequireType(
            string typeName,
            string label,
            string packageName = "com.unityarchitect.mvp")
        {
            return Type.GetType(typeName, false)
                ?? throw new InvalidOperationException(
                    $"{label} is unavailable. Import " +
                    $"{packageName} before using MVP popup " +
                    "authoring.");
        }

        private static void ValidateSavedPrefab(
            string prefabPath,
            UINavigationPopupAuthoringMode mode)
        {
            GameObject prefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            RectTransform rect = prefab != null
                ? prefab.GetComponent<RectTransform>()
                : null;

            if (rect == null)
            {
                throw new InvalidOperationException(
                    $"Created popup '{prefabPath}' has no root " +
                    "RectTransform.");
            }

            if (prefab.GetComponent<UnityUINavigationPopup>() == null)
            {
                throw new InvalidOperationException(
                    $"Created popup '{prefabPath}' has no root " +
                    "UnityUINavigationPopup.");
            }

            if (prefab.GetComponent<UnityUIScope>() == null ||
                prefab.GetComponent<
                    UnityUINavigationScopeLifecycleBridge>() == null)
            {
                throw new InvalidOperationException(
                    $"Created popup '{prefabPath}' requires one root " +
                    "UnityUIScope and UI Navigation lifecycle bridge.");
            }

            Transform presentationRoot =
                prefab.transform.Find("PresentationRoot");
            Transform visualRoot = presentationRoot != null
                ? presentationRoot.Find("VisualRoot")
                : null;

            if (presentationRoot == null ||
                presentationRoot.GetComponent<CanvasGroup>() == null ||
                visualRoot == null)
            {
                throw new InvalidOperationException(
                    $"Created popup '{prefabPath}' must contain a direct " +
                    "PresentationRoot with CanvasGroup and a VisualRoot " +
                    "content child.");
            }

            if (mode == UINavigationPopupAuthoringMode.Mvp)
            {
                Type viewRootType = RequireType(
                    ViewRootTypeName,
                    "MVP ViewRoot");
                Type participantType = RequireType(
                    MvpUiScopeParticipantTypeName,
                    "Presentation MVP UI participant",
                    "com.unityarchitect.presentation.mvp");

                if (presentationRoot.GetComponent(viewRootType) == null)
                {
                    throw new InvalidOperationException(
                        $"Created MVP popup '{prefabPath}' has no ViewRoot " +
                        "component on PresentationRoot.");
                }

                if (presentationRoot.GetComponent(participantType) == null)
                {
                    throw new InvalidOperationException(
                        $"Created MVP popup '{prefabPath}' has no " +
                        "Presentation MVP UI participant on " +
                        "PresentationRoot.");
                }
            }
        }

        private static void ValidateName(string popupName)
        {
            if (string.IsNullOrWhiteSpace(popupName) ||
                !string.Equals(
                    popupName,
                    popupName.Trim(),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Popup Name is required and cannot start or end with " +
                    "whitespace.");
            }

            if (popupName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                popupName.IndexOf('/') >= 0 ||
                popupName.IndexOf('\\') >= 0)
            {
                throw new InvalidOperationException(
                    $"Popup Name '{popupName}' is not a valid file name.");
            }
        }

        private static string NormalizeFolder(string folder)
        {
            string normalized = (folder ?? string.Empty)
                .Trim()
                .Replace('\\', '/')
                .TrimEnd('/');

            if (!string.Equals(normalized, "Assets", StringComparison.Ordinal) &&
                !normalized.StartsWith("Assets/", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Prefab Folder must be 'Assets' or a folder below it.");
            }

            string[] segments = normalized.Split('/');

            for (int index = 0; index < segments.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(segments[index]) ||
                    string.Equals(segments[index], "..", StringComparison.Ordinal) ||
                    segments[index].IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    throw new InvalidOperationException(
                        $"Prefab Folder '{folder}' is invalid.");
                }
            }

            return normalized;
        }

        private static string NormalizePrefabPath(
            string prefabPath,
            string popupName)
        {
            string normalized = (prefabPath ?? string.Empty)
                .Trim()
                .Replace('\\', '/');

            if (!normalized.EndsWith(
                    ".prefab",
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Prefab Path must end with '.prefab'.");
            }

            string folder = GetPrefabFolder(normalized);
            NormalizeFolder(folder);
            string fileName = Path.GetFileNameWithoutExtension(normalized);

            if (!string.Equals(
                    fileName,
                    popupName,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Prefab Path file name '{fileName}' must match Popup " +
                    $"Name '{popupName}'.");
            }

            return normalized;
        }

        private static string GetPrefabFolder(string prefabPath)
        {
            int separator = prefabPath.LastIndexOf('/');

            if (separator <= 0)
            {
                throw new InvalidOperationException(
                    "Prefab Path must be inside the Assets folder.");
            }

            return prefabPath.Substring(0, separator);
        }

        private static void EnsureFolder(
            string folder,
            List<string> createdFolders)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string[] segments = folder.Split('/');
            string current = segments[0];

            for (int index = 1; index < segments.Length; index++)
            {
                string next = current + "/" + segments[index];

                if (!AssetDatabase.IsValidFolder(next))
                {
                    string guid = AssetDatabase.CreateFolder(
                        current,
                        segments[index]);

                    if (string.IsNullOrEmpty(guid))
                    {
                        throw new InvalidOperationException(
                            $"Failed to create folder '{next}'.");
                    }

                    createdFolders.Add(next);
                }

                current = next;
            }
        }

        private static void DeleteCreatedFolders(List<string> folders)
        {
            for (int index = folders.Count - 1; index >= 0; index--)
            {
                if (AssetDatabase.IsValidFolder(folders[index]))
                {
                    AssetDatabase.DeleteAsset(folders[index]);
                }
            }
        }

        private static bool ContainsGroup(
            AddressableAssetSettings settings,
            AddressableAssetGroup required)
        {
            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;

            for (int index = 0; index < groups.Count; index++)
            {
                if (groups[index] == required)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ValidateUniqueAddress(
            AddressableAssetSettings settings,
            string address)
        {
            IReadOnlyList<AddressableAssetGroup> groups = settings.groups;

            for (int groupIndex = 0;
                 groupIndex < groups.Count;
                 groupIndex++)
            {
                AddressableAssetGroup group = groups[groupIndex];

                if (group == null)
                {
                    continue;
                }

                foreach (AddressableAssetEntry entry in group.entries)
                {
                    if (entry != null &&
                        string.Equals(
                            entry.address,
                            address,
                            StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException(
                            $"Address '{address}' is already owned by " +
                            $"group '{group.Name}'.");
                    }
                }
            }
        }
    }
}
