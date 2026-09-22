using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    public static class EditorUiLayout
    {
        private static readonly GUILayoutOption[] EmptyOptions =
            Array.Empty<GUILayoutOption>();

        private static readonly GUILayoutOption[] StatusHeightOptions =
        {
            GUILayout.Height(EditorUiMetrics.ToolbarHeight)
        };

        private static readonly GUIContent SharedContent = new GUIContent();

        public static void DrawPageHeader(
            string title,
            string description = null)
        {
            EditorGUILayout.LabelField(title, EditorUiStyles.PageTitle);

            if (!string.IsNullOrWhiteSpace(description))
            {
                EditorGUILayout.LabelField(
                    description,
                    EditorUiStyles.Subtitle);
            }
        }

        public static void DrawSectionHeader(
            string title,
            string description = null)
        {
            EditorGUILayout.LabelField(title, EditorUiStyles.SectionTitle);

            if (!string.IsNullOrWhiteSpace(description))
            {
                EditorGUILayout.LabelField(
                    description,
                    EditorUiStyles.Subtitle);
            }
        }

        public static bool CompactButton(
            string label,
            float minimumWidth = EditorUiMetrics.CompactActionWidth,
            string tooltip = null)
        {
            SetSharedContent(label, tooltip);
            return CompactButton(SharedContent, minimumWidth);
        }

        public static bool CompactButton(
            GUIContent content,
            float minimumWidth = EditorUiMetrics.CompactActionWidth)
        {
            GUIStyle style = EditorUiStyles.CompactButton;
            float width = MeasureButtonWidth(content, style, minimumWidth);
            Rect position = GUILayoutUtility.GetRect(
                width,
                width,
                EditorUiMetrics.ControlHeight,
                EditorUiMetrics.ControlHeight,
                style,
                EmptyOptions);
            return GUI.Button(position, content ?? GUIContent.none, style);
        }

        public static bool SecondaryButton(
            string label,
            float minimumWidth = EditorUiMetrics.CompactActionWidth,
            string tooltip = null)
        {
            return CompactButton(label, minimumWidth, tooltip);
        }

        public static bool ToolbarButton(
            string label,
            float minimumWidth = EditorUiMetrics.CompactActionWidth,
            string tooltip = null)
        {
            SetSharedContent(label, tooltip);
            GUIStyle style = EditorUiStyles.ToolbarButton;
            float width = MeasureButtonWidth(
                SharedContent,
                style,
                minimumWidth);
            Rect position = GUILayoutUtility.GetRect(
                width,
                width,
                EditorUiMetrics.ToolbarHeight,
                EditorUiMetrics.ToolbarHeight,
                style,
                EmptyOptions);
            return GUI.Button(position, SharedContent, style);
        }

        public static bool PrimaryButton(
            string label,
            float minimumWidth = 0f,
            string tooltip = null)
        {
            SetSharedContent(label, tooltip);
            return PrimaryButton(SharedContent, minimumWidth);
        }

        public static bool PrimaryButton(
            GUIContent content,
            float minimumWidth = 0f)
        {
            GUIStyle style = EditorUiStyles.PrimaryButton;
            float width = MeasureButtonWidth(content, style, minimumWidth);
            Rect position = GUILayoutUtility.GetRect(
                width,
                width,
                EditorUiMetrics.PrimaryActionHeight,
                EditorUiMetrics.PrimaryActionHeight,
                style,
                EmptyOptions);
            return GUI.Button(position, content ?? GUIContent.none, style);
        }

        public static Rect CalculateCenteredPopupAnchor(
            Vector2 hostSize,
            Vector2 popupSize)
        {
            float width = Mathf.Max(0f, popupSize.x);
            float height = Mathf.Max(0f, popupSize.y);
            return new Rect(
                Mathf.Max(0f, (hostSize.x - width) * 0.5f),
                Mathf.Max(0f, (hostSize.y - height) * 0.5f),
                width,
                0f);
        }

        public static void ShowCenteredPopup(PopupWindowContent content)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            EditorWindow owner = EditorWindow.focusedWindow;
            Vector2 hostSize = owner == null
                ? content.GetWindowSize()
                : owner.position.size;
            ShowCenteredPopup(content, hostSize);
        }

        public static void ShowCenteredPopup(
            PopupWindowContent content,
            Vector2 hostSize)
        {
            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            PopupWindow.Show(
                CalculateCenteredPopupAnchor(
                    hostSize,
                    content.GetWindowSize()),
                content);
        }

        public static float MeasureButtonWidth(
            GUIContent content,
            GUIStyle style,
            float minimumWidth = 0f)
        {
            GUIStyle resolvedStyle = style ?? GUI.skin.button;
            Vector2 contentSize = resolvedStyle.CalcSize(
                content ?? GUIContent.none);
            float measuredWidth =
                contentSize.x + EditorUiMetrics.ButtonHorizontalPadding;
            return Mathf.Max(Mathf.Max(0f, minimumWidth), measuredWidth);
        }

        public static float AccumulateButtonGroupWidth(
            float currentWidth,
            string label,
            GUIStyle style,
            float minimumWidth = 0f)
        {
            SetSharedContent(label, null);
            return Mathf.Max(
                Mathf.Max(0f, currentWidth),
                MeasureButtonWidth(
                    SharedContent,
                    style,
                    minimumWidth));
        }

        public static void DrawStatus(string message)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUILayout.LabelField(
                    string.IsNullOrWhiteSpace(message) ? "Ready" : message,
                    EditorUiStyles.Status,
                    StatusHeightOptions);
            }
        }

        public static void DrawReadOnlyField(
            string label,
            string value)
        {
            Rect position = EditorGUILayout.GetControlRect();
            SetSharedContent(label, null);
            Rect valuePosition = EditorGUI.PrefixLabel(
                position,
                SharedContent);
            EditorGUI.SelectableLabel(
                valuePosition,
                string.IsNullOrWhiteSpace(value) ? "—" : value,
                EditorStyles.textField);
        }

        public static void DrawFocusedPropertyField(
            SerializedProperty property,
            GUIContent label,
            string controlName,
            bool includeChildren = false)
        {
            if (property == null)
            {
                throw new ArgumentNullException(nameof(property));
            }

            if (string.IsNullOrWhiteSpace(controlName))
            {
                throw new ArgumentException(
                    "Control name cannot be empty.",
                    nameof(controlName));
            }

            GUI.SetNextControlName(controlName);
            EditorGUILayout.PropertyField(
                property,
                label,
                includeChildren);
            DrawFocusOutline(
                GUILayoutUtility.GetLastRect(),
                controlName);
        }

        public static void DrawFocusedTextPropertyField(
            SerializedProperty property,
            GUIContent label,
            string controlName)
        {
            ValidatePropertyType(
                property,
                SerializedPropertyType.String);

            Rect position = EditorGUILayout.GetControlRect();
            EditorGUI.BeginProperty(position, label, property);
            bool previousShowMixedValue = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            string value = DrawFocusedTextField(
                position,
                label,
                property.stringValue,
                controlName);
            if (EditorGUI.EndChangeCheck())
            {
                property.stringValue = value;
            }

            EditorGUI.showMixedValue = previousShowMixedValue;
            EditorGUI.EndProperty();
        }

        public static void DrawFocusedTextAreaPropertyField(
            SerializedProperty property,
            GUIContent label,
            string controlName,
            float height)
        {
            ValidatePropertyType(
                property,
                SerializedPropertyType.String);

            float resolvedHeight = Mathf.Max(
                EditorGUIUtility.singleLineHeight,
                height);
            Rect position = EditorGUILayout.GetControlRect(
                true,
                resolvedHeight);
            EditorGUI.BeginProperty(position, label, property);
            bool previousShowMixedValue = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            string value = DrawFocusedTextArea(
                position,
                label,
                property.stringValue,
                controlName);
            if (EditorGUI.EndChangeCheck())
            {
                property.stringValue = value;
            }

            EditorGUI.showMixedValue = previousShowMixedValue;
            EditorGUI.EndProperty();
        }

        public static void DrawFocusedDoublePropertyField(
            SerializedProperty property,
            GUIContent label,
            string controlName)
        {
            ValidatePropertyType(
                property,
                SerializedPropertyType.Float);

            Rect position = EditorGUILayout.GetControlRect();
            EditorGUI.BeginProperty(position, label, property);
            bool previousShowMixedValue = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            double value = DrawFocusedDoubleField(
                position,
                label,
                property.doubleValue,
                controlName);
            if (EditorGUI.EndChangeCheck())
            {
                property.doubleValue = value;
            }

            EditorGUI.showMixedValue = previousShowMixedValue;
            EditorGUI.EndProperty();
        }

        public static string DrawFocusedTextField(
            GUIContent label,
            string value,
            string controlName)
        {
            Rect position = EditorGUILayout.GetControlRect();
            return DrawFocusedTextField(
                position,
                label,
                value,
                controlName);
        }

        public static string DrawFocusedTextArea(
            GUIContent label,
            string value,
            string controlName,
            float height)
        {
            Rect position = EditorGUILayout.GetControlRect(
                true,
                Mathf.Max(
                    EditorGUIUtility.singleLineHeight,
                    height));
            return DrawFocusedTextArea(
                position,
                label,
                value,
                controlName);
        }

        public static double DrawFocusedDoubleField(
            GUIContent label,
            double value,
            string controlName)
        {
            Rect position = EditorGUILayout.GetControlRect();
            return DrawFocusedDoubleField(
                position,
                label,
                value,
                controlName);
        }

        private static string DrawFocusedTextField(
            Rect position,
            GUIContent label,
            string value,
            string controlName)
        {
            ValidateControlName(controlName);
            GUI.SetNextControlName(controlName);
            return EditorGUI.TextField(
                position,
                label ?? GUIContent.none,
                value ?? string.Empty,
                EditorStyles.textField);
        }

        private static string DrawFocusedTextArea(
            Rect position,
            GUIContent label,
            string value,
            string controlName)
        {
            ValidateControlName(controlName);
            Rect valuePosition = GetEditableValuePosition(position, label);
            GUI.SetNextControlName(controlName);
            return EditorGUI.TextArea(
                valuePosition,
                value ?? string.Empty,
                EditorStyles.textArea);
        }

        private static double DrawFocusedDoubleField(
            Rect position,
            GUIContent label,
            double value,
            string controlName)
        {
            ValidateControlName(controlName);
            GUI.SetNextControlName(controlName);
            return EditorGUI.DoubleField(
                position,
                label ?? GUIContent.none,
                value);
        }

        private static Rect GetEditableValuePosition(
            Rect position,
            GUIContent label)
        {
            return label == null ||
                   (string.IsNullOrEmpty(label.text) && label.image == null)
                ? EditorGUI.IndentedRect(position)
                : EditorGUI.PrefixLabel(position, label);
        }

        private static void DrawFocusOutline(
            Rect position,
            string controlName)
        {
            if (Event.current.type != EventType.Repaint ||
                !string.Equals(
                    GUI.GetNameOfFocusedControl(),
                    controlName,
                    StringComparison.Ordinal))
            {
                return;
            }

            const float thickness = 1f;
            Color color = EditorUiStyles.SelectionAccentColor;
            EditorGUI.DrawRect(
                new Rect(
                    position.x,
                    position.y,
                    position.width,
                    thickness),
                color);
            EditorGUI.DrawRect(
                new Rect(
                    position.x,
                    position.yMax - thickness,
                    position.width,
                    thickness),
                color);
            EditorGUI.DrawRect(
                new Rect(
                    position.x,
                    position.y,
                    thickness,
                    position.height),
                color);
            EditorGUI.DrawRect(
                new Rect(
                    position.xMax - thickness,
                    position.y,
                    thickness,
                    position.height),
                color);
        }

        private static void ValidatePropertyType(
            SerializedProperty property,
            SerializedPropertyType expectedType)
        {
            if (property == null)
            {
                throw new ArgumentNullException(nameof(property));
            }

            if (property.propertyType != expectedType)
            {
                throw new ArgumentException(
                    $"Expected a {expectedType} serialized property.",
                    nameof(property));
            }
        }

        private static void ValidateControlName(string controlName)
        {
            if (string.IsNullOrWhiteSpace(controlName))
            {
                throw new ArgumentException(
                    "Control name cannot be empty.",
                    nameof(controlName));
            }
        }

        private static void SetSharedContent(
            string text,
            string tooltip)
        {
            SharedContent.text = text ?? string.Empty;
            SharedContent.tooltip = tooltip ?? string.Empty;
            SharedContent.image = null;
        }
    }
}
