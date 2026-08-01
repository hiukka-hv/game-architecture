using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Logging;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging.Editor
{
    [CustomEditor(typeof(LogConfig))]
    internal sealed class LogConfigEditor :
        UnityEditor.Editor
    {
        private static readonly string[] LevelProperties =
        {
            "enableTrace",
            "enableDebug",
            "enableInformation",
            "enableWarning",
            "enableError",
            "enableCritical"
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty master =
                serializedObject.FindProperty("enableAllLogs");
            EditorGUILayout.PropertyField(
                master,
                new GUIContent("Enable All Logs"));

            using (new EditorGUI.DisabledScope(!master.boolValue))
            {
                EditorGUILayout.Space(5f);
                EditorGUILayout.LabelField(
                    "Levels",
                    EditorStyles.boldLabel);

                for (int index = 0;
                     index < LevelProperties.Length;
                     index++)
                {
                    EditorGUILayout.PropertyField(
                        serializedObject.FindProperty(
                            LevelProperties[index]));
                }
            }

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Enable Every Level"))
                {
                    SetAllLevels(true);
                }

                if (GUILayout.Button("Disable Every Level"))
                {
                    SetAllLevels(false);
                }
            }

            serializedObject.ApplyModifiedProperties();

            LogConfig config = (LogConfig)target;
            int enabled = 0;
            foreach (LogLevel level in
                     System.Enum.GetValues(typeof(LogLevel)))
            {
                if (config.IsEnabled(level))
                {
                    enabled++;
                }
            }

            EditorGUILayout.HelpBox(
                config.EnableAllLogs
                    ? $"{enabled} / {LevelProperties.Length} levels enabled."
                    : "Logging is disabled by the master switch.",
                MessageType.Info);
        }

        private void SetAllLevels(bool enabled)
        {
            Undo.RecordObject(
                target,
                enabled
                    ? "Enable All Log Levels"
                    : "Disable All Log Levels");

            for (int index = 0;
                 index < LevelProperties.Length;
                 index++)
            {
                serializedObject.FindProperty(
                    LevelProperties[index]).boolValue =
                    enabled;
            }

            serializedObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(target);
        }
    }
}
