using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomPropertyDrawer(typeof(LocalNotificationReference))]
    public sealed class LocalNotificationReferenceDrawer : PropertyDrawer
    {
        private static readonly GUIContent CreateContent = new GUIContent(
            "Create ▾",
            "Create a Daily, Delayed, Scheduled, or Runtime notification asset.");
        private static readonly GUIContent SchemaErrorContent = new GUIContent(
            "LocalNotificationReference has no template field.");

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            using (var contentScope =
                   new EditorUiProperty.ContentScope(position))
            {
                SerializedProperty template =
                    property.FindPropertyRelative("template");

                if (template == null)
                {
                    EditorGUI.HelpBox(
                        contentScope.Position,
                        SchemaErrorContent.text,
                        MessageType.Error);
                    EditorGUI.EndProperty();
                    return;
                }

                bool isMixed = template.hasMultipleDifferentValues;
                bool canCreate =
                    template.objectReferenceValue == null &&
                    !isMixed &&
                    !property.serializedObject.isEditingMultipleObjects &&
                    !EditorApplication.isPlayingOrWillChangePlaymode &&
                    !EditorApplication.isCompiling &&
                    !EditorApplication.isUpdating;
                bool hasAction =
                    template.objectReferenceValue == null && !isMixed;
                float actionWidth = hasAction
                    ? EditorUiLayout.MeasureButtonWidth(
                        CreateContent,
                        EditorStyles.miniButton)
                    : 0f;
                EditorUiProperty.Layout layout =
                    EditorUiProperty.CalculateLayout(
                        contentScope.Position,
                        EditorGUIUtility.singleLineHeight,
                        EditorUiProperty.GetLabelWidth(label),
                        hasAction,
                        actionWidth);

                if (layout.Label.width > 0f)
                {
                    EditorGUI.LabelField(layout.Label, label);
                }
                using (EditorUiProperty.AuthoringBusyScope())
                {
                    EditorGUI.PropertyField(
                        layout.Control,
                        template,
                        GUIContent.none);
                }
                if (hasAction)
                {
                    using (new EditorGUI.DisabledScope(!canCreate))
                    {
                        if (GUI.Button(
                                layout.Action,
                                CreateContent,
                                EditorStyles.miniButton))
                        {
                            LocalNotificationTemplateAssetUtility
                                .CreateAndAssign(
                                    template,
                                    label.text + " Notification");
                        }
                    }
                }
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty template =
                property.FindPropertyRelative("template");
            float line = EditorGUIUtility.singleLineHeight;
            if (template == null)
            {
                return EditorUiProperty.GetHelpBoxHeight(
                    SchemaErrorContent,
                    EditorUiProperty.GetCurrentContentWidth());
            }

            bool hasAction = template.objectReferenceValue == null &&
                             !template.hasMultipleDifferentValues;
            float actionWidth = hasAction
                ? EditorUiLayout.MeasureButtonWidth(
                    CreateContent,
                    EditorStyles.miniButton)
                : 0f;
            return EditorUiProperty.GetHeight(
                EditorUiProperty.GetCurrentContentWidth(),
                line,
                EditorUiProperty.GetLabelWidth(label),
                hasAction,
                actionWidth);
        }
    }
}
