using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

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

            using (EditorUiPage.Card("Runtime Value"))
            {
                if (!Application.isPlaying)
                {
                    EditorUiPage.Hint(
                        $"Play Mode starts from: {variable.InitialValueDisplay}");
                    return;
                }

                EditorGUILayout.LabelField("Current", variable.RuntimeValueDisplay);
                EditorGUILayout.LabelField("Changed Subscribers", variable.SubscriberCount.ToString());

                if (EditorUiLayout.PrimaryButton("Reset To Initial Value"))
                {
                    variable.ResetRuntimeValue();
                }
            }
        }
    }
}
