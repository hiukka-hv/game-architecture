using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupAuthoringRequest
    {
        public UINavigationCatalog Catalog { get; }
        public string PopupName { get; }
        public string PrefabFolder { get; }
        public string Address { get; }
        public AddressableAssetGroup Group { get; }
        public Type ScreenType { get; }
        public bool AddFadeTransition { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupAuthoringRequest(
            UINavigationCatalog catalog,
            string popupName,
            string prefabFolder,
            string address,
            AddressableAssetGroup group,
            Type screenType,
            bool addFadeTransition,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Catalog = catalog;
            PopupName = popupName;
            PrefabFolder = prefabFolder;
            Address = address;
            Group = group;
            ScreenType = screenType;
            AddFadeTransition = addFadeTransition;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }

    internal readonly struct UINavigationPopupAuthoringResult
    {
        public GameObject Prefab { get; }
        public string PopupId { get; }

        public UINavigationPopupAuthoringResult(
            GameObject prefab,
            string popupId)
        {
            Prefab = prefab;
            PopupId = popupId;
        }
    }

    internal static class UINavigationPopupAuthoringService
    {
        public static UINavigationPopupAuthoringResult Execute(
            UINavigationPopupAuthoringRequest request)
        {
            Validate(request);

            AddressableAssetSettings settings =
                AddressableAssetSettingsDefaultObject.Settings;
            string folder = NormalizeFolder(request.PrefabFolder);
            string prefabPath = $"{folder}/{request.PopupName}.prefab";
            List<string> createdFolders = new List<string>();
            string prefabGuid = null;
            string popupId = null;
            bool addressableMutationStarted = false;
            bool catalogEntryAdded = false;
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
                prefabGuid = AssetDatabase.AssetPathToGUID(prefabPath);

                if (string.IsNullOrEmpty(prefabGuid))
                {
                    throw new InvalidOperationException(
                        $"Unity did not create a GUID for '{prefabPath}'.");
                }

                addressableMutationStarted = true;
                AddressableAssetEntry addressableEntry =
                    settings.CreateOrMoveEntry(
                        prefabGuid,
                        request.Group,
                        false,
                        true);

                if (addressableEntry == null)
                {
                    throw new InvalidOperationException(
                        $"Failed to register '{prefabPath}' as Addressable.");
                }

                addressableEntry.SetAddress(request.Address, true);

                Undo.RecordObject(request.Catalog, "Add UI Popup Entry");
                SerializedObject serializedCatalog =
                    new SerializedObject(request.Catalog);
                serializedCatalog.Update();
                popupId = UINavigationCatalogEditorUtility.AppendPopupEntry(
                    serializedCatalog,
                    prefabGuid,
                    ObjectNames.NicifyVariableName(request.PopupName),
                    request.LoadPolicy,
                    request.PreloadMode);
                serializedCatalog.ApplyModifiedProperties();
                catalogEntryAdded = true;

                EditorUtility.SetDirty(settings);
                EditorUtility.SetDirty(request.Group);
                EditorUtility.SetDirty(request.Catalog);
                AssetDatabase.SaveAssets();

                List<string> errors =
                    UINavigationCatalogEditorUtility.ValidateCatalog(
                        request.Catalog);

                if (errors.Count > 0)
                {
                    throw new InvalidOperationException(
                        "Popup creation did not pass validation:\n- " +
                        string.Join("\n- ", errors));
                }

                Undo.CollapseUndoOperations(undoGroup);
                UINavigationCatalogEditorUtility.InvalidateCache();
                return new UINavigationPopupAuthoringResult(
                    AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath),
                    popupId);
            }
            catch
            {
                if (transientRoot != null)
                {
                    UnityEngine.Object.DestroyImmediate(transientRoot);
                }

                if (catalogEntryAdded)
                {
                    UINavigationCatalogEditorUtility.RemovePopupEntry(
                        request.Catalog,
                        prefabGuid);
                }

                if (addressableMutationStarted &&
                    !string.IsNullOrEmpty(prefabGuid))
                {
                    settings.RemoveAssetEntry(prefabGuid, true);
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

        private static void Validate(UINavigationPopupAuthoringRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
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
            string folder = NormalizeFolder(request.PrefabFolder);
            string prefabPath = $"{folder}/{request.PopupName}.prefab";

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

            if (request.ScreenType == null ||
                request.ScreenType.IsAbstract ||
                request.ScreenType.ContainsGenericParameters ||
                !typeof(UnityUINavigationScreen).IsAssignableFrom(
                    request.ScreenType))
            {
                throw new InvalidOperationException(
                    "Screen Component must be a concrete " +
                    "UnityUINavigationScreen type.");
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
                typeof(CanvasGroup),
                typeof(GraphicRaycaster));
            int uiLayer = LayerMask.NameToLayer("UI");

            if (uiLayer >= 0)
            {
                root.layer = uiLayer;
            }

            RectTransform rect = root.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;

            CanvasGroup canvasGroup = root.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            UnityUINavigationTransition transition =
                request.AddFadeTransition
                    ? root.AddComponent<
                        UnityCanvasGroupNavigationTransition>()
                    : null;
            UnityUINavigationScreen screen =
                root.AddComponent(request.ScreenType) as
                    UnityUINavigationScreen;

            if (screen == null)
            {
                throw new InvalidOperationException(
                    $"Could not add '{request.ScreenType.FullName}'.");
            }

            SerializedObject serializedScreen = new SerializedObject(screen);
            serializedScreen.FindProperty("layer").enumValueIndex =
                (int)UINavigationLayer.Popup;
            serializedScreen.FindProperty("canvasGroup").objectReferenceValue =
                canvasGroup;
            serializedScreen.FindProperty("visualRoot").objectReferenceValue =
                root;
            serializedScreen.FindProperty("transition").objectReferenceValue =
                transition;
            serializedScreen.FindProperty("hideWhenPaused").boolValue = true;
            serializedScreen.FindProperty("popupCanvas").objectReferenceValue =
                canvas;
            serializedScreen.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false);
            return root;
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
