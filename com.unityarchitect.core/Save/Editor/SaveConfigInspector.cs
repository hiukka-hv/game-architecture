using System;
using System.IO;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Save;
using UnityArchitect.Systems.Save;

namespace UnityArchitect.Platforms.Unity.Save.Editor
{
    [CustomEditor(typeof(SaveConfig))]
    internal sealed class SaveConfigInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            SaveConfig config = (SaveConfig)target;
            EditorGUILayout.Space(EditorUiMetrics.OuterPadding);

            try
            {
                config.Validate();
                string directory = config.ResolveDirectoryPath();
                EditorUiPage.Hint(directory);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (EditorUiLayout.CompactButton(
                            "Manager",
                            EditorUiMetrics.StandardActionWidth,
                            "Open Save Manager."))
                    {
                        SaveManagerWindow.Open(config);
                    }

                    if (EditorUiLayout.CompactButton(
                            "Reveal",
                            EditorUiMetrics.StandardActionWidth,
                            "Reveal the save folder."))
                    {
                        SaveEditorDataUtility.RevealSaveDirectory(config);
                    }
                }
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(exception.Message, MessageType.Error);
            }
        }
    }
}
