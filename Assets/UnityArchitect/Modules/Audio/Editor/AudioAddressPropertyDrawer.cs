using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Audio.Editor
{
    [CustomPropertyDrawer(typeof(AudioAddressAttribute))]
    public sealed class AudioAddressPropertyDrawer : PropertyDrawer
    {
        private const float Spacing = 2f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.HelpBox(
                    position,
                    "AudioAddress can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            bool cacheReady =
                AudioAddressableEditorUtility.TryGetCachedEntries(
                    out AudioEntryInfo[] entries);
            string currentAddress = property.hasMultipleDifferentValues
                ? string.Empty
                : property.stringValue;
            bool missing =
                cacheReady &&
                !property.hasMultipleDifferentValues &&
                !string.IsNullOrEmpty(currentAddress) &&
                FindCurrentIndex(entries, currentAddress) < 0;
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;
            Rect valueRect = EditorGUI.PrefixLabel(fieldRect, label);
            string display = BuildDisplayText(
                currentAddress,
                property.hasMultipleDifferentValues,
                cacheReady,
                entries);
            string tooltip = missing
                ? $"Audio address '{currentAddress}' is missing from the " +
                  "Addressables AudioClip catalog."
                : currentAddress;

            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            Color previousColor = GUI.color;
            if (missing)
            {
                GUI.color = new Color(1f, 0.65f, 0.65f, 1f);
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUI.Button(
                        valueRect,
                        new GUIContent(display, tooltip),
                        EditorStyles.popup))
                {
                    AudioEntryInfo[] pickerEntries =
                        AudioAddressableEditorUtility.GetEntries();
                    UnityEngine.Object[] targets =
                        property.serializedObject.targetObjects;
                    string propertyPath = property.propertyPath;
                    PopupWindow.Show(
                        valueRect,
                        new AudioAddressPicker(
                            pickerEntries,
                            currentAddress,
                            selected => ApplySelection(
                                targets,
                                propertyPath,
                                selected)));
                }
            }

            GUI.color = previousColor;
            EditorGUI.showMixedValue = false;

            if (missing)
            {
                Rect warningRect = position;
                warningRect.y +=
                    EditorGUIUtility.singleLineHeight + Spacing;
                warningRect.height =
                    EditorGUIUtility.singleLineHeight * 2f;
                EditorGUI.HelpBox(
                    warningRect,
                    $"Audio address '{property.stringValue}' is not an " +
                    "Addressable AudioClip.",
                    MessageType.Warning);
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                return EditorGUIUtility.singleLineHeight * 2f;
            }

            bool cacheReady =
                AudioAddressableEditorUtility.TryGetCachedEntries(
                    out AudioEntryInfo[] entries);
            bool missing =
                cacheReady &&
                !property.hasMultipleDifferentValues &&
                !string.IsNullOrEmpty(property.stringValue) &&
                FindCurrentIndex(entries, property.stringValue) < 0;

            return missing
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
        }

        internal static void ApplySelection(
            UnityEngine.Object[] targets,
            string propertyPath,
            string selectedAddress)
        {
            if (targets == null)
            {
                throw new ArgumentNullException(nameof(targets));
            }

            if (string.IsNullOrEmpty(propertyPath))
            {
                throw new ArgumentException(
                    "Serialized property path cannot be empty.",
                    nameof(propertyPath));
            }

            Undo.RecordObjects(targets, "Select Audio Address");
            for (int index = 0; index < targets.Length; index++)
            {
                UnityEngine.Object target = targets[index];
                if (target == null)
                {
                    continue;
                }

                var serialized = new SerializedObject(target);
                serialized.Update();
                SerializedProperty property =
                    serialized.FindProperty(propertyPath);
                if (property == null ||
                    property.propertyType != SerializedPropertyType.String)
                {
                    continue;
                }

                property.stringValue = selectedAddress ?? string.Empty;
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        internal static string BuildDisplayText(
            string currentAddress,
            bool hasMixedValues,
            bool cacheReady,
            AudioEntryInfo[] entries)
        {
            if (hasMixedValues)
            {
                return "—";
            }

            if (string.IsNullOrEmpty(currentAddress))
            {
                return cacheReady ? "None" : "None (catalog loading)";
            }

            bool missing = cacheReady &&
                           FindCurrentIndex(entries, currentAddress) < 0;
            return missing
                ? $"Missing: {currentAddress}"
                : currentAddress;
        }

        private static int FindCurrentIndex(
            AudioEntryInfo[] options,
            string address)
        {
            for (int index = 0; index < options.Length; index++)
            {
                if (string.Equals(
                        options[index].Address,
                        address,
                        StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

    }
}
