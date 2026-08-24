using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource.Editor
{
    [CustomPropertyDrawer(typeof(ResourceAddressAttribute))]
    public sealed class ResourceAddressPropertyDrawer : PropertyDrawer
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
                    "ResourceAddress can only be used on a string field.",
                    MessageType.Error);
                EditorGUI.EndProperty();
                return;
            }

            ResourceAddressAttribute addressAttribute =
                (ResourceAddressAttribute)attribute;
            bool cacheReady =
                ResourceAddressEditorUtility.TryGetCachedOptions(
                    addressAttribute.AssetType,
                    addressAttribute.AddressPrefix,
                    out ResourceAddressEditorUtility.ResourceOption[] options);
            string value = property.hasMultipleDifferentValues
                ? string.Empty
                : property.stringValue;
            int matches = cacheReady
                ? ResourceAddressEditorUtility.CountMatches(options, value)
                : 0;
            bool missing = cacheReady &&
                           !string.IsNullOrEmpty(value) &&
                           matches == 0;
            bool ambiguous = cacheReady && matches > 1;
            Rect fieldRect = position;
            fieldRect.height = EditorGUIUtility.singleLineHeight;
            Rect valueRect = EditorGUI.PrefixLabel(fieldRect, label);
            string display = property.hasMultipleDifferentValues
                ? "—"
                : !cacheReady
                    ? "Open to discover Addressables..."
                    : string.IsNullOrEmpty(value)
                        ? "Select Addressable Resource..."
                        : value;

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (EditorGUI.DropdownButton(
                        valueRect,
                        new GUIContent(display, value),
                        FocusType.Keyboard,
                        EditorStyles.popup))
                {
                    ResourceAddressEditorUtility.ResourceOption[]
                        pickerOptions =
                            ResourceAddressEditorUtility.GetOptions(
                                addressAttribute.AssetType,
                                addressAttribute.AddressPrefix);
                    UnityEngine.Object[] targets =
                        property.serializedObject.targetObjects;
                    string propertyPath = property.propertyPath;
                    PopupWindow.Show(
                        valueRect,
                        new ResourceAddressPicker(
                            pickerOptions,
                            value,
                            selected => ResourceAddressEditorUtility
                                .ApplySelection(
                                    targets,
                                    propertyPath,
                                    selected)));
                }
            }

            DrawWarning(position, value, missing, ambiguous);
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

            ResourceAddressAttribute addressAttribute =
                (ResourceAddressAttribute)attribute;
            bool ready = ResourceAddressEditorUtility.TryGetCachedOptions(
                addressAttribute.AssetType,
                addressAttribute.AddressPrefix,
                out ResourceAddressEditorUtility.ResourceOption[] options);
            int matches = ready
                ? ResourceAddressEditorUtility.CountMatches(
                    options,
                    property.stringValue)
                : 0;
            bool warning = ready &&
                           !string.IsNullOrEmpty(property.stringValue) &&
                           matches != 1;
            return warning
                ? EditorGUIUtility.singleLineHeight * 3f + Spacing
                : EditorGUIUtility.singleLineHeight;
        }

        private static void DrawWarning(
            Rect position,
            string value,
            bool missing,
            bool ambiguous)
        {
            if (!missing && !ambiguous)
            {
                return;
            }

            Rect warningRect = position;
            warningRect.y += EditorGUIUtility.singleLineHeight + Spacing;
            warningRect.height = EditorGUIUtility.singleLineHeight * 2f;
            string message = missing
                ? $"Address '{value}' is not compatible with this resource " +
                  "field's type and prefix filters."
                : $"Address '{value}' is registered more than once and is " +
                  "ambiguous.";
            EditorGUI.HelpBox(warningRect, message, MessageType.Warning);
        }
    }
}
