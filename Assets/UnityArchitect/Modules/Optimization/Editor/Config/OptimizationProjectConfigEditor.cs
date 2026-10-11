using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    [CustomEditor(typeof(OptimizationProjectConfig))]
    internal sealed class OptimizationProjectConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       EditorApplication.isCompiling || EditorApplication.isUpdating))
            {
                SerializedProperty property = serializedObject.GetIterator();
                bool enterChildren = true;
                while (property.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (property.propertyPath == "defaultProfileId")
                    {
                        DrawProfile(property, "Default Profile");
                    }
                    else if (property.propertyPath == "pathRules" || property.propertyPath == "sizeBudgets")
                    {
                        DrawCollection(property);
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
        }

        private void DrawProfile(SerializedProperty property, string fieldLabel)
        {
            string currentId = property.stringValue;
            SerializedProperty profiles = serializedObject.FindProperty("profiles");
            string label = string.IsNullOrWhiteSpace(currentId) ? "None" : "Missing: " + currentId;
            int matches = 0;
            for (int index = 0; index < profiles.arraySize; index++)
            {
                SerializedProperty profile = profiles.GetArrayElementAtIndex(index);
                if (string.Equals(profile.FindPropertyRelative("id").stringValue,
                        currentId, StringComparison.OrdinalIgnoreCase))
                {
                    label = ProfileLabel(profile);
                    matches++;
                }
            }
            if (matches > 1)
            {
                label = "Ambiguous: " + currentId;
            }

            Rect position = EditorGUILayout.GetControlRect();
            EditorGUI.BeginProperty(position, new GUIContent(fieldLabel), property);
            position = EditorGUI.PrefixLabel(position, new GUIContent(fieldLabel));
            if (EditorGUI.DropdownButton(position, new GUIContent(label), FocusType.Keyboard))
            {
                ShowProfiles(position, profiles, currentId, property.propertyPath);
            }
            EditorGUI.EndProperty();
            if (matches != 1)
            {
                EditorGUILayout.HelpBox(
                    "Choose an existing profile with a unique ID from this config's Profiles list.",
                    MessageType.Warning);
            }
        }

        private void ShowProfiles(Rect position, SerializedProperty profiles, string currentId, string propertyPath)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < profiles.arraySize; index++)
            {
                string id = profiles.GetArrayElementAtIndex(index).FindPropertyRelative("id").stringValue;
                counts.TryGetValue(id, out int count);
                counts[id] = count + 1;
            }

            serializedObject.ApplyModifiedProperties();
            string snapshot = EditorJsonUtility.ToJson(target);
            GenericMenu menu = new GenericMenu();
            for (int index = 0; index < profiles.arraySize; index++)
            {
                SerializedProperty profile = profiles.GetArrayElementAtIndex(index);
                string id = profile.FindPropertyRelative("id").stringValue;
                GUIContent item = new GUIContent(ProfileLabel(profile).Replace('/', '\u2215'));
                if (string.IsNullOrWhiteSpace(id) || counts[id] != 1)
                {
                    menu.AddDisabledItem(new GUIContent(item.text + " (invalid or duplicate ID)"));
                    continue;
                }
                menu.AddItem(item, string.Equals(id, currentId, StringComparison.OrdinalIgnoreCase),
                    () => SelectProfile(id, propertyPath, snapshot));
            }
            if (profiles.arraySize == 0)
            {
                menu.AddDisabledItem(new GUIContent("Add a profile first"));
            }
            menu.DropDown(position);
        }

        private void SelectProfile(string id, string propertyPath, string snapshot)
        {
            if (target == null || EditorJsonUtility.ToJson(target) != snapshot || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }
            serializedObject.Update();
            SerializedProperty profiles = serializedObject.FindProperty("profiles");
            int matches = 0;
            for (int index = 0; index < profiles.arraySize; index++)
            {
                if (string.Equals(profiles.GetArrayElementAtIndex(index)
                        .FindPropertyRelative("id").stringValue, id, StringComparison.OrdinalIgnoreCase))
                {
                    matches++;
                }
            }
            if (matches == 1)
            {
                serializedObject.FindProperty(propertyPath).stringValue = id;
                serializedObject.ApplyModifiedProperties();
                Repaint();
            }
        }

        private void DrawCollection(SerializedProperty collection)
        {
            collection.isExpanded = EditorGUILayout.Foldout(
                collection.isExpanded, collection.displayName, true);
            if (!collection.isExpanded)
            {
                return;
            }
            using (new EditorGUI.IndentLevelScope())
            {
                int size = EditorGUILayout.DelayedIntField("Size", collection.arraySize);
                if (size >= 0 && size != collection.arraySize)
                {
                    collection.arraySize = size;
                }
                for (int index = 0; index < collection.arraySize; index++)
                {
                    SerializedProperty entry = collection.GetArrayElementAtIndex(index);
                    entry.isExpanded = EditorGUILayout.Foldout(entry.isExpanded, "Element " + index, true);
                    if (!entry.isExpanded)
                    {
                        continue;
                    }
                    using (new EditorGUI.IndentLevelScope())
                    {
                        SerializedProperty child = entry.Copy();
                        SerializedProperty end = entry.GetEndProperty();
                        bool enterChildren = true;
                        while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
                        {
                            enterChildren = false;
                            if (child.name == "profileId")
                            {
                                using (new EditorGUI.DisabledScope(entry.FindPropertyRelative("isExcluded").boolValue))
                                {
                                    DrawProfile(child, "Profile");
                                }
                            }
                            else if (child.name == "platformId")
                            {
                                DrawPlatform(child);
                            }
                            else
                            {
                                EditorGUILayout.PropertyField(child, true);
                            }
                        }
                    }
                }
            }
        }

        private void DrawPlatform(SerializedProperty property)
        {
            Rect position = EditorGUILayout.GetControlRect();
            EditorGUI.BeginProperty(position, new GUIContent("Platform"), property);
            position = EditorGUI.PrefixLabel(position, new GUIContent("Platform"));
            string current = property.stringValue;
            if (EditorGUI.DropdownButton(position,
                    new GUIContent(current == "*" ? "All Platforms (*)" : current), FocusType.Keyboard))
            {
                serializedObject.ApplyModifiedProperties();
                string snapshot = EditorJsonUtility.ToJson(target);
                string path = property.propertyPath;
                GenericMenu menu = new GenericMenu();
                AddPlatform(menu, "All Platforms (*)", "*", current, path, snapshot);
                foreach (OptimizationModels.PlatformDescriptor platform in
                         new OptimizationPlatformResolver().ResolveSupported())
                {
                    AddPlatform(menu, platform.DisplayName + " (" + platform.Id + ")",
                        platform.Id, current, path, snapshot);
                }
                menu.DropDown(position);
            }
            EditorGUI.EndProperty();
            property.isExpanded = EditorGUILayout.Foldout(property.isExpanded, "Advanced: Platform ID", true);
            if (property.isExpanded)
            {
                EditorGUILayout.HelpBox(
                    "Choices use installed supported build targets. For another machine's target, " +
                    "enter its exact BuildTarget ID. Existing IDs are preserved.", MessageType.Info);
                property.stringValue = EditorGUILayout.DelayedTextField("Platform ID", property.stringValue);
            }
        }

        private void AddPlatform(GenericMenu menu, string label, string id,
            string current, string path, string snapshot)
        {
            menu.AddItem(new GUIContent(label), current == id, () =>
            {
                if (target == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                    EditorApplication.isCompiling || EditorApplication.isUpdating ||
                    EditorJsonUtility.ToJson(target) != snapshot)
                {
                    return;
                }
                serializedObject.Update();
                SerializedProperty property = serializedObject.FindProperty(path);
                if (property != null)
                {
                    property.stringValue = id;
                    serializedObject.ApplyModifiedProperties();
                    Repaint();
                }
            });
        }

        private static string ProfileLabel(SerializedProperty profile)
        {
            string id = profile.FindPropertyRelative("id").stringValue;
            string name = profile.FindPropertyRelative("displayName").stringValue;
            return string.IsNullOrWhiteSpace(name) ? id : name + " (" + id + ")";
        }
    }
}
