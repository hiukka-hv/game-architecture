using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [InitializeOnLoad]
    internal static partial class UINavigationPopupAuthoringCoordinator
    {
        private const string PendingKey =
            "UnityArchitect.UINavigation.PendingPopupAuthoring.v3";
        private const string RetryMenu =
            "Tools/Unity Architect/UI Navigation/Retry Pending Popup Creation";
        private const string CancelMenu =
            "Tools/Unity Architect/UI Navigation/Cancel Pending Popup Creation";

        private static readonly HashSet<string> Keywords =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "abstract", "as", "base", "bool", "break", "byte",
                "case", "catch", "char", "checked", "class", "const",
                "continue", "decimal", "default", "delegate", "do",
                "double", "else", "enum", "event", "explicit", "extern",
                "false", "finally", "fixed", "float", "for", "foreach",
                "goto", "if", "implicit", "in", "int", "interface",
                "internal", "is", "lock", "long", "namespace", "new",
                "null", "object", "operator", "out", "override", "params",
                "private", "protected", "public", "readonly", "ref",
                "return", "sbyte", "sealed", "short", "sizeof",
                "stackalloc", "static", "string", "struct", "switch",
                "this", "throw", "true", "try", "typeof", "uint", "ulong",
                "unchecked", "unsafe", "ushort", "using", "virtual", "void",
                "volatile", "while"
            };

        private static bool _resumeQueued;

        static UINavigationPopupAuthoringCoordinator()
        {
            QueueResume();
        }

        public static void Begin(UINavigationPopupAuthoringDraft draft)
        {
            ValidateCanBegin(draft);

            if (draft.Mode == UINavigationPopupAuthoringMode.NavigationOnly)
            {
                CompleteWithoutGeneratedScripts(draft);
                return;
            }

            ResolveScripts(draft, out string[] scriptClassNames, out string[] scriptPaths);
            ValidateScriptTargets(draft, scriptClassNames);
            ValidateNavigationPreflight(draft);

            PendingData pending = CreatePending(draft, scriptClassNames, scriptPaths);
            WritePending(pending);
            GenerateScripts(pending, scriptPaths);
        }

        private static void ValidateCanBegin(UINavigationPopupAuthoringDraft draft)
        {
            if (draft == null)
            {
                throw new ArgumentNullException(nameof(draft));
            }

            if (TryReadPending(out PendingData existing))
            {
                throw new InvalidOperationException(
                    $"Popup creation for '{existing.PopupName}' is still " +
                    $"pending. Use '{RetryMenu}' or '{CancelMenu}' first.");
            }

            if (!Enum.IsDefined(typeof(UINavigationPopupAuthoringMode), draft.Mode))
            {
                throw new InvalidOperationException("Popup Architecture selection is invalid.");
            }
        }

        private static void ResolveScripts(
            UINavigationPopupAuthoringDraft draft,
            out string[] scriptClassNames,
            out string[] scriptPaths)
        {
            if (draft.Mode != UINavigationPopupAuthoringMode.Mvp)
            {
                ValidateIdentifier(draft.ScriptClassName, "Target Class Name");
                scriptClassNames = new[] { draft.ScriptClassName };
                scriptPaths = new[] { NormalizeScriptPath(draft.ScriptPath, draft.ScriptClassName) };
                return;
            }

            ValidateIdentifier(draft.CodePrefix, "Code Prefix");
            string scriptsFolder = NormalizeAssetFolder(draft.ScriptsFolder, "Scripts Folder");
            scriptClassNames = new[]
            {
                draft.CodePrefix + "View",
                draft.CodePrefix + "Presenter",
                draft.CodePrefix + "PresenterBinder"
            };
            scriptPaths = new string[scriptClassNames.Length];

            for (int index = 0; index < scriptClassNames.Length; index++)
            {
                scriptPaths[index] = NormalizeScriptPath(
                    scriptsFolder + "/" + scriptClassNames[index] + ".cs",
                    scriptClassNames[index]);
            }
        }

        private static void ValidateScriptTargets(UINavigationPopupAuthoringDraft draft, string[] scriptClassNames)
        {
            ValidateNamespace(draft.ScriptNamespace);

            for (int index = 0; index < scriptClassNames.Length; index++)
            {
                ValidateTypeIsNew(draft.ScriptNamespace, scriptClassNames[index]);
            }

            if (draft.Mode != UINavigationPopupAuthoringMode.Mvp)
            {
                return;
            }

            _ = RequireMvpType("UnityArchitect.Platforms.Unity.MVP.IPresenterView, UnityArchitect.Platforms.Unity.MVP");
            _ = RequireMvpType("UnityArchitect.Platforms.Unity.MVP.PresenterBinder, UnityArchitect.Platforms.Unity.MVP");
            _ = RequireMvpType("UnityArchitect.Platforms.Unity.MVP.ViewRoot, UnityArchitect.Platforms.Unity.MVP");
        }

        private static void ValidateNavigationPreflight(UINavigationPopupAuthoringDraft draft)
        {
            var preflight = new UINavigationPopupAuthoringRequest(
                UINavigationPopupAuthoringMode.NavigationOnly,
                draft.Catalog,
                draft.PopupName,
                draft.Route,
                draft.PrefabPath,
                draft.Address,
                draft.Group,
                typeof(UnityUINavigationPopup),
                null,
                null,
                draft.TransitionType,
                draft.LoadPolicy,
                draft.PreloadMode);
            UINavigationPopupAuthoringService.Validate(preflight);
        }

        private static PendingData CreatePending(
            UINavigationPopupAuthoringDraft draft,
            string[] scriptClassNames,
            string[] scriptPaths)
        {
            string catalogGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(draft.Catalog));
            string groupGuid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(draft.Group));

            if (string.IsNullOrEmpty(catalogGuid) || string.IsNullOrEmpty(groupGuid))
            {
                throw new InvalidOperationException("Catalog and Addressables Group must be saved assets.");
            }

            return new PendingData
            {
                Mode = (int)draft.Mode,
                CatalogGuid = catalogGuid,
                PopupName = draft.PopupName,
                Route = draft.Route,
                ScriptNamespace = (draft.ScriptNamespace ?? string.Empty).Trim(),
                ScriptClassNames = scriptClassNames,
                ScriptPaths = scriptPaths,
                PrefabPath = draft.PrefabPath,
                Address = draft.Address,
                GroupGuid = groupGuid,
                TransitionTypeName = draft.TransitionType?.AssemblyQualifiedName,
                LoadPolicy = (int)draft.LoadPolicy,
                PreloadMode = (int)draft.PreloadMode,
                CreatedScriptFolders = Array.Empty<string>(),
                Blocked = false
            };
        }

        private static void GenerateScripts(PendingData pending, string[] scriptPaths)
        {
            List<string> createdFolders = new List<string>();

            try
            {
                for (int index = 0; index < scriptPaths.Length; index++)
                {
                    EnsureAssetFolder(GetFolder(scriptPaths[index]), createdFolders);
                }

                pending.CreatedScriptFolders = createdFolders.ToArray();
                pending.ScriptGuids = new string[scriptPaths.Length];
                WritePending(pending);

                for (int index = 0; index < scriptPaths.Length; index++)
                {
                    File.WriteAllText(
                        ToAbsoluteProjectPath(scriptPaths[index]),
                        BuildScriptSource(pending, index),
                        new UTF8Encoding(false));
                    AssetDatabase.ImportAsset(scriptPaths[index], ImportAssetOptions.ForceSynchronousImport);
                    pending.ScriptGuids[index] = AssetDatabase.AssetPathToGUID(scriptPaths[index]);
                }

                WritePending(pending);
                QueueResume();
            }
            catch
            {
                pending.CreatedScriptFolders = createdFolders.ToArray();
                ClearPending();
                DeleteGeneratedScripts(pending, false);
                DeleteEmptyCreatedFolders(pending.CreatedScriptFolders);
                throw;
            }
        }

        [DidReloadScripts]
        private static void OnScriptsReloaded()
        {
            QueueResume();
        }

        [MenuItem(RetryMenu, true)]
        private static bool CanRetry()
        {
            return TryReadPending(out PendingData _);
        }

        [MenuItem(RetryMenu)]
        private static void Retry()
        {
            if (!TryReadPending(out PendingData pending))
            {
                return;
            }

            pending.Blocked = false;
            WritePending(pending);
            QueueResume();
        }

        [MenuItem(CancelMenu, true)]
        private static bool CanCancel()
        {
            return TryReadPending(out PendingData _);
        }

        [MenuItem(CancelMenu)]
        private static void Cancel()
        {
            if (!TryReadPending(out PendingData pending))
            {
                return;
            }

            ClearPending();
            DeleteGeneratedScripts(pending, true);
            DeleteEmptyCreatedFolders(pending.CreatedScriptFolders);

            Debug.Log(
                $"Cancelled pending popup creation for " +
                $"'{pending.PopupName}'.");
        }

        private static void QueueResume()
        {
            if (_resumeQueued || !TryReadPending(out PendingData pending) ||
                pending.Blocked)
            {
                return;
            }

            _resumeQueued = true;
            EditorApplication.update += ResumeWhenReady;
        }

        private static void ResumeWhenReady()
        {
            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                return;
            }

            EditorApplication.update -= ResumeWhenReady;
            _resumeQueued = false;

            if (!TryReadPending(out PendingData pending) || pending.Blocked)
            {
                return;
            }

            Type[] generatedTypes =
                new Type[pending.ScriptPaths?.Length ?? 0];

            for (int index = 0; index < generatedTypes.Length; index++)
            {
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(pending.ScriptPaths[index]);
                generatedTypes[index] =
                    script != null ? script.GetClass() : null;

                if (generatedTypes[index] == null)
                {
                    Debug.LogWarning(
                        $"Popup script '{pending.ScriptPaths[index]}' has " +
                        "not compiled into its expected type yet. Fix " +
                        "compiler errors; popup creation will resume after " +
                        "the next successful script reload.");
                    return;
                }
            }

            try
            {
                Complete(pending, generatedTypes);
            }
            catch (Exception exception)
            {
                pending.Blocked = true;
                WritePending(pending);
                Debug.LogException(exception);
                Debug.LogError(
                    $"Popup creation for '{pending.PopupName}' is paused. " +
                    $"Fix the reported problem, then use '{RetryMenu}', or " +
                    $"use '{CancelMenu}' to remove the generated script.");
            }
        }

        private static void Complete(PendingData pending, Type[] generatedTypes)
        {
            UINavigationPopupAuthoringMode mode =
                (UINavigationPopupAuthoringMode)pending.Mode;
            Type popupType = typeof(UnityUINavigationPopup);
            Type viewType = null;
            Type binderType = null;

            if (mode == UINavigationPopupAuthoringMode.CustomTarget)
            {
                popupType = generatedTypes.Length == 1
                    ? generatedTypes[0]
                    : null;

                if (popupType == null || popupType.IsAbstract ||
                    !typeof(UnityUINavigationPopup).IsAssignableFrom(
                        popupType))
                {
                    throw new InvalidOperationException(
                        "Generated target script must define a concrete " +
                        "UnityUINavigationPopup component.");
                }
            }
            else if (mode == UINavigationPopupAuthoringMode.Mvp)
            {
                if (generatedTypes.Length != 3)
                {
                    throw new InvalidOperationException(
                        "MVP popup generation requires View, Presenter, and " +
                        "PresenterBinder scripts.");
                }

                viewType = generatedTypes[0];
                binderType = generatedTypes[2];
            }

            UINavigationCatalog catalog =
                AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(AssetDatabase.GUIDToAssetPath(pending.CatalogGuid));
            AddressableAssetGroup group =
                AssetDatabase.LoadAssetAtPath<AddressableAssetGroup>(AssetDatabase.GUIDToAssetPath(pending.GroupGuid));
            Type transitionType = string.IsNullOrEmpty(pending.TransitionTypeName)
                ? null
                : Type.GetType(pending.TransitionTypeName, false);

            if (catalog == null || group == null)
            {
                throw new InvalidOperationException(
                    "The selected catalog or Addressables Group is no " +
                    "longer available.");
            }

            if (!string.IsNullOrEmpty(pending.TransitionTypeName) &&
                transitionType == null)
            {
                throw new InvalidOperationException(
                    "The selected navigation transition type is no longer " +
                    "available.");
            }

            UINavigationPopupAuthoringResult result =
                UINavigationPopupAuthoringService.Execute(
                    new UINavigationPopupAuthoringRequest(
                        mode,
                        catalog,
                        pending.PopupName,
                        pending.Route,
                        pending.PrefabPath,
                        pending.Address,
                        group,
                        popupType,
                        viewType,
                        binderType,
                        transitionType,
                        (UINavigationLoadPolicy)pending.LoadPolicy,
                        (UINavigationPreloadMode)pending.PreloadMode));

            ClearPending();
            Selection.activeObject = result.Prefab;
            EditorGUIUtility.PingObject(result.Prefab);
            Debug.Log(
                $"Created popup '{result.Prefab.name}' with route " +
                $"'{result.Route}' using {mode} architecture.");

            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Create UI Popup",
                    $"Created '{result.Prefab.name}' with route " +
                    $"'{result.Route}'.",
                    "OK");
            }
        }

        private static void ValidateTypeIsNew(string scriptNamespace, string className)
        {
            string expectedName = string.IsNullOrWhiteSpace(scriptNamespace)
                ? className
                : scriptNamespace.Trim() + "." + className;

            foreach (Type type in TypeCache.GetTypesDerivedFrom<object>())
            {
                if (string.Equals(type.FullName, expectedName, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Popup type '{expectedName}' already exists.");
                }
            }
        }

        private static void ValidateNamespace(string value)
        {
            string required = (value ?? string.Empty).Trim();

            if (required.Length == 0)
            {
                return;
            }

            string[] segments = required.Split('.');

            for (int index = 0; index < segments.Length; index++)
            {
                ValidateIdentifier(segments[index], "Script Namespace segment");
            }
        }

        private static void ValidateIdentifier(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !string.Equals(value, value.Trim(), StringComparison.Ordinal) ||
                Keywords.Contains(value) ||
                (!char.IsLetter(value[0]) && value[0] != '_'))
            {
                throw new InvalidOperationException(
                    $"{label} '{value}' is not a valid C# identifier.");
            }

            for (int index = 1; index < value.Length; index++)
            {
                if (!char.IsLetterOrDigit(value[index]) &&
                    value[index] != '_')
                {
                    throw new InvalidOperationException(
                        $"{label} '{value}' is not a valid C# identifier.");
                }
            }
        }

        private static void CompleteWithoutGeneratedScripts(UINavigationPopupAuthoringDraft draft)
        {
            UINavigationPopupAuthoringResult result =
                UINavigationPopupAuthoringService.Execute(
                    new UINavigationPopupAuthoringRequest(
                        UINavigationPopupAuthoringMode.NavigationOnly,
                        draft.Catalog,
                        draft.PopupName,
                        draft.Route,
                        draft.PrefabPath,
                        draft.Address,
                        draft.Group,
                        typeof(UnityUINavigationPopup),
                        null,
                        null,
                        draft.TransitionType,
                        draft.LoadPolicy,
                        draft.PreloadMode));

            Selection.activeObject = result.Prefab;
            EditorGUIUtility.PingObject(result.Prefab);
            Debug.Log(
                $"Created navigation-only popup '{result.Prefab.name}' " +
                $"with route '{result.Route}'.");

            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Create UI Popup",
                    $"Created '{result.Prefab.name}' with route " +
                    $"'{result.Route}'.",
                    "OK");
            }
        }

        private static Type RequireMvpType(string typeName)
        {
            return Type.GetType(typeName, false)
                ?? throw new InvalidOperationException(
                    "MVP popup authoring requires " +
                    "com.unityarchitect.mvp. Import that package into this " +
                    "project before creating this popup.");
        }

        [Serializable]
        private sealed class PendingData
        {
            public int Mode;
            public string CatalogGuid;
            public string PopupName;
            public string Route;
            public string ScriptNamespace;
            public string[] ScriptClassNames;
            public string[] ScriptPaths;
            public string[] ScriptGuids;
            public string[] CreatedScriptFolders;
            public string PrefabPath;
            public string Address;
            public string GroupGuid;
            public string TransitionTypeName;
            public int LoadPolicy;
            public int PreloadMode;
            public bool Blocked;
        }
    }
}
