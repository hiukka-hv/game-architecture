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
    internal sealed class UINavigationPopupAuthoringDraft
    {
        public UINavigationPopupAuthoringMode Mode { get; }
        public UINavigationCatalog Catalog { get; }
        public string PopupName { get; }
        public string Route { get; }
        public string ScriptClassName { get; }
        public string ScriptNamespace { get; }
        public string ScriptPath { get; }
        public string CodePrefix { get; }
        public string ScriptsFolder { get; }
        public string PrefabPath { get; }
        public string Address { get; }
        public AddressableAssetGroup Group { get; }
        public Type TransitionType { get; }
        public UINavigationLoadPolicy LoadPolicy { get; }
        public UINavigationPreloadMode PreloadMode { get; }

        public UINavigationPopupAuthoringDraft(
            UINavigationPopupAuthoringMode mode,
            UINavigationCatalog catalog,
            string popupName,
            string route,
            string scriptClassName,
            string scriptNamespace,
            string scriptPath,
            string codePrefix,
            string scriptsFolder,
            string prefabPath,
            string address,
            AddressableAssetGroup group,
            Type transitionType,
            UINavigationLoadPolicy loadPolicy,
            UINavigationPreloadMode preloadMode)
        {
            Mode = mode;
            Catalog = catalog;
            PopupName = popupName;
            Route = route;
            ScriptClassName = scriptClassName;
            ScriptNamespace = scriptNamespace;
            ScriptPath = scriptPath;
            CodePrefix = codePrefix;
            ScriptsFolder = scriptsFolder;
            PrefabPath = prefabPath;
            Address = address;
            Group = group;
            TransitionType = transitionType;
            LoadPolicy = loadPolicy;
            PreloadMode = preloadMode;
        }
    }

    [InitializeOnLoad]
    internal static class UINavigationPopupAuthoringCoordinator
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

            if (!Enum.IsDefined(
                    typeof(UINavigationPopupAuthoringMode),
                    draft.Mode))
            {
                throw new InvalidOperationException(
                    "Popup Architecture selection is invalid.");
            }

            if (draft.Mode == UINavigationPopupAuthoringMode.NavigationOnly)
            {
                CompleteWithoutGeneratedScripts(draft);
                return;
            }

            string[] scriptPaths;
            string[] scriptClassNames;

            if (draft.Mode == UINavigationPopupAuthoringMode.Mvp)
            {
                ValidateIdentifier(draft.CodePrefix, "Code Prefix");
                string scriptsFolder = NormalizeAssetFolder(
                    draft.ScriptsFolder,
                    "Scripts Folder");
                scriptClassNames = new[]
                {
                    draft.CodePrefix + "View",
                    draft.CodePrefix + "Presenter",
                    draft.CodePrefix + "PresenterBinder"
                };
                scriptPaths = new string[scriptClassNames.Length];

                for (int index = 0;
                     index < scriptClassNames.Length;
                     index++)
                {
                    scriptPaths[index] = NormalizeScriptPath(
                        scriptsFolder + "/" +
                        scriptClassNames[index] + ".cs",
                        scriptClassNames[index]);
                }
            }
            else
            {
                ValidateIdentifier(
                    draft.ScriptClassName,
                    "Target Class Name");
                scriptClassNames = new[] { draft.ScriptClassName };
                scriptPaths = new[]
                {
                    NormalizeScriptPath(
                        draft.ScriptPath,
                        draft.ScriptClassName)
                };
            }

            ValidateNamespace(draft.ScriptNamespace);

            for (int index = 0; index < scriptClassNames.Length; index++)
            {
                ValidateTypeIsNew(
                    draft.ScriptNamespace,
                    scriptClassNames[index]);
            }

            if (draft.Mode == UINavigationPopupAuthoringMode.Mvp)
            {
                _ = RequireMvpType(
                    "UnityArchitect.Platforms.Unity.MVP.IPresenterView, " +
                    "UnityArchitect.Platforms.Unity.MVP");
                _ = RequireMvpType(
                    "UnityArchitect.Platforms.Unity.MVP.PresenterBinder, " +
                    "UnityArchitect.Platforms.Unity.MVP");
                _ = RequireMvpType(
                    "UnityArchitect.Platforms.Unity.MVP.ViewRoot, " +
                    "UnityArchitect.Platforms.Unity.MVP");
            }

            UINavigationPopupAuthoringRequest preflight =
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
                    draft.PreloadMode);
            UINavigationPopupAuthoringService.Validate(preflight);

            string catalogPath = AssetDatabase.GetAssetPath(draft.Catalog);
            string groupPath = AssetDatabase.GetAssetPath(draft.Group);
            string catalogGuid = AssetDatabase.AssetPathToGUID(catalogPath);
            string groupGuid = AssetDatabase.AssetPathToGUID(groupPath);

            if (string.IsNullOrEmpty(catalogGuid) ||
                string.IsNullOrEmpty(groupGuid))
            {
                throw new InvalidOperationException(
                    "Catalog and Addressables Group must be saved assets.");
            }

            PendingData pending = new PendingData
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

            WritePending(pending);
            List<string> createdFolders = new List<string>();

            try
            {
                for (int index = 0; index < scriptPaths.Length; index++)
                {
                    EnsureAssetFolder(
                        GetFolder(scriptPaths[index]),
                        createdFolders);
                }

                pending.CreatedScriptFolders = createdFolders.ToArray();
                pending.ScriptGuids = new string[scriptPaths.Length];
                WritePending(pending);

                for (int index = 0; index < scriptPaths.Length; index++)
                {
                    string absolutePath =
                        ToAbsoluteProjectPath(scriptPaths[index]);
                    File.WriteAllText(
                        absolutePath,
                        BuildScriptSource(pending, index),
                        new UTF8Encoding(false));
                    AssetDatabase.ImportAsset(
                        scriptPaths[index],
                        ImportAssetOptions.ForceSynchronousImport);
                    pending.ScriptGuids[index] =
                        AssetDatabase.AssetPathToGUID(scriptPaths[index]);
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
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(
                    pending.ScriptPaths[index]);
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

        private static void Complete(
            PendingData pending,
            Type[] generatedTypes)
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
                AssetDatabase.LoadAssetAtPath<UINavigationCatalog>(
                    AssetDatabase.GUIDToAssetPath(pending.CatalogGuid));
            AddressableAssetGroup group =
                AssetDatabase.LoadAssetAtPath<AddressableAssetGroup>(
                    AssetDatabase.GUIDToAssetPath(pending.GroupGuid));
            Type transitionType = string.IsNullOrEmpty(
                pending.TransitionTypeName)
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

        private static string NormalizeScriptPath(
            string scriptPath,
            string className)
        {
            string normalized = (scriptPath ?? string.Empty)
                .Trim()
                .Replace('\\', '/');

            if (!normalized.EndsWith(
                    ".cs",
                    StringComparison.OrdinalIgnoreCase) ||
                (!string.Equals(normalized, "Assets", StringComparison.Ordinal) &&
                 !normalized.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                throw new InvalidOperationException(
                    "Script Path must be a .cs file below Assets.");
            }

            string absolutePath = ToAbsoluteProjectPath(normalized);
            string assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;

            if (!absolutePath.StartsWith(
                    assetsRoot,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    "Script Path cannot leave the project's Assets folder.");
            }

            normalized = "Assets/" + absolutePath
                .Substring(assetsRoot.Length)
                .Replace('\\', '/');

            if (!string.Equals(
                    Path.GetFileNameWithoutExtension(normalized),
                    className,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Script file name must match Script Class Name.");
            }

            if (File.Exists(absolutePath) ||
                AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(normalized) !=
                null)
            {
                throw new InvalidOperationException(
                    $"An asset already exists at '{normalized}'.");
            }

            return normalized;
        }

        private static void ValidateTypeIsNew(
            string scriptNamespace,
            string className)
        {
            string expectedName = string.IsNullOrWhiteSpace(scriptNamespace)
                ? className
                : scriptNamespace.Trim() + "." + className;

            foreach (Type type in TypeCache.GetTypesDerivedFrom<object>())
            {
                if (string.Equals(
                        type.FullName,
                        expectedName,
                        StringComparison.Ordinal))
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
                ValidateIdentifier(
                    segments[index],
                    "Script Namespace segment");
            }
        }

        private static void ValidateIdentifier(
            string value,
            string label)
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

        private static string BuildScriptSource(
            PendingData pending,
            int scriptIndex)
        {
            UINavigationPopupAuthoringMode mode =
                (UINavigationPopupAuthoringMode)pending.Mode;

            if (mode == UINavigationPopupAuthoringMode.CustomTarget)
            {
                return BuildCustomTargetSource(pending);
            }

            if (mode != UINavigationPopupAuthoringMode.Mvp ||
                pending.ScriptClassNames == null ||
                pending.ScriptClassNames.Length != 3)
            {
                throw new InvalidOperationException(
                    "Pending popup script generation state is invalid.");
            }

            switch (scriptIndex)
            {
                case 0:
                    return BuildMvpViewSource(pending);
                case 1:
                    return BuildMvpPresenterSource(pending);
                case 2:
                    return BuildMvpBinderSource(pending);
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(scriptIndex));
            }
        }

        private static string BuildCustomTargetSource(PendingData pending)
        {
            StringBuilder source = new StringBuilder();
            source.AppendLine(
                "using UnityArchitect.Platforms.Unity.UINavigation;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent)
                .Append("public sealed class ")
                .Append(pending.ScriptClassNames[0])
                .AppendLine(" : UnityUINavigationPopup");
            source.Append(indent).AppendLine("{");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string BuildMvpViewSource(PendingData pending)
        {
            string className = pending.ScriptClassNames[0];
            StringBuilder source = new StringBuilder();
            source.AppendLine("using UnityEngine;");
            source.AppendLine(
                "using UnityArchitect.Platforms.Unity.MVP;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent)
                .Append("public sealed class ")
                .Append(className)
                .AppendLine(" : MonoBehaviour, IPresenterView");
            source.Append(indent).AppendLine("{");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string BuildMvpPresenterSource(PendingData pending)
        {
            string viewName = pending.ScriptClassNames[0];
            string presenterName = pending.ScriptClassNames[1];
            StringBuilder source = new StringBuilder();
            source.AppendLine(
                "using UnityArchitect.Platforms.Unity.MVP;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent)
                .Append("public sealed class ")
                .Append(presenterName)
                .Append(" : Presenter<")
                .Append(viewName)
                .AppendLine(">");
            source.Append(indent).AppendLine("{");
            source.Append(indent).Append("    public ")
                .Append(presenterName).AppendLine("(");
            source.Append(indent).Append("        ")
                .Append(viewName).AppendLine(" view) : base(view)");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("    }");
            source.AppendLine();
            source.Append(indent).AppendLine(
                "    protected override void OnActivate()");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("    }");
            source.AppendLine();
            source.Append(indent).AppendLine(
                "    protected override void OnDeactivate()");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("    }");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string BuildMvpBinderSource(PendingData pending)
        {
            string viewName = pending.ScriptClassNames[0];
            string presenterName = pending.ScriptClassNames[1];
            string binderName = pending.ScriptClassNames[2];
            StringBuilder source = new StringBuilder();
            source.AppendLine("using System;");
            source.AppendLine("using UnityEngine;");
            source.AppendLine(
                "using UnityArchitect.Platforms.Unity.MVP;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent).Append("public sealed class ")
                .Append(binderName).AppendLine(" : PresenterBinder");
            source.Append(indent).AppendLine("{");
            source.Append(indent).AppendLine("    [SerializeField]");
            source.Append(indent).Append("    private ")
                .Append(viewName).AppendLine(" view;");
            source.AppendLine();
            source.Append(indent).AppendLine(
                "    protected override IPresenter CreatePresenter(");
            source.Append(indent).AppendLine(
                "        IServiceProvider serviceProvider)");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("        if (view == null)");
            source.Append(indent).AppendLine("        {");
            source.Append(indent).AppendLine(
                "            throw new InvalidOperationException(");
            source.Append(indent).AppendLine(
                "                \"Popup View is not assigned.\");");
            source.Append(indent).AppendLine("        }");
            source.AppendLine();
            source.Append(indent).Append("        return new ")
                .Append(presenterName).AppendLine("(view);");
            source.Append(indent).AppendLine("    }");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string AppendNamespaceOpen(
            StringBuilder source,
            PendingData pending)
        {
            if (string.IsNullOrEmpty(pending.ScriptNamespace))
            {
                return string.Empty;
            }

            source.Append("namespace ")
                .AppendLine(pending.ScriptNamespace);
            source.AppendLine("{");
            return "    ";
        }

        private static void AppendNamespaceClose(
            StringBuilder source,
            PendingData pending)
        {
            if (!string.IsNullOrEmpty(pending.ScriptNamespace))
            {
                source.AppendLine("}");
            }
        }

        private static void CompleteWithoutGeneratedScripts(
            UINavigationPopupAuthoringDraft draft)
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

        private static string NormalizeAssetFolder(
            string folder,
            string label)
        {
            string normalized = (folder ?? string.Empty)
                .Trim()
                .Replace('\\', '/')
                .TrimEnd('/');

            if (!string.Equals(
                    normalized,
                    "Assets",
                    StringComparison.Ordinal) &&
                !normalized.StartsWith(
                    "Assets/",
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"{label} must be Assets or a folder below Assets.");
            }

            string absolutePath = ToAbsoluteProjectPath(normalized);
            string assetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar);

            if (!string.Equals(
                    absolutePath,
                    assetsRoot,
                    StringComparison.OrdinalIgnoreCase) &&
                !absolutePath.StartsWith(
                    assetsRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    $"{label} cannot leave the project's Assets folder.");
            }

            return normalized;
        }

        private static void EnsureAssetFolder(
            string folder,
            List<string> createdFolders)
        {
            if (createdFolders == null)
            {
                throw new ArgumentNullException(nameof(createdFolders));
            }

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

        private static void DeleteGeneratedScripts(
            PendingData pending,
            bool requireMatchingGuid)
        {
            for (int index = 0;
                 index < (pending.ScriptPaths?.Length ?? 0);
                 index++)
            {
                string scriptPath = pending.ScriptPaths[index];
                string currentGuid =
                    AssetDatabase.AssetPathToGUID(scriptPath);
                string expectedGuid =
                    pending.ScriptGuids != null &&
                    index < pending.ScriptGuids.Length
                        ? pending.ScriptGuids[index]
                        : string.Empty;
                bool canDelete = !requireMatchingGuid ||
                                 (!string.IsNullOrEmpty(expectedGuid) &&
                                  string.Equals(
                                      currentGuid,
                                      expectedGuid,
                                      StringComparison.Ordinal));

                if (!canDelete)
                {
                    continue;
                }

                if (!AssetDatabase.DeleteAsset(scriptPath))
                {
                    string absolutePath =
                        ToAbsoluteProjectPath(scriptPath);

                    if (File.Exists(absolutePath))
                    {
                        File.Delete(absolutePath);
                    }
                }
            }
        }

        private static void DeleteEmptyCreatedFolders(string[] folders)
        {
            for (int index = (folders?.Length ?? 0) - 1;
                 index >= 0;
                 index--)
            {
                string folder = folders[index];

                if (!AssetDatabase.IsValidFolder(folder))
                {
                    continue;
                }

                string absolutePath = ToAbsoluteProjectPath(folder);

                if (Directory.Exists(absolutePath) &&
                    Directory.GetFileSystemEntries(absolutePath).Length == 0)
                {
                    AssetDatabase.DeleteAsset(folder);
                }
            }
        }

        private static string GetFolder(string assetPath)
        {
            int separator = assetPath.LastIndexOf('/');

            if (separator <= 0)
            {
                throw new InvalidOperationException(
                    "Script Path must be below the Assets folder.");
            }

            return assetPath.Substring(0, separator);
        }

        private static string ToAbsoluteProjectPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                ?.FullName ?? throw new InvalidOperationException(
                    "Unity project root is unavailable.");
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath));
        }

        private static bool TryReadPending(out PendingData pending)
        {
            string json = SessionState.GetString(PendingKey, string.Empty);

            if (string.IsNullOrEmpty(json))
            {
                pending = null;
                return false;
            }

            pending = JsonUtility.FromJson<PendingData>(json);
            return pending != null;
        }

        private static void WritePending(PendingData pending)
        {
            SessionState.SetString(
                PendingKey,
                JsonUtility.ToJson(pending));
        }

        private static void ClearPending()
        {
            SessionState.EraseString(PendingKey);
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
