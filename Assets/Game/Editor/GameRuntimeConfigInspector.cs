using Game.Configuration;
using UnityEditor;
using UnityEngine;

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
                EditorGUILayout.Space(4f);
                EditorGUILayout.LabelField("Sandbox", EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(sandbox.FindPropertyRelative("enableDebug"));
                EditorGUILayout.PropertyField(sandbox.FindPropertyRelative("enableDiagnostics"));
            }
            else if (!mode.hasMultipleDifferentValues &&
                     mode.enumValueIndex == (int)GameRuntimeMode.Production)
            {
                EditorGUILayout.HelpBox(
                    "Production disables Debug and Diagnostics on every build.",
                    MessageType.Info);
            }
            else if (!mode.hasMultipleDifferentValues)
            {
                EditorGUILayout.HelpBox("Choose a valid runtime mode.", MessageType.Error);
            }

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Logging", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(logConfig);
            if (!logConfig.hasMultipleDifferentValues && logConfig.objectReferenceValue == null)
            {
                EditorGUILayout.HelpBox(
                    "Using Logging defaults: all levels enabled, source tag UA, no editor colors.",
                    MessageType.Info);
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

            EditorGUILayout.HelpBox(
                "Edits below are saved to the assigned Log Config asset.", MessageType.Info);
            CreateCachedEditor(logTarget, null, ref _logEditor);
            _logEditor.OnInspectorGUI();
        }
    }
}
