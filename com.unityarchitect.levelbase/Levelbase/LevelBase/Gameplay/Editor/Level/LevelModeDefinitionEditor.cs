using UnityEditor;

namespace Game.Gameplay.Editor
{
    /// <summary>Draws a mode definition with the issues of its last check under it.</summary>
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
