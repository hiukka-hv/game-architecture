using System;
using System.Collections.Generic;
using System.Linq;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityArchitect.Systems.UINavigation;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal sealed class UINavigationPopupCreateCommand : IUnityAutomationCommand
    {
        public string Name => "popup.create";

        public UnityAutomationCommandResult Execute(string argumentsJson)
        {
            Arguments arguments = JsonUtility.FromJson<Arguments>(argumentsJson);
            string problem = UINavigationPopupPlacement.Validate(arguments.functionFolder, arguments.name);
            if (problem != null)
            {
                return UnityAutomationCommandResult.Fail(problem);
            }

            if (!TryBuildRequest(arguments, out UINavigationPopupAuthoringRequest request, out problem))
            {
                return UnityAutomationCommandResult.Fail(problem);
            }

            UINavigationPopupAuthoringResult result = UINavigationPopupAuthoringService.Execute(request);
            string prefabPath = AssetDatabase.GetAssetPath(result.Prefab);
            var output = new Output
            {
                prefab = prefabPath,
                guid = AssetDatabase.AssetPathToGUID(prefabPath),
                route = result.Route,
                address = arguments.name,
                findings = UINavigationPopupStandard.Check(prefabPath)
            };
            string json = JsonUtility.ToJson(output);
            return output.findings.Count == 0
                ? UnityAutomationCommandResult.Pass(
                    $"Created '{prefabPath}' with route '{result.Route}'; it keeps the popup standard.", json)
                : UnityAutomationCommandResult.Fail($"Created '{prefabPath}' but it breaks the popup standard.", json);
        }

        private static bool TryBuildRequest(Arguments arguments, out UINavigationPopupAuthoringRequest request,
            out string problem)
        {
            request = null;
            var catalog = AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(arguments.catalog);
            AddressableAssetGroup group = AddressableAssetSettingsDefaultObject.Settings?.FindGroup(arguments.group);
            problem = catalog == null ? $"No UINavigationCatalog at '{arguments.catalog}'."
                : group == null ? $"No Addressables group named '{arguments.group}'."
                : null;
            if (problem != null ||
                !TryParse(arguments.mode, UINavigationPopupAuthoringMode.Mvp, out UINavigationPopupAuthoringMode mode,
                    ref problem) ||
                !TryParse(arguments.loadPolicy, UINavigationLoadPolicy.ReleaseOnDismiss,
                    out UINavigationLoadPolicy loadPolicy, ref problem) ||
                !TryParse(arguments.preload, UINavigationPreloadMode.None, out UINavigationPreloadMode preload,
                    ref problem))
            {
                return false;
            }

            bool mvp = mode == UINavigationPopupAuthoringMode.Mvp;
            Type popupType = string.IsNullOrEmpty(arguments.popupType)
                ? typeof(UnityUINavigationPopup)
                : FindType(arguments.popupType, ref problem);
            Type viewType = mvp ? FindType(arguments.viewType, ref problem) : null;
            Type binderType = mvp ? FindType(arguments.binderType, ref problem) : null;
            if (problem != null)
            {
                return false;
            }

            string route = string.IsNullOrEmpty(arguments.route)
                ? UINavigationCatalogEditorUtility.BuildDefaultPopupRoute(arguments.name)
                : arguments.route;
            request = new UINavigationPopupAuthoringRequest(
                mode, catalog, arguments.name, route,
                UINavigationPopupPlacement.PrefabPath(arguments.functionFolder, arguments.name), arguments.name,
                group, popupType, viewType, binderType, typeof(UnityUIPopupNavigationTransition), loadPolicy, preload);
            return true;
        }

        private static bool TryParse<T>(string value, T fallback, out T parsed, ref string problem) where T : struct
        {
            if (string.IsNullOrEmpty(value))
            {
                parsed = fallback;
                return true;
            }

            if (Enum.TryParse(value, false, out parsed) && Enum.IsDefined(typeof(T), parsed))
            {
                return true;
            }

            problem = $"'{value}' is not one of {string.Join(", ", Enum.GetNames(typeof(T)))}.";
            return false;
        }

        private static Type FindType(string fullName, ref string problem)
        {
            if (problem != null)
            {
                return null;
            }

            List<Type> matches = TypeCache.GetTypesDerivedFrom<MonoBehaviour>()
                .Where(type => type.FullName == fullName)
                .ToList();
            if (matches.Count == 1)
            {
                return matches[0];
            }

            problem = matches.Count == 0
                ? $"No compiled MonoBehaviour named '{fullName}'; write and compile it first."
                : $"Several types are named '{fullName}'.";
            return null;
        }

        [Serializable]
        private sealed class Arguments
        {
            public string name;
            public string functionFolder;
            public string catalog;
            public string group;
            public string mode;
            public string route;
            public string popupType;
            public string viewType;
            public string binderType;
            public string loadPolicy;
            public string preload;
        }

        [Serializable]
        private sealed class Output
        {
            public string prefab;
            public string guid;
            public string route;
            public string address;
            public List<string> findings;
        }
    }
}
