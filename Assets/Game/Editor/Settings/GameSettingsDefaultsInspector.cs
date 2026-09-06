using System;
using Game.Settings;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(GameSettingsDefaults))]
    internal sealed class GameSettingsDefaultsInspector :
        UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            GameSettingsDefaults defaults =
                (GameSettingsDefaults)target;
            EditorGUILayout.Space(8f);

            try
            {
                SettingsEditorUtility.Validate(
                    defaults,
                    SettingsEditorUtility.FindLocalization(),
                    SettingsEditorUtility.FindQuality());
                EditorGUILayout.HelpBox(
                    "Defaults, localization, and quality are valid.",
                    MessageType.Info);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }

            if (EditorUiLayout.PrimaryButton("Open Settings Manager"))
            {
                SettingsManagerWindow.Open(defaults);
            }
        }
    }
}
