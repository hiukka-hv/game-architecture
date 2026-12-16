using Game.Configuration;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(GameRuntimeConfig))]
    [CanEditMultipleObjects]
    internal sealed class GameRuntimeConfigInspector : UnityEditor.Editor
    {
        private UnityEditor.Editor _logEditor;

        private void OnDisable()
        {
            if (_logEditor != null)
            {
                DestroyImmediate(_logEditor);
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty mode = serializedObject.FindProperty("mode");
            SerializedProperty sandbox = serializedObject.FindProperty("sandboxOptions");
            SerializedProperty logConfig = serializedObject.FindProperty("logConfig");

            EditorGUILayout.PropertyField(mode);

            if (!mode.hasMultipleDifferentValues &&
                mode.enumValueIndex == (int)GameRuntimeMode.Sandbox)
            {
                EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
                EditorGUILayout.LabelField("Sandbox", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(sandbox.FindPropertyRelative("enableDebug"));
                EditorGUILayout.PropertyField(sandbox.FindPropertyRelative("enableDiagnostics"));
                SerializedProperty showLogs = sandbox.FindPropertyRelative("showLogsOnScreen");
                EditorGUILayout.PropertyField(showLogs);
                using (new EditorGUI.DisabledScope(!showLogs.boolValue))
                {
                    EditorGUILayout.PropertyField(sandbox.FindPropertyRelative("minimumOnScreenLogLevel"));
                }
            }
            else if (!mode.hasMultipleDifferentValues &&
                     mode.enumValueIndex == (int)GameRuntimeMode.Production)
            {
                EditorUiPage.Hint(
                    "Production disables Debug and Diagnostics on every build.");
            }
            else if (!mode.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Choose a valid runtime mode.", MessageType.Error);
            }

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            EditorGUILayout.LabelField("Logging", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(logConfig);
            if (!logConfig.hasMultipleDifferentValues && logConfig.objectReferenceValue == null)
            {
                EditorUiPage.Hint(
                    "Using Logging defaults: all levels enabled, source tag UA, no editor colors.");
            }

            serializedObject.ApplyModifiedProperties();

            Object logTarget = logConfig.hasMultipleDifferentValues
                ? null
                : logConfig.objectReferenceValue;
            if (logTarget == null)
            {
                if (_logEditor != null)
                {
                    DestroyImmediate(_logEditor);
                }
                return;
            }

            EditorUiPage.Hint(
                "Edits below are saved to the assigned Log Config asset.");
            CreateCachedEditor(logTarget, null, ref _logEditor);
            _logEditor.OnInspectorGUI();
        }
    }
}
