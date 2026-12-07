using System.Collections.Generic;
using UnityEditor;

namespace Game.Gameplay.Editor
{
    /// <summary>Draws a mode definition with the issues <see cref="LevelModeValidator"/> finds under it.</summary>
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

            IReadOnlyList<string> issues = LevelModeValidator.Check((LevelModeDefinition)target);
            if (issues.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(string.Join("\n", issues), MessageType.Warning);
        }
    }
}
