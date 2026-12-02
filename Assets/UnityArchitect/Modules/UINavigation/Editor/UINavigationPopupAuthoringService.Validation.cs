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
        internal static void Validate(UINavigationPopupAuthoringRequest request)
        {
            ValidateEditorState(request);
            ValidateName(request.PopupName);
            ValidateRouteAndPrefab(request);
            ValidatePopupType(request);
            ValidateMvpTypes(request);
            ValidateTransitionAndPolicies(request);

            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;

            if (settings == null)
            {
                throw new InvalidOperationException("AddressableAssetSettings is not configured.");
            }

            if (request.Group == null || !ContainsGroup(settings, request.Group))
            {
                throw new InvalidOperationException("The selected Addressables group is unavailable.");
            }

            ValidateUniqueAddress(settings, request.Address);
            ValidateCatalogIsHealthy(request.Catalog);
        }

        private static void ValidateEditorState(UINavigationPopupAuthoringRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            if (!Enum.IsDefined(typeof(UINavigationPopupAuthoringMode), request.Mode))
            {
                throw new InvalidOperationException("Popup Architecture selection is invalid.");
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("Popup authoring is disabled while entering or running Play Mode.");
            }

            if (request.Catalog == null)
            {
                throw new InvalidOperationException("A UI Navigation catalog is required.");
            }
        }

        private static void ValidateRouteAndPrefab(UINavigationPopupAuthoringRequest request)
        {
            using (var catalogObject = new SerializedObject(request.Catalog))
            {
                UINavigationCatalogEditorUtility.ValidatePopupRouteAvailable(catalogObject, request.Route);
            }

            string prefabPath = NormalizePrefabPath(request.PrefabPath, request.PopupName);

            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(prefabPath) != null)
            {
                throw new InvalidOperationException($"An asset already exists at '{prefabPath}'.");
            }

            if (string.IsNullOrWhiteSpace(request.Address))
            {
                throw new InvalidOperationException("An Addressables address is required.");
            }
        }

        private static void ValidatePopupType(UINavigationPopupAuthoringRequest request)
        {
            if (request.PopupType == null ||
                request.PopupType.IsAbstract ||
                request.PopupType.ContainsGenericParameters ||
                !typeof(UnityUINavigationPopup).IsAssignableFrom(request.PopupType))
            {
                throw new InvalidOperationException("Popup Script must be a concrete UnityUINavigationPopup type.");
            }
        }

        private static void ValidateMvpTypes(UINavigationPopupAuthoringRequest request)
        {
            if (request.Mode != UINavigationPopupAuthoringMode.Mvp)
            {
                if (request.ViewType != null || request.BinderType != null)
                {
                    throw new InvalidOperationException(
                        "MVP View and Binder types are only valid for MVP popup authoring.");
                }

                return;
            }

            Type presenterViewType = RequireType(PresenterViewTypeName, "MVP IPresenterView");
            Type presenterBinderType = RequireType(PresenterBinderTypeName, "MVP PresenterBinder");
            _ = RequireType(ViewRootTypeName, "MVP ViewRoot");
            _ = RequireType(
                MvpUiScopeParticipantTypeName,
                "Presentation MVP UI participant",
                "com.unityarchitect.presentation.mvp");

            if (request.ViewType == null ||
                request.ViewType.IsAbstract ||
                !typeof(MonoBehaviour).IsAssignableFrom(request.ViewType) ||
                !presenterViewType.IsAssignableFrom(request.ViewType))
            {
                throw new InvalidOperationException(
                    "MVP View Script must be a concrete MonoBehaviour that implements IPresenterView.");
            }

            if (request.BinderType == null ||
                request.BinderType.IsAbstract ||
                !presenterBinderType.IsAssignableFrom(request.BinderType))
            {
                throw new InvalidOperationException("MVP Binder Script must be a concrete PresenterBinder.");
            }
        }

        private static void ValidateTransitionAndPolicies(UINavigationPopupAuthoringRequest request)
        {
            if (request.TransitionType != null &&
                (request.TransitionType.IsAbstract ||
                 request.TransitionType.ContainsGenericParameters ||
                 !typeof(UnityUINavigationTransition).IsAssignableFrom(request.TransitionType)))
            {
                throw new InvalidOperationException(
                    "Transition must be None or a concrete UnityUINavigationTransition type.");
            }

            if (!Enum.IsDefined(typeof(UINavigationLoadPolicy), request.LoadPolicy) ||
                !Enum.IsDefined(typeof(UINavigationPreloadMode), request.PreloadMode))
            {
                throw new InvalidOperationException("Popup load or preload policy is invalid.");
            }
        }

        private static void ValidateCatalogIsHealthy(UINavigationCatalog catalog)
        {
            List<string> catalogErrors = UINavigationCatalogEditorUtility.ValidateCatalog(catalog);

            if (catalogErrors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Fix the catalog before creating a popup:\n- " + string.Join("\n- ", catalogErrors));
            }
        }

        private static void ValidateSavedPrefab(string prefabPath, UINavigationPopupAuthoringMode mode)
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

            Transform view = prefab.transform.Find("View");
            Transform visualRoot = view != null
                ? view.Find("VisualRoot")
                : null;

            if (view == null ||
                view.GetComponent<CanvasGroup>() == null ||
                visualRoot == null)
            {
                throw new InvalidOperationException(
                    $"Created popup '{prefabPath}' must contain a direct " +
                    "View with CanvasGroup and a VisualRoot " +
                    "content child.");
            }

            if (mode == UINavigationPopupAuthoringMode.Mvp)
            {
                Type viewRootType = RequireType(ViewRootTypeName, "MVP ViewRoot");
                Type participantType = RequireType(
                    MvpUiScopeParticipantTypeName,
                    "Presentation MVP UI participant",
                    "com.unityarchitect.presentation.mvp");

                Transform mvpScope = prefab.transform.Find("MvpScope");
                Transform presenter = mvpScope != null
                    ? mvpScope.Find("Presenter")
                    : null;

                if (mvpScope == null ||
                    mvpScope.GetComponent(viewRootType) == null)
                {
                    throw new InvalidOperationException(
                        $"Created MVP popup '{prefabPath}' has no ViewRoot " +
                        "component on MvpScope.");
                }

                if (mvpScope.GetComponent(participantType) == null)
                {
                    throw new InvalidOperationException(
                        $"Created MVP popup '{prefabPath}' has no " +
                        "Presentation MVP UI participant on " +
                        "MvpScope.");
                }

                if (presenter == null)
                {
                    throw new InvalidOperationException(
                        $"Created MVP popup '{prefabPath}' has no Presenter " +
                        "child beneath MvpScope.");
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

        private static void ValidateUniqueAddress(AddressableAssetSettings settings, string address)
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

        private static bool ContainsGroup(AddressableAssetSettings settings, AddressableAssetGroup required)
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
    }
}
