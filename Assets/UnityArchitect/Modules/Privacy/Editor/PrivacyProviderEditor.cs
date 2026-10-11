using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    [CustomEditor(typeof(UnityPrivacyConsentProviderFactoryAsset), true)]
    public sealed class PrivacyProviderEditor : UnityEditor.Editor
    {
        private readonly HashSet<string> _purposeFields = new HashSet<string>();
        private PrivacyConsentCatalog _catalog;
        private string _selectionError;

        // The Manager owns this context; standalone inspection explicitly selects a catalog.
        public PrivacyConfiguration Configuration { get; set; }

        private void OnEnable()
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                foreach (FieldInfo field in type.GetFields(
                             BindingFlags.Instance | BindingFlags.Public |
                             BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsDefined(typeof(PrivacyPurposeIdAttribute), false))
                    {
                        _purposeFields.Add(field.Name);
                    }
                }
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (EditorUiProperty.AuthoringBusyScope())
            {
                if (_purposeFields.Count > 0)
                {
                    if (Configuration != null)
                    {
                        _catalog = Configuration.Catalog;
                        using (new EditorGUI.DisabledScope(true))
                        {
                            EditorGUILayout.ObjectField("Catalog", _catalog, typeof(PrivacyConsentCatalog), false);
                        }
                    }
                    else
                    {
                        _catalog = (PrivacyConsentCatalog)EditorGUILayout.ObjectField(
                            "Catalog Context", _catalog, typeof(PrivacyConsentCatalog), false);
                        EditorGUILayout.HelpBox(
                            "Select the catalog supplied to this provider by its Privacy Configuration. " +
                            "This authoring context does not change runtime composition.", MessageType.Info);
                    }
                }

                SerializedProperty property = serializedObject.GetIterator();
                bool enterChildren = true;
                while (property.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (_purposeFields.Contains(property.propertyPath))
                    {
                        DrawPurpose(property);
                    }
                    else
                    {
                        using (new EditorGUI.DisabledScope(property.propertyPath == "m_Script"))
                        {
                            EditorGUILayout.PropertyField(property, true);
                        }
                    }
                }
            }

            serializedObject.ApplyModifiedProperties();
            if (!string.IsNullOrEmpty(_selectionError))
            {
                EditorGUILayout.HelpBox(_selectionError, MessageType.Warning);
            }
        }

        private void DrawPurpose(SerializedProperty property)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUILayout.HelpBox("PrivacyPurposeId requires a string field.", MessageType.Error);
                return;
            }

            string current = property.stringValue;
            int matches = _catalog == null ? 0 : CountPurpose(_catalog, current);
            bool found = matches == 1;
            string label = _catalog == null ? "Select Catalog Context First" :
                string.IsNullOrEmpty(current) ? "Select Purpose..." : matches > 1 ? "Ambiguous: " + current :
                found ? current : "Missing: " + current;
            using (new EditorGUI.DisabledScope(_catalog == null))
            {
                if (EditorGUILayout.DropdownButton(
                        new GUIContent(property.displayName + ": " + label), FocusType.Keyboard))
                {
                    serializedObject.ApplyModifiedProperties();
                    ShowPurposes(property.propertyPath);
                }
            }

            if (_catalog == null && !string.IsNullOrEmpty(current))
            {
                EditorGUILayout.LabelField("Stored Purpose ID", current);
            }
        }

        private void ShowPurposes(string path)
        {
            _selectionError = null;
            PrivacyConsentCatalog catalog = _catalog;
            PrivacyConfiguration configuration = Configuration;
            EditorUiSelectionSnapshot snapshot = configuration == null
                ? new EditorUiSelectionSnapshot(target, catalog)
                : new EditorUiSelectionSnapshot(target, catalog, configuration);
            GenericMenu menu = new GenericMenu();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (PrivacyConsentEntry entry in catalog.Purposes)
            {
                string id = entry?.Id;
                if (string.IsNullOrWhiteSpace(id) || !seen.Add(id))
                {
                    continue;
                }

                if (CountPurpose(catalog, id) != 1)
                {
                    menu.AddDisabledItem(new GUIContent(id + " (Duplicate)"));
                    continue;
                }

                menu.AddItem(new GUIContent(id), false, () =>
                    SelectPurpose(path, id, catalog, configuration, snapshot));
            }

            if (seen.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("Add purposes in Privacy Manager"));
            }

            menu.ShowAsContext();
        }

        internal bool SelectPurpose(
            string path,
            string id,
            PrivacyConsentCatalog catalog,
            PrivacyConfiguration configuration,
            EditorUiSelectionSnapshot snapshot)
        {
            if (this == null || target == null)
            {
                return false;
            }

            if (Configuration != configuration || _catalog != catalog ||
                !snapshot.IsCurrent() || CountPurpose(catalog, id) != 1)
            {
                _selectionError = "Purpose selection is no longer valid. " +
                    "Reopen the selector after checking its catalog.";
                Repaint();
                return false;
            }

            try
            {
                catalog.Validate();
            }
            catch (Exception)
            {
                _selectionError = "Purpose selection is no longer valid. " +
                    "Reopen the selector after checking its catalog.";
                Repaint();
                return false;
            }

            EditorUiProperty.ApplyStringToTargets(new[] { target }, path, id, "Select Privacy Purpose");
            Repaint();
            return true;
        }

        private static int CountPurpose(PrivacyConsentCatalog catalog, string id)
        {
            int count = 0;
            foreach (PrivacyConsentEntry entry in catalog.Purposes)
            {
                if (entry != null && string.Equals(entry.Id, id, StringComparison.Ordinal))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
