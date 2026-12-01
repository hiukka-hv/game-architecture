using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static class UINavigationRouteMigrationUtility
    {
        public static Analysis Analyze(
            UINavigationLayer layer,
            string route)
        {
            Analysis analysis = new Analysis();

            if (string.IsNullOrEmpty(route))
            {
                return analysis;
            }

            HashSet<int> visited = new HashSet<int>();
            MonoBehaviour[] loadedBehaviours =
                Resources.FindObjectsOfTypeAll<MonoBehaviour>();

            for (int index = 0; index < loadedBehaviours.Length; index++)
            {
                AddObjectReferences(
                    loadedBehaviours[index],
                    layer,
                    route,
                    visited,
                    analysis);
            }

            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");

            for (int index = 0; index < prefabGuids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(
                    prefabGuids[index]);

                if (!IsEditableAssetPath(path))
                {
                    continue;
                }

                GameObject prefab =
                    AssetDatabase.LoadAssetAtPath<GameObject>(path);

                if (prefab == null)
                {
                    continue;
                }

                MonoBehaviour[] behaviours =
                    prefab.GetComponentsInChildren<MonoBehaviour>(true);

                for (int behaviourIndex = 0;
                     behaviourIndex < behaviours.Length;
                     behaviourIndex++)
                {
                    AddObjectReferences(
                        behaviours[behaviourIndex],
                        layer,
                        route,
                        visited,
                        analysis);
                }
            }

            string[] scriptableGuids =
                AssetDatabase.FindAssets("t:ScriptableObject");

            for (int index = 0; index < scriptableGuids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(
                    scriptableGuids[index]);

                if (!IsEditableAssetPath(path))
                {
                    continue;
                }

                UnityEngine.Object[] assets =
                    AssetDatabase.LoadAllAssetsAtPath(path);

                for (int assetIndex = 0;
                     assetIndex < assets.Length;
                     assetIndex++)
                {
                    if (assets[assetIndex] is ScriptableObject asset)
                    {
                        AddObjectReferences(
                            asset,
                            layer,
                            route,
                            visited,
                            analysis);
                    }
                }
            }

            FindTextReferences(route, analysis);
            return analysis;
        }

        public static void Apply(
            Analysis analysis,
            string oldRoute,
            string newRoute)
        {
            if (analysis == null)
            {
                throw new ArgumentNullException(nameof(analysis));
            }

            for (int index = 0;
                 index < analysis.SerializedReferences.Count;
                 index++)
            {
                SerializedReference reference =
                    analysis.SerializedReferences[index];

                if (reference.Owner == null)
                {
                    continue;
                }

                using (SerializedObject serializedObject =
                       new SerializedObject(reference.Owner))
                {
                    SerializedProperty property =
                        serializedObject.FindProperty(reference.PropertyPath);

                    if (property == null ||
                        property.propertyType !=
                        SerializedPropertyType.String ||
                        !string.Equals(
                            property.stringValue,
                            oldRoute,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Undo.RecordObject(
                        reference.Owner,
                        "Rename UI Navigation Route Reference");
                    property.stringValue = newRoute;
                    serializedObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(reference.Owner);
                }

                if (reference.Owner is Component component &&
                    component.gameObject.scene.IsValid())
                {
                    EditorSceneManager.MarkSceneDirty(
                        component.gameObject.scene);
                }
            }
        }

        private static void AddObjectReferences(
            UnityEngine.Object owner,
            UINavigationLayer layer,
            string route,
            HashSet<int> visited,
            Analysis analysis)
        {
            if (owner == null || !visited.Add(owner.GetInstanceID()) ||
                (owner.hideFlags & HideFlags.NotEditable) != 0)
            {
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(owner);

            if (!string.IsNullOrEmpty(assetPath) &&
                !IsEditableAssetPath(assetPath))
            {
                return;
            }

            try
            {
                using (SerializedObject serializedObject =
                       new SerializedObject(owner))
                {
                    SerializedProperty property = serializedObject.GetIterator();
                    bool enterChildren = true;

                    while (property.NextVisible(enterChildren))
                    {
                        enterChildren = false;

                        if (property.propertyType != SerializedPropertyType.String ||
                            !string.Equals(
                                property.stringValue,
                                route,
                                StringComparison.Ordinal) ||
                            !IsRouteReference(owner, property, layer))
                        {
                            continue;
                        }

                        analysis.SerializedReferences.Add(
                            new SerializedReference(
                                owner,
                                property.propertyPath,
                                BuildOwnerLabel(owner, property.propertyPath)));
                    }
                }
            }
            catch (ArgumentException)
            {
                return;
            }
        }

        private static bool IsRouteReference(
            UnityEngine.Object owner,
            SerializedProperty property,
            UINavigationLayer layer)
        {
            if (layer == UINavigationLayer.Screen &&
                owner is UnityUINavigationInstaller &&
                string.Equals(
                    property.propertyPath,
                    "initialScreenRoute",
                    StringComparison.Ordinal))
            {
                return true;
            }

            if (property.propertyPath.IndexOf('.') >= 0)
            {
                return false;
            }

            FieldInfo field = FindField(owner.GetType(), property.name);

            if (field == null)
            {
                return false;
            }

            return layer == UINavigationLayer.Screen
                ? field.IsDefined(typeof(ScreenRouteAttribute), true)
                : field.IsDefined(typeof(PopupRouteAttribute), true);
        }

        private static FieldInfo FindField(Type type, string name)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(
                    name,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly);

                if (field != null)
                {
                    return field;
                }

                type = type.BaseType;
            }

            return null;
        }

        private static void FindTextReferences(
            string route,
            Analysis analysis)
        {
            string projectRoot = Directory.GetParent(Application.dataPath)
                ?.FullName;

            if (string.IsNullOrEmpty(projectRoot))
            {
                return;
            }

            string[] codePaths = Directory.GetFiles(
                Application.dataPath,
                "*.cs",
                SearchOption.AllDirectories);

            for (int index = 0; index < codePaths.Length; index++)
            {
                if (File.ReadAllText(codePaths[index]).IndexOf(
                        route,
                        StringComparison.Ordinal) < 0)
                {
                    continue;
                }

                analysis.CodeReferences.Add(
                    ToAssetPath(projectRoot, codePaths[index]));
            }

            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene");

            for (int index = 0; index < sceneGuids.Length; index++)
            {
                string scenePath = AssetDatabase.GUIDToAssetPath(
                    sceneGuids[index]);

                if (!IsEditableAssetPath(scenePath) ||
                    SceneManager.GetSceneByPath(scenePath).isLoaded)
                {
                    continue;
                }

                string absolutePath = Path.Combine(projectRoot, scenePath);

                if (File.Exists(absolutePath) &&
                    File.ReadAllText(absolutePath).IndexOf(
                        route,
                        StringComparison.Ordinal) >= 0)
                {
                    analysis.UnloadedSceneReferences.Add(scenePath);
                }
            }
        }

        private static string BuildOwnerLabel(
            UnityEngine.Object owner,
            string propertyPath)
        {
            string assetPath = AssetDatabase.GetAssetPath(owner);

            if (owner is Component component &&
                component.gameObject.scene.IsValid())
            {
                assetPath = component.gameObject.scene.path;
            }

            return string.IsNullOrEmpty(assetPath)
                ? $"{owner.name}.{propertyPath}"
                : $"{assetPath}: {owner.name}.{propertyPath}";
        }

        private static bool IsEditableAssetPath(string path)
        {
            return !string.IsNullOrEmpty(path) &&
                   (string.Equals(path, "Assets", StringComparison.Ordinal) ||
                    path.StartsWith("Assets/", StringComparison.Ordinal));
        }

        private static string ToAssetPath(
            string projectRoot,
            string absolutePath)
        {
            return absolutePath.Substring(projectRoot.Length)
                .TrimStart(
                    Path.DirectorySeparatorChar,
                    Path.AltDirectorySeparatorChar)
                .Replace('\\', '/');
        }

        internal sealed class Analysis
        {
            public List<SerializedReference> SerializedReferences { get; } =
                new List<SerializedReference>();
            public List<string> CodeReferences { get; } =
                new List<string>();
            public List<string> UnloadedSceneReferences { get; } =
                new List<string>();
        }

        internal readonly struct SerializedReference
        {
            public UnityEngine.Object Owner { get; }
            public string PropertyPath { get; }
            public string Label { get; }

            public SerializedReference(
                UnityEngine.Object owner,
                string propertyPath,
                string label)
            {
                Owner = owner;
                PropertyPath = propertyPath;
                Label = label;
            }
        }
    }
}
