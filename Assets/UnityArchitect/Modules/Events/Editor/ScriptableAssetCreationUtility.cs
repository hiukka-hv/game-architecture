using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEditor.Compilation;
using UnityEngine;
using Object = UnityEngine.Object;

[assembly: InternalsVisibleTo(
    "UnityArchitect.Platforms.Unity.Events.Tests")]

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [InitializeOnLoad]
    internal static class ScriptableAssetCreationUtility
    {
        private static readonly Dictionary<Type, Type[]> TypeCacheByBase =
            new Dictionary<Type, Type[]>();
        private static readonly HashSet<Type> PendingTypeDiscovery =
            new HashSet<Type>();
        private static HashSet<string> _playerAssemblyNames;
        private static bool _typeRefreshScheduled;

        internal static int TypeDiscoveryCount { get; private set; }

        static ScriptableAssetCreationUtility()
        {
            ScheduleTypeRefresh();
        }

        public static Type ResolveFieldAssetType(FieldInfo field)
        {
            if (field == null)
            {
                return null;
            }

            Type type = field.FieldType;
            if (type.IsArray)
            {
                return type.GetElementType();
            }

            if (type.IsGenericType &&
                typeof(IList).IsAssignableFrom(type))
            {
                Type[] arguments = type.GetGenericArguments();
                return arguments.Length == 1 ? arguments[0] : null;
            }

            return type;
        }

        public static Type ResolveReferenceVariableType(
            Type referenceType)
        {
            Type current = referenceType;

            while (current != null && current != typeof(object))
            {
                if (current.IsGenericType &&
                    current.GetGenericTypeDefinition() ==
                    typeof(ScriptableReference<,>))
                {
                    return current.GetGenericArguments()[1];
                }

                current = current.BaseType;
            }

            return null;
        }

        public static bool CanMutate(SerializedProperty property)
        {
            return property != null &&
                   property.propertyType ==
                   SerializedPropertyType.ObjectReference &&
                   property.objectReferenceValue == null &&
                   !property.serializedObject.isEditingMultipleObjects &&
                   !EditorApplication.isPlayingOrWillChangePlaymode &&
                   !EditorApplication.isCompiling &&
                   !EditorApplication.isUpdating;
        }

        public static bool HasCreatableType(Type fieldType)
        {
            return GetCreatableTypes(fieldType).Length > 0;
        }

        public static bool TryHasCreatableType(
            Type fieldType,
            out bool hasCreatableType)
        {
            if (fieldType == null ||
                !typeof(ScriptableObject).IsAssignableFrom(fieldType))
            {
                hasCreatableType = false;
                return true;
            }

            if (TypeCacheByBase.TryGetValue(
                    fieldType,
                    out Type[] cached))
            {
                hasCreatableType = cached.Length > 0;
                return true;
            }

            PendingTypeDiscovery.Add(fieldType);
            ScheduleTypeRefresh();
            hasCreatableType = false;
            return false;
        }

        public static void ShowCreateWorkflow(
            SerializedProperty property,
            Type fieldType)
        {
            if (!CanMutate(property))
            {
                return;
            }

            Type[] types = GetCreatableTypes(fieldType);
            if (types.Length == 0)
            {
                return;
            }

            Object target = property.serializedObject.targetObject;
            string propertyPath = property.propertyPath;
            string displayName = property.displayName;
            property.serializedObject.ApplyModifiedProperties();
            CreationTarget destination = new CreationTarget(target, propertyPath, fieldType);
            string suggestedName = GetSuggestedAssetName(
                displayName,
                types.Length == 1 ? types[0] : fieldType);
            string defaultFolder = ResolveDefaultFolder(target);

            if (types.Length == 1)
            {
                CreateAndAssign(
                    destination,
                    types[0],
                    suggestedName,
                    defaultFolder);
                return;
            }

            var menu = new GenericMenu();
            for (int index = 0; index < types.Length; index++)
            {
                Type assetType = types[index];
                menu.AddItem(
                    new GUIContent(GetTypeDisplayName(assetType)),
                    false,
                    () => CreateAndAssign(
                        destination,
                        assetType,
                        GetSuggestedAssetName(
                            displayName,
                            assetType),
                        defaultFolder));
            }

            menu.ShowAsContext();
        }

        internal static string ResolveDefaultFolder(Object target)
        {
            string scriptPath = ResolveScriptPath(target);
            if (TryGetUserContentFolder(scriptPath, out string folder))
            {
                return folder;
            }

            string targetPath = AssetDatabase.GetAssetPath(target);
            if (TryGetUserContentFolder(targetPath, out folder))
            {
                return folder;
            }

            string selectionPath =
                AssetDatabase.GetAssetPath(Selection.activeObject);
            if (AssetDatabase.IsValidFolder(selectionPath) &&
                IsUserContentPath(selectionPath))
            {
                return NormalizePath(selectionPath);
            }

            if (TryGetUserContentFolder(selectionPath, out folder))
            {
                return folder;
            }

            return "Assets";
        }

        internal static string GetSuggestedAssetName(
            string propertyDisplayName,
            Type assetType)
        {
            string value = propertyDisplayName;
            if (string.IsNullOrWhiteSpace(value) ||
                value.StartsWith("Element ", StringComparison.Ordinal))
            {
                value = assetType == null
                    ? "New Scriptable Asset"
                    : ObjectNames.NicifyVariableName(assetType.Name);
            }

            return value.Trim();
        }

        internal static Type[] GetCreatableTypes(Type fieldType)
        {
            if (fieldType == null ||
                !typeof(ScriptableObject).IsAssignableFrom(fieldType))
            {
                return Array.Empty<Type>();
            }

            if (TypeCacheByBase.TryGetValue(
                    fieldType,
                    out Type[] cached))
            {
                return cached;
            }

            cached = DiscoverCreatableTypes(fieldType);
            TypeCacheByBase[fieldType] = cached;
            TypeDiscoveryCount++;
            return cached;
        }

        private static Type[] DiscoverCreatableTypes(Type fieldType)
        {
            if (IsCreatable(fieldType))
            {
                return new[] { fieldType };
            }

            var types = new List<Type>();
            foreach (Type type in
                     UnityEditor.TypeCache.GetTypesDerivedFrom(fieldType))
            {
                if (IsCreatable(type))
                {
                    types.Add(type);
                }
            }

            types.Sort(
                (left, right) => string.Compare(
                    GetTypeDisplayName(left),
                    GetTypeDisplayName(right),
                    StringComparison.Ordinal));
            return types.ToArray();
        }

        private static void ScheduleTypeRefresh()
        {
            if (_typeRefreshScheduled)
            {
                return;
            }

            _typeRefreshScheduled = true;
            EditorApplication.delayCall += RefreshPendingTypes;
        }

        private static void RefreshPendingTypes()
        {
            EditorApplication.delayCall -= RefreshPendingTypes;
            _typeRefreshScheduled = false;

            if (EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                ScheduleTypeRefresh();
                return;
            }

            GetPlayerAssemblyNames();
            if (PendingTypeDiscovery.Count == 0)
            {
                return;
            }

            foreach (Type fieldType in PendingTypeDiscovery)
            {
                if (fieldType == null ||
                    TypeCacheByBase.ContainsKey(fieldType))
                {
                    continue;
                }

                TypeCacheByBase[fieldType] =
                    DiscoverCreatableTypes(fieldType);
                TypeDiscoveryCount++;
            }

            PendingTypeDiscovery.Clear();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        private static bool IsCreatable(Type type)
        {
            return type != null &&
                   typeof(ScriptableObject).IsAssignableFrom(type) &&
                   !type.IsAbstract &&
                   !type.ContainsGenericParameters &&
                   (type.IsPublic || type.IsNestedPublic) &&
                   GetPlayerAssemblyNames().Contains(
                       type.Assembly.GetName().Name);
        }

        private static HashSet<string> GetPlayerAssemblyNames()
        {
            if (_playerAssemblyNames != null)
            {
                return _playerAssemblyNames;
            }

            var names = new HashSet<string>(StringComparer.Ordinal);
            UnityEditor.Compilation.Assembly[] assemblies =
                CompilationPipeline.GetAssemblies(AssembliesType.Player);

            for (int index = 0; index < assemblies.Length; index++)
            {
                names.Add(assemblies[index].name);
            }

            _playerAssemblyNames = names;
            return _playerAssemblyNames;
        }

        private static string ResolveScriptPath(Object target)
        {
            MonoScript script = null;

            if (target is MonoBehaviour behaviour)
            {
                script = MonoScript.FromMonoBehaviour(behaviour);
            }
            else if (target is ScriptableObject scriptableObject)
            {
                script = MonoScript.FromScriptableObject(scriptableObject);
            }

            return script == null
                ? string.Empty
                : AssetDatabase.GetAssetPath(script);
        }

        private static bool TryGetUserContentFolder(
            string path,
            out string folder)
        {
            folder = string.Empty;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string normalized = NormalizePath(path);
            if (AssetDatabase.IsValidFolder(normalized))
            {
                if (!IsUserContentPath(normalized))
                {
                    return false;
                }

                folder = normalized;
                return true;
            }

            string directory = NormalizePath(
                Path.GetDirectoryName(normalized));
            if (!AssetDatabase.IsValidFolder(directory) ||
                !IsUserContentPath(directory))
            {
                return false;
            }

            folder = directory;
            return true;
        }

        internal static bool IsUserContentPath(string path)
        {
            string normalized = NormalizePath(path);
            return (string.Equals(
                        normalized,
                        "Assets",
                        StringComparison.Ordinal) ||
                    normalized.StartsWith(
                        "Assets/",
                        StringComparison.Ordinal)) &&
                   !normalized.StartsWith(
                       "Assets/UnityArchitect",
                       StringComparison.Ordinal);
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? string.Empty
                : path.Replace('\\', '/').TrimEnd('/');
        }

        private static string GetTypeDisplayName(Type type)
        {
            return ObjectNames.NicifyVariableName(type.Name);
        }

        private static void CreateAndAssign(
            CreationTarget destination,
            Type assetType,
            string suggestedName,
            string defaultFolder)
        {
            if (!destination.CanAssign(assetType))
            {
                ShowChangedTarget();
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                $"Create {GetTypeDisplayName(assetType)}",
                suggestedName,
                "asset",
                "Choose where to save the Scriptable asset.",
                defaultFolder);

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            if (!destination.CanAssign(assetType))
            {
                ShowChangedTarget();
                return;
            }
            path = NormalizePath(path);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                path.StartsWith(
                    "Assets/UnityArchitect/",
                    StringComparison.Ordinal) ||
                !string.IsNullOrEmpty(
                    AssetDatabase.AssetPathToGUID(path)))
            {
                EditorUtility.DisplayDialog(
                    "Cannot Create Asset",
                    "Choose an unused path under the project's Assets " +
                    "folder, outside Assets/UnityArchitect.",
                    "OK");
                return;
            }

            ScriptableObject asset =
                ScriptableObject.CreateInstance(assetType);
            asset.name = Path.GetFileNameWithoutExtension(path);

            try
            {
                AssetDatabase.CreateAsset(asset, path);
            }
            catch
            {
                Object.DestroyImmediate(asset);
                throw;
            }

            Undo.RegisterCreatedObjectUndo(
                asset,
                $"Create {GetTypeDisplayName(assetType)}");

            if (!destination.TryAssign(asset))
            {
                EditorUtility.DisplayDialog("Asset Not Assigned",
                    "The target changed. The created asset is kept at the chosen path. " +
                    "Assign it manually or undo its creation.", "OK");
            }
            AssetDatabase.SaveAssetIfDirty(asset);
            EditorGUIUtility.PingObject(asset);
        }

        private static void ShowChangedTarget()
        {
            EditorUtility.DisplayDialog("Target Changed",
                "The target or Editor state changed. Reopen Create to try again.", "OK");
        }

        internal sealed class CreationTarget
        {
            private readonly Object _target;
            private readonly string _path;
            private readonly Type _fieldType;
            private readonly EditorUiSelectionSnapshot _snapshot;

            internal CreationTarget(Object target, string path, Type fieldType)
            {
                _target = target;
                _path = path;
                _fieldType = fieldType;
                _snapshot = new EditorUiSelectionSnapshot(target);
            }

            internal bool CanAssign(Type assetType)
            {
                if (_target == null || !_snapshot.IsCurrent() || assetType == null ||
                    _fieldType == null || !_fieldType.IsAssignableFrom(assetType))
                {
                    return false;
                }
                using (SerializedObject serialized = new SerializedObject(_target))
                {
                    SerializedProperty property = serialized.FindProperty(_path);
                    return CanMutate(property);
                }
            }

            internal bool TryAssign(ScriptableObject asset)
            {
                if (asset == null || !CanAssign(asset.GetType()))
                {
                    return false;
                }
                using (SerializedObject serialized = new SerializedObject(_target))
                {
                    serialized.FindProperty(_path).objectReferenceValue = asset;
                    serialized.ApplyModifiedProperties();
                }
                EditorUtility.SetDirty(_target);
                return true;
            }
        }
    }
}
