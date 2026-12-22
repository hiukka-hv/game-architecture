using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityArchitect.Platforms.Unity.Automation.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    internal static class UGuiPrefabOperations
    {
        private static readonly string[] RectFields =
            { "anchorMin", "anchorMax", "pivot", "anchoredPosition", "sizeDelta" };

        public static string Apply(GameObject root, UGuiPrefabOperation operation, string prefabPath)
        {
            if (operation == null || string.IsNullOrEmpty(operation.op))
            {
                return "Each operation needs an op.";
            }

            switch (operation.op)
            {
                case "add": return Add(root, operation);
                case "instance": return Instance(root, operation, prefabPath);
                case "remove": return Remove(root, operation);
                case "rename": return Rename(root, operation);
                case "move": return Move(root, operation);
                case "rect": return Rect(root, operation);
                case "component": return AddComponent(root, operation);
                case "set": return Set(root, operation);
                default:
                    return $"Unknown op '{operation.op}'; use add, instance, remove, rename, move, rect, component " +
                           "or set.";
            }
        }

        private static string Add(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFind(root, operation.path, out Transform parent, out string problem) ||
                !ValidName(operation.name, out problem))
            {
                return problem;
            }

            var child = parent is RectTransform
                ? new GameObject(operation.name, typeof(RectTransform))
                : new GameObject(operation.name);
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            return Place(child.transform, operation.index);
        }

        private static string Instance(GameObject root, UGuiPrefabOperation operation, string prefabPath)
        {
            if (!TryFind(root, operation.path, out Transform parent, out string problem))
            {
                return problem;
            }

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(operation.source);
            if (source == null)
            {
                return $"No prefab at '{operation.source}' to nest.";
            }

            if (operation.source == prefabPath)
            {
                return $"'{prefabPath}' cannot hold an instance of itself.";
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            if (!string.IsNullOrEmpty(operation.name))
            {
                if (!ValidName(operation.name, out problem))
                {
                    return problem;
                }

                problem = Write(instance, new[] { new UnityAutomationPropertyValue { property = "m_Name",
                    value = operation.name } }, root);
                if (problem != null)
                {
                    return problem;
                }
            }

            return Place(instance.transform, operation.index);
        }

        private static string Remove(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFindChild(root, operation.path, out Transform target, out string problem))
            {
                return problem;
            }

            if (InsideNestedPrefab(target.gameObject))
            {
                return $"'{operation.path}' belongs to a nested prefab; deactivate it with set m_IsActive or change " +
                       "that prefab.";
            }

            Object.DestroyImmediate(target.gameObject);
            return null;
        }

        private static string Rename(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFindChild(root, operation.path, out Transform target, out string problem) ||
                !ValidName(operation.name, out problem))
            {
                return problem;
            }

            if (InsideNestedPrefab(target.gameObject))
            {
                return $"'{operation.path}' belongs to a nested prefab; rename it in that prefab.";
            }

            target.name = operation.name;
            return null;
        }

        private static string Move(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFindChild(root, operation.path, out Transform target, out string problem))
            {
                return problem;
            }

            Transform parent = target.parent;
            if (operation.parent != null && !TryFind(root, operation.parent, out parent, out problem))
            {
                return problem;
            }

            if (parent == target || parent.IsChildOf(target))
            {
                return $"'{operation.path}' cannot move under itself.";
            }

            if (InsideNestedPrefab(target.gameObject))
            {
                return $"'{operation.path}' belongs to a nested prefab; move it in that prefab.";
            }

            target.SetParent(parent, false);
            return Place(target, operation.index);
        }

        private static string Rect(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFind(root, operation.path, out Transform target, out string problem))
            {
                return problem;
            }

            if (!(target is RectTransform rect))
            {
                return $"'{operation.path}' has no RectTransform.";
            }

            string[] given = { operation.anchorMin, operation.anchorMax, operation.pivot, operation.anchoredPosition,
                operation.sizeDelta };
            var values = new List<UnityAutomationPropertyValue>();
            for (int field = 0; field < RectFields.Length; field++)
            {
                if (!string.IsNullOrEmpty(given[field]))
                {
                    values.Add(new UnityAutomationPropertyValue { property = "m_" + Capital(RectFields[field]),
                        value = given[field] });
                }
            }

            return values.Count == 0
                ? $"rect on '{operation.path}' gives none of {string.Join(", ", RectFields)}."
                : Write(rect, values.ToArray(), root);
        }

        private static string AddComponent(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFind(root, operation.path, out Transform target, out string problem) ||
                !TryFindType(operation.component, out Type type, out problem))
            {
                return problem;
            }

            return target.gameObject.AddComponent(type) == null
                ? $"'{operation.path}' cannot take a {type.Name}; it may already have one or a conflicting component."
                : null;
        }

        private static string Set(GameObject root, UGuiPrefabOperation operation)
        {
            if (!TryFind(root, operation.path, out Transform target, out string problem))
            {
                return problem;
            }

            Object owner = target.gameObject;
            if (!string.IsNullOrEmpty(operation.component) && operation.component != nameof(GameObject))
            {
                owner = target.GetComponents<Component>()
                    .FirstOrDefault(part => part != null && Matches(part.GetType(), operation.component));
                if (owner == null)
                {
                    return $"'{operation.path}' has no {operation.component}.";
                }
            }

            return operation.values == null || operation.values.Length == 0
                ? $"set on '{operation.path}' gives no values."
                : Write(owner, operation.values, root);
        }

        private static string Write(Object owner, UnityAutomationPropertyValue[] values, GameObject root)
        {
            using var serialized = new SerializedObject(owner);
            string problem = UnityAutomationPropertyWriter.Write(serialized, values,
                (path, typeName) => FindLocal(root, path, typeName));
            if (problem == null)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return problem;
        }

        private static Object FindLocal(GameObject root, string path, string typeName)
        {
            Transform target = Find(root, path);
            if (target == null)
            {
                return null;
            }

            return typeName == nameof(GameObject) || typeName == nameof(Object)
                ? target.gameObject
                : target.GetComponents<Component>().FirstOrDefault(part =>
                    part != null && IsKind(part.GetType(), typeName));
        }

        private static bool TryFind(GameObject root, string path, out Transform target, out string problem)
        {
            target = Find(root, path);
            problem = target == null ? $"'{root.name}' has no child '{path}'." : null;
            return target != null;
        }

        private static Transform Find(GameObject root, string path)
        {
            if (string.IsNullOrEmpty(path) || path == "." || path == root.name)
            {
                return root.transform;
            }

            string prefix = root.name + "/";
            Transform target = root.transform.Find(path);
            return target == null && path.StartsWith(prefix, StringComparison.Ordinal)
                ? root.transform.Find(path.Substring(prefix.Length))
                : target;
        }

        private static bool TryFindChild(GameObject root, string path, out Transform target, out string problem)
        {
            if (string.IsNullOrEmpty(path) || path == "." || path == root.name)
            {
                target = null;
                problem = "This op needs the path of a child; the root keeps the file's name.";
                return false;
            }

            return TryFind(root, path, out target, out problem);
        }

        private static bool TryFindType(string name, out Type type, out string problem)
        {
            List<Type> matches = TypeCache.GetTypesDerivedFrom<Component>()
                .Where(candidate => !candidate.IsAbstract && Matches(candidate, name))
                .ToList();
            type = matches.Count == 1 ? matches[0] : null;
            problem = matches.Count == 1 ? null
                : matches.Count == 0 ? $"No compiled component named '{name}'."
                : $"Several components are named '{name}'; give the full name.";
            return type != null;
        }

        private static bool IsKind(Type type, string typeName)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                if (current.Name == typeName)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Matches(Type type, string name) =>
            !string.IsNullOrEmpty(name) && (type.FullName == name || type.Name == name);

        private static bool ValidName(string name, out string problem)
        {
            bool valid = !string.IsNullOrEmpty(name) && char.IsUpper(name[0]) && name.All(char.IsLetterOrDigit);
            problem = valid ? null : $"D29: '{name}' is not a PascalCase name of its role.";
            return valid;
        }

        private static bool InsideNestedPrefab(GameObject target) =>
            PrefabUtility.IsPartOfPrefabInstance(target) &&
            PrefabUtility.GetOutermostPrefabInstanceRoot(target) != target;

        private static string Place(Transform target, string index)
        {
            if (string.IsNullOrEmpty(index))
            {
                target.SetAsLastSibling();
                return null;
            }

            if (!int.TryParse(index, NumberStyles.Integer, CultureInfo.InvariantCulture, out int position) ||
                position < 0)
            {
                return $"index '{index}' is not a position from 0.";
            }

            target.SetSiblingIndex(position);
            return null;
        }

        private static string Capital(string name) => char.ToUpperInvariant(name[0]) + name.Substring(1);
    }
}
