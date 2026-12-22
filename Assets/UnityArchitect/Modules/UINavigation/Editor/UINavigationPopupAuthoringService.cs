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
    internal static partial class UINavigationPopupAuthoringService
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

        public static UINavigationPopupAuthoringResult Execute(UINavigationPopupAuthoringRequest request)
        {
            Validate(request);

            string prefabPath = NormalizePrefabPath(request.PrefabPath, request.PopupName);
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
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(transientRoot, prefabPath, out bool saved);

                if (!saved || prefab == null)
                {
                    throw new InvalidOperationException(
                        $"Failed to save popup prefab at '{prefabPath}'.");
                }

                UnityEngine.Object.DestroyImmediate(transientRoot);
                transientRoot = null;
                AssetDatabase.ImportAsset(prefabPath, ImportAssetOptions.ForceSynchronousImport);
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

        internal static GameObject CreatePopupRoot(UINavigationPopupAuthoringRequest request)
        {
            GameObject root = new GameObject(
                request.PopupName,
                typeof(RectTransform),
                typeof(Canvas),
                typeof(GraphicRaycaster));
            GameObject viewObject = new GameObject("View", typeof(RectTransform), typeof(CanvasGroup));
            GameObject visualRoot = new GameObject("VisualRoot", typeof(RectTransform));
            int uiLayer = LayerMask.NameToLayer("UI");

            if (uiLayer >= 0)
            {
                root.layer = uiLayer;
                viewObject.layer = uiLayer;
                visualRoot.layer = uiLayer;
            }

            RectTransform rect = root.GetComponent<RectTransform>();
            RectTransform viewRect =
                viewObject.GetComponent<RectTransform>();
            RectTransform visualRect =
                visualRoot.GetComponent<RectTransform>();
            ConfigureRootRect(rect);
            viewObject.transform.SetParent(root.transform, false);
            visualRoot.transform.SetParent(viewObject.transform, false);
            ConfigureRootRect(viewRect);
            ConfigureRootRect(visualRect);

            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels = UINavigationPopupStandard.TextChannels;
            EnableOverrideSorting(canvas);

            CanvasGroup canvasGroup =
                viewObject.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = true;
            canvasGroup.blocksRaycasts = true;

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

            using (SerializedObject serializedPopup =
                   new SerializedObject(popup))
            {
                serializedPopup.FindProperty("canvasGroup").objectReferenceValue =
                    canvasGroup;
                serializedPopup.FindProperty("visualRoot").objectReferenceValue =
                    viewObject;
                serializedPopup.FindProperty("transition").objectReferenceValue =
                    transition;
                serializedPopup.FindProperty("hideWhenPaused").boolValue = true;
                serializedPopup.FindProperty("popupCanvas").objectReferenceValue =
                    canvas;
                serializedPopup.ApplyModifiedPropertiesWithoutUndo();
            }
            root.AddComponent<UnityUIScope>();
            root.AddComponent<UnityUINavigationScopeLifecycleBridge>();

            if (request.Mode == UINavigationPopupAuthoringMode.Mvp)
            {
                ConfigureMvpComposition(root, viewObject, request);
            }

            // Adding Canvas and navigation components can update a root
            // RectTransform. Apply the authored layout last so the prefab
            // persists a visible, full-stretch local transform.
            ConfigureRootRect(rect);
            ConfigureRootRect(viewRect);
            ConfigureRootRect(visualRect);
            viewObject.SetActive(false);
            return root;
        }

        private static void EnableOverrideSorting(Canvas canvas)
        {
            // Unity ignores the overrideSorting setter on a root canvas, so the saved value is written directly.
            using var serialized = new SerializedObject(canvas);
            serialized.FindProperty("m_OverrideSorting").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureRootRect(RectTransform rect)
        {
            if (rect == null)
            {
                throw new InvalidOperationException("Popup root requires a RectTransform.");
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
            GameObject root,
            GameObject viewObject,
            UINavigationPopupAuthoringRequest request)
        {
            Type viewRootType = RequireType(ViewRootTypeName, "MVP ViewRoot");
            Type participantType = RequireType(
                MvpUiScopeParticipantTypeName,
                "Presentation MVP UI participant",
                "com.unityarchitect.presentation.mvp");
            GameObject mvpScope = new GameObject("MvpScope", typeof(RectTransform));
            GameObject presenter = new GameObject("Presenter", typeof(RectTransform));
            mvpScope.layer = root.layer;
            presenter.layer = root.layer;
            mvpScope.transform.SetParent(root.transform, false);
            presenter.transform.SetParent(mvpScope.transform, false);
            ConfigureRootRect(mvpScope.GetComponent<RectTransform>());
            ConfigureRootRect(presenter.GetComponent<RectTransform>());

            Component view = viewObject.AddComponent(request.ViewType);
            Component binder = presenter.AddComponent(request.BinderType);
            MonoBehaviour viewRoot =
                mvpScope.AddComponent(viewRootType) as MonoBehaviour;
            MonoBehaviour participant =
                mvpScope.AddComponent(participantType) as
                    MonoBehaviour;

            if (view == null ||
                binder == null ||
                viewRoot == null ||
                participant == null)
            {
                throw new InvalidOperationException("Could not add the generated MVP popup components.");
            }

            SetObjectReference(binder, "view", view);
            SetArrayReference(viewRoot, "binders", binder);
            SetObjectReference(participant, "viewRoot", viewRoot);
        }

        private static void SetObjectReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            using (SerializedObject serialized = new SerializedObject(target))
            {
                SerializedProperty property =
                    serialized.FindProperty(propertyName)
                    ?? throw new InvalidOperationException(
                        $"Generated component '{target.GetType().FullName}' " +
                        $"has no serialized '{propertyName}' field.");
                property.objectReferenceValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetArrayReference(UnityEngine.Object target, string propertyName, UnityEngine.Object value)
        {
            using (SerializedObject serialized = new SerializedObject(target))
            {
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
        }

        private static Type RequireType(string typeName, string label, string packageName = "com.unityarchitect.mvp")
        {
            return Type.GetType(typeName, false)
                ?? throw new InvalidOperationException(
                    $"{label} is unavailable. Import " +
                    $"{packageName} before using MVP popup " +
                    "authoring.");
        }
    }
}
