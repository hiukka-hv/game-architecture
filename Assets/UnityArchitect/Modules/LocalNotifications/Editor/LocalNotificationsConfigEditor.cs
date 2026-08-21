using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    [CustomEditor(typeof(LocalNotificationsConfig))]
    internal sealed class LocalNotificationsConfigEditor :
        UnityEditor.Editor
    {
        private string _validationMessage;
        private MessageType _validationMessageType;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       EditorApplication.isCompiling ||
                       EditorApplication.isUpdating))
            {
                DrawDefaultInspector();
            }

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.HelpBox(
                "Use Local Notifications Manager for Unity platform " +
                "settings, Android icons and explicit permission validation.",
                MessageType.Info);

            if (GUILayout.Button(
                    "Open Local Notifications Manager",
                    GUILayout.Height(32f)))
            {
                LocalNotificationsManagerWindow.Open(
                    (LocalNotificationsConfig)target);
            }

            if (GUILayout.Button("Validate"))
            {
                ValidateConfiguration();
            }

            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.HelpBox(
                    _validationMessage,
                    _validationMessageType);
            }
        }

        private void ValidateConfiguration()
        {
            try
            {
                ((LocalNotificationsConfig)target).Validate();
                _validationMessage =
                    "Local Notifications Config is valid.";
                _validationMessageType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
                _validationMessageType = MessageType.Error;
            }
        }
    }
}
