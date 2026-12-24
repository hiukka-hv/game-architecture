using UnityEditor;

namespace Game.Gameplay.Editor
{
    [CustomEditor(typeof(LevelModeDefinition))]
    internal sealed class LevelModeDefinitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (UnityEngine.GUILayout.Button("Open Levels Window"))
            {
                LevelEditorWindow.Show((LevelModeDefinition)target);
            }

            EditorGUILayout.Space();
            LevelModeIssuesView.Draw((LevelModeDefinition)target);
        }
    }
}
