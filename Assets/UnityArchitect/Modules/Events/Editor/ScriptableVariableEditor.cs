using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events.Editor
{
    [CustomEditor(typeof(ScriptableVariableBase), true)]
    internal sealed class ScriptableVariableEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                DrawDefaultInspector();
            }
            serializedObject.ApplyModifiedProperties();

            var variable = (ScriptableVariableBase)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField(
                "Runtime Value",
                EditorStyles.boldLabel);

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    $"Play Mode starts from: {variable.InitialValueDisplay}",
                    MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField(
                "Current",
                variable.RuntimeValueDisplay);
            EditorGUILayout.LabelField(
                "Changed Subscribers",
                variable.SubscriberCount.ToString());

            if (GUILayout.Button("Reset To Initial Value"))
            {
                variable.ResetRuntimeValue();
            }
        }
    }
}
