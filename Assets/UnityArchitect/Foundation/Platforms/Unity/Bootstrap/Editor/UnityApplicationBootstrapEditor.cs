using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Editor
{
    [CustomEditor(typeof(UnityApplicationBootstrap))]
    public sealed class UnityApplicationBootstrapEditor : UnityEditor.Editor
    {
        private MessageType _resultType;
        private string _resultMessage;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawDefaultInspector();
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space(8f);
            EditorUiLayout.DrawSectionHeader("Composition Validation");
            EditorGUILayout.HelpBox(
                "Build and dispose a validation application to verify every " +
                "installer, module dependency, service registration, and " +
                "composition validator before entering Play Mode.",
                MessageType.Info);

            bool unavailable =
                !IsCompositionValidationAllowed(
                    EditorApplication.isPlayingOrWillChangePlaymode,
                    EditorApplication.isCompiling,
                    EditorApplication.isUpdating);

            using (new EditorGUI.DisabledScope(unavailable))
            {
                if (EditorUiLayout.PrimaryButton("Validate Composition"))
                {
                    ValidateComposition();
                }
            }

            if (unavailable)
            {
                EditorGUILayout.HelpBox(
                    "Composition validation is unavailable while Unity is " +
                    "playing, compiling, or updating.",
                    MessageType.Warning);
            }
            else if (!string.IsNullOrEmpty(_resultMessage))
            {
                EditorGUILayout.HelpBox(_resultMessage, _resultType);
            }
        }

        private void ValidateComposition()
        {
            try
            {
                ((UnityApplicationBootstrap)target).ValidateComposition();
                _resultType = MessageType.Info;
                _resultMessage = "Application composition is valid.";
            }
            catch (Exception exception)
            {
                _resultType = MessageType.Error;
                _resultMessage = exception.Message;
                Debug.LogException(exception, target);
            }
        }

        private static bool IsCompositionValidationAllowed(
            bool isPlayingOrWillChangePlaymode,
            bool isCompiling,
            bool isUpdating)
        {
            return !isPlayingOrWillChangePlaymode &&
                   !isCompiling &&
                   !isUpdating;
        }
    }
}
