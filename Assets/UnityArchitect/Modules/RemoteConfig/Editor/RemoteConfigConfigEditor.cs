using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Editor
{
    [CustomEditor(typeof(RemoteConfigConfig))]
    internal sealed class RemoteConfigConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       EditorApplication.isCompiling ||
                       EditorApplication.isUpdating))
            {
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("cacheKey"));
                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("source"));
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                RemoteConfigKeyCache.Invalidate();
            }

            SerializedProperty entries =
                serializedObject.FindProperty("entries");
            EditorGUILayout.HelpBox(
                $"{entries.arraySize} declared key(s). Use Remote Config " +
                "Manager to edit defaults and Variable outputs.",
                MessageType.Info);

            if (GUILayout.Button(
                    "Open Remote Config Manager",
                    GUILayout.Height(34f)))
            {
                RemoteConfigManagerWindow.Open(
                    (RemoteConfigConfig)target);
            }

            if (GUILayout.Button("Validate"))
            {
                try
                {
                    ((RemoteConfigConfig)target).Validate();
                    EditorUtility.DisplayDialog(
                        "Remote Config",
                        "Remote Config is valid.",
                        "OK");
                }
                catch (Exception exception)
                {
                    EditorUtility.DisplayDialog(
                        "Remote Config Validation",
                        exception.Message,
                        "OK");
                }
            }
        }
    }
}
