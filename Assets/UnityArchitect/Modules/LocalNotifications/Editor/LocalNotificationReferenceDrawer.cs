using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomPropertyDrawer(typeof(LocalNotificationReference))]
    public sealed class LocalNotificationReferenceDrawer : PropertyDrawer
    {
        private const float CreateButtonWidth = 70f;
        private const float Spacing = 4f;

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            SerializedProperty template =
                property.FindPropertyRelative("template");

            if (template == null)
            {
                EditorGUI.HelpBox(
                    position,
                    "LocalNotificationReference has no template field.",
                    MessageType.Error);
                return;
            }

            bool canCreate =
                template.objectReferenceValue == null &&
                !property.serializedObject.isEditingMultipleObjects &&
                !EditorApplication.isPlayingOrWillChangePlaymode &&
                !EditorApplication.isCompiling &&
                !EditorApplication.isUpdating;
            Rect fieldRect = position;

            if (template.objectReferenceValue == null)
            {
                fieldRect.width -= CreateButtonWidth + Spacing;
                Rect buttonRect = new Rect(
                    fieldRect.xMax + Spacing,
                    position.y,
                    CreateButtonWidth,
                    EditorGUIUtility.singleLineHeight);

                using (new EditorGUI.DisabledScope(!canCreate))
                {
                    if (GUI.Button(
                            buttonRect,
                            new GUIContent(
                                "Create ▼",
                                "Create a Daily, Delayed, Scheduled, or " +
                                "Runtime notification asset.")))
                    {
                        LocalNotificationTemplateAssetUtility.CreateAndAssign(
                            template,
                            label.text + " Notification");
                    }
                }
            }

            EditorGUI.PropertyField(fieldRect, template, label);
        }

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight;
        }
    }
}
