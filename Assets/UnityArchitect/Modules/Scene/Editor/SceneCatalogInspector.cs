using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Editor
{
    [CustomEditor(typeof(SceneCatalog))]
    internal sealed class SceneCatalogInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(EditorUiMetrics.SectionSpacing);
            if (EditorUiLayout.PrimaryButton("Open Scene Catalog"))
            {
                SceneCatalogWindow.Open();
            }

            SceneCatalog catalog = (SceneCatalog)target;
            try
            {
                catalog.Validate();
                EditorGUILayout.HelpBox("Catalog runtime data is valid.", MessageType.Info);
            }
            catch (Exception exception)
            {
                EditorGUILayout.HelpBox(exception.Message, MessageType.Error);
            }
        }
    }
}
