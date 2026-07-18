using UnityEditor;
using UnityEngine;

namespace UnityArchitect.GameFlow.Editor
{
    [CustomEditor(typeof(GameFlowPipelineConfig))]
    public sealed class GameFlowPipelineConfigEditor :
        UnityEditor.Editor
    {
        private SerializedProperty _phases;

        private void OnEnable()
        {
            _phases =
                serializedObject.FindProperty("phases");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Phases run from top to bottom. Steps inside a phase " +
                "should reference standalone GameFlowStep assets. " +
                "Create them via Assets > Create > Unity Architect > Game Flow > Steps.",
                MessageType.Info);

            EditorGUILayout.PropertyField(
                _phases,
                true);

            serializedObject.ApplyModifiedProperties();
        }
    }
}