using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>One field that holds a reference, or one reference that no longer resolves.</summary>
    internal readonly struct ReferenceSite
    {
        public ReferenceSite(string assetPath, UnityEngine.Object owner, string field)
        {
            AssetPath = assetPath;
            Owner = owner;
            Field = field;
        }

        public string AssetPath { get; }
        public UnityEngine.Object Owner { get; }
        public string Field { get; }

        public string Label
        {
            get
            {
                if (Owner is Component component)
                {
                    return Hierarchy(component.transform) + "  ›  " +
                        ObjectNames.NicifyVariableName(component.GetType().Name) + "  ›  " + Field;
                }

                return (Owner != null ? Owner.name : "Missing script") + "  ›  " + Field;
            }
        }

        private static string Hierarchy(Transform transform)
        {
            string path = transform.name;
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }
    }

    /// <summary>
    /// Finds the fields behind a dependency, and references that point at nothing. Prefabs and assets are read from
    /// disk; scenes are inspected only while they are already open, so looking never changes the Editor's scenes.
    /// </summary>
    internal static class ReferenceLocator
    {
        public static List<ReferenceSite> Find(string userPath, string targetPath)
        {
            List<ReferenceSite> sites = new List<ReferenceSite>();
            Visit(userPath, (owner, property) =>
            {
                UnityEngine.Object value = property.objectReferenceValue;
                if (value != null && AssetDatabase.GetAssetPath(value) == targetPath)
                {
                    sites.Add(new ReferenceSite(userPath, owner, property.propertyPath));
                }
            }, null);
            return sites;
        }

        public static void CollectMissing(string path, List<ReferenceSite> sites)
        {
            Visit(path, (owner, property) =>
            {
                if (property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                {
                    sites.Add(new ReferenceSite(path, owner, property.propertyPath));
                }
            }, owner => sites.Add(new ReferenceSite(path, owner, "missing script")));
        }

        public static bool CanInspect(string path)
        {
            return !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || SceneManager.GetSceneByPath(path).isLoaded;
        }

        private static void Visit(
            string path, Action<UnityEngine.Object, SerializedProperty> reference, Action<UnityEngine.Object> missingScript)
        {
            if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
            {
                Scene scene = SceneManager.GetSceneByPath(path);
                if (scene.isLoaded)
                {
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        VisitHierarchy(root, reference, missingScript);
                    }
                }

                return;
            }

            if (AssetDatabase.LoadMainAssetAtPath(path) is GameObject prefab)
            {
                VisitHierarchy(prefab, reference, missingScript);
                return;
            }

            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset != null)
                {
                    VisitFields(asset, reference);
                }
            }
        }

        private static void VisitHierarchy(
            GameObject root, Action<UnityEngine.Object, SerializedProperty> reference, Action<UnityEngine.Object> missingScript)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (Component component in child.GetComponents<Component>())
                {
                    if (component == null)
                    {
                        missingScript?.Invoke(child);
                        continue;
                    }

                    VisitFields(component, reference);
                }
            }
        }

        private static void VisitFields(UnityEngine.Object owner, Action<UnityEngine.Object, SerializedProperty> reference)
        {
            using (SerializedObject serialized = new SerializedObject(owner))
            {
                SerializedProperty property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        reference(owner, property);
                    }
                }
            }
        }
    }
}
