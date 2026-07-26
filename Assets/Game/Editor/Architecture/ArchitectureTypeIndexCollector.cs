using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Game.Bootstrap;
using UnityArchitect.Core.Modules;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureTypeInfo
    {
        [SerializeField]
        private string fullName;

        [SerializeField]
        private string assembly;

        [SerializeField]
        private string sourcePath;

        [SerializeField]
        private string baseType;

        [SerializeField]
        private string[] interfaces;

        [SerializeField]
        private string[] categories;

        [SerializeField]
        private bool abstractType;

        public string FullName => fullName;

        public ArchitectureTypeInfo(
            Type type,
            string sourcePath,
            string[] interfaces,
            string[] categories)
        {
            fullName = type.FullName;
            assembly = type.Assembly.GetName().Name;
            this.sourcePath = sourcePath;
            baseType = type.BaseType?.FullName ?? string.Empty;
            this.interfaces = interfaces ?? Array.Empty<string>();
            this.categories = categories ?? Array.Empty<string>();
            abstractType = type.IsAbstract;
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            builder.Append(fullName);
            builder.Append('|');
            builder.Append(assembly);
            builder.Append('|');
            builder.Append(sourcePath);
            builder.Append('|');
            builder.Append(baseType);
            builder.Append('|');
            builder.Append(abstractType);

            AppendValues(builder, interfaces);
            AppendValues(builder, categories);
            builder.AppendLine();
        }

        private static void AppendValues(
            System.Text.StringBuilder builder,
            IReadOnlyList<string> values)
        {
            for (int index = 0; index < values.Count; index++)
            {
                builder.Append('|');
                builder.Append(values[index]);
            }
        }
    }

    internal static class ArchitectureTypeIndexCollector
    {
        private static readonly string[] SearchFolders =
        {
            "Assets/UnityArchitect",
            "Assets/Game"
        };

        public static ArchitectureTypeInfo[] Collect()
        {
            string[] guids =
                AssetDatabase.FindAssets("t:MonoScript", SearchFolders);
            Array.Sort(guids, StringComparer.Ordinal);

            List<ArchitectureTypeInfo> result =
                new List<ArchitectureTypeInfo>(guids.Length);
            HashSet<string> discoveredTypes =
                new HashSet<string>(StringComparer.Ordinal);

            for (int index = 0; index < guids.Length; index++)
            {
                string sourcePath =
                    AssetDatabase.GUIDToAssetPath(guids[index]);
                MonoScript script =
                    AssetDatabase.LoadAssetAtPath<MonoScript>(
                        sourcePath);
                Type type = script?.GetClass();

                if (type == null ||
                    string.IsNullOrEmpty(type.FullName) ||
                    !discoveredTypes.Add(type.FullName))
                {
                    continue;
                }

                result.Add(
                    new ArchitectureTypeInfo(
                        type,
                        sourcePath,
                        CollectInterfaces(type),
                        CollectCategories(type)));
            }

            result.Sort(
                (left, right) => string.Compare(
                    left.FullName,
                    right.FullName,
                    StringComparison.Ordinal));

            return result.ToArray();
        }

        private static string[] CollectInterfaces(Type type)
        {
            Type[] source = type.GetInterfaces();
            string[] result = new string[source.Length];

            for (int index = 0; index < source.Length; index++)
            {
                result[index] =
                    source[index].FullName ?? source[index].Name;
            }

            Array.Sort(result, StringComparer.Ordinal);
            return result;
        }

        private static string[] CollectCategories(Type type)
        {
            List<string> categories = new List<string>();

            AddCategory<IModule>(type, "Module", categories);
            AddCategory<GameFlowStep>(
                type,
                "GameFlowStep",
                categories);
            AddCategory<GameFlowCondition>(
                type,
                "GameFlowCondition",
                categories);
            AddCategory<GameFlowPhaseScope>(
                type,
                "GameFlowPhaseScope",
                categories);
            AddCategory<UnityApplicationInstaller>(
                type,
                "ApplicationInstaller",
                categories);
            AddCategory<GameFeatureInstaller>(
                type,
                "FeatureInstaller",
                categories);
            AddCategory<UnitySceneServiceInstaller>(
                type,
                "SceneServiceInstaller",
                categories);
            AddCategory<UnitySceneServiceScope>(
                type,
                "SceneServiceScope",
                categories);
            AddCategory<MonoBehaviour>(
                type,
                "MonoBehaviour",
                categories);
            AddCategory<ScriptableObject>(
                type,
                "ScriptableObject",
                categories);

            categories.Sort(StringComparer.Ordinal);
            return categories.ToArray();
        }

        private static void AddCategory<TBase>(
            Type type,
            string category,
            ICollection<string> categories)
        {
            if (typeof(TBase).IsAssignableFrom(type))
            {
                categories.Add(category);
            }
        }

    }
}
