using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEditor.Compilation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    internal static partial class ScriptableAssetCreationUtility
    {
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
                   GetPlayerAssemblyNames().Contains(type.Assembly.GetName().Name);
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
    }
}
