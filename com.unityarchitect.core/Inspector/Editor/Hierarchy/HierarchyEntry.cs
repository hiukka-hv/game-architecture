using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector.Editor
{
    /// <summary>What the decoration needs to know about one GameObject, captured once per hierarchy change.</summary>
    internal sealed class HierarchyEntry
    {
        private const int MaximumIcons = 4;
        private const string ArchitectureNamespace = "UnityArchitect.";

        private HierarchyEntry()
        {
        }

        public string Header { get; private set; }
        public int MissingScripts { get; private set; }
        public bool IsArchitecture { get; private set; }
        public List<GUIContent> Icons { get; } = new List<GUIContent>();

        public static HierarchyEntry Capture(GameObject target)
        {
            HierarchyEntry entry = new HierarchyEntry
            {
                Header = ParseHeader(target.name),
                MissingScripts = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(target)
            };

            foreach (Component component in target.GetComponents<Component>())
            {
                if (component == null || component is Transform)
                {
                    continue;
                }

                entry.Add(component);
            }

            return entry;
        }

        /// <summary>Returns the title of a header object named like "--- Systems ---", or null.</summary>
        internal static string ParseHeader(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("--", StringComparison.Ordinal))
            {
                return null;
            }

            string title = name.Trim('-', ' ', '=');
            return title.Length == 0 ? null : title;
        }

        private void Add(Component component)
        {
            Type type = component.GetType();
            IsArchitecture |= type.Namespace != null &&
                type.Namespace.StartsWith(ArchitectureNamespace, StringComparison.Ordinal);
            if (Icons.Count >= MaximumIcons)
            {
                return;
            }

            Texture icon = EditorGUIUtility.ObjectContent(component, type).image;
            if (icon != null)
            {
                Icons.Add(new GUIContent(icon, ObjectNames.NicifyVariableName(type.Name)));
            }
        }
    }
}
