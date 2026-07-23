using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Transition;

namespace Game.Editor
{
    [CustomEditor(typeof(TransitionConfig))]
    internal sealed class TransitionConfigEditor :
        UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty startCovered =
                serializedObject.FindProperty("startCovered");
            SerializedProperty coverDuration =
                serializedObject.FindProperty("coverDuration");
            SerializedProperty revealDuration =
                serializedObject.FindProperty("revealDuration");

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUILayout.PropertyField(startCovered);

                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField(
                    "Animation",
                    EditorStyles.boldLabel);
                EditorGUILayout.PropertyField(coverDuration);
                EditorGUILayout.PropertyField(revealDuration);

                EditorGUILayout.Space(6f);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Match Reveal to Cover"))
                    {
                        revealDuration.floatValue =
                            coverDuration.floatValue;
                    }

                    if (GUILayout.Button("Match Cover to Reveal"))
                    {
                        coverDuration.floatValue =
                            revealDuration.floatValue;
                    }
                }

                if (GUILayout.Button("Set Both Instant"))
                {
                    coverDuration.floatValue = 0f;
                    revealDuration.floatValue = 0f;
                }
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Transition configuration is read-only during Play Mode.",
                    MessageType.Warning);
            }

            serializedObject.ApplyModifiedProperties();

            TransitionConfig config = (TransitionConfig)target;
            EditorGUILayout.HelpBox(
                $"Full cover/reveal cycle: " +
                $"{config.CoverDuration + config.RevealDuration:0.###}s. " +
                (config.StartCovered
                    ? "Startup begins visually covered."
                    : "Startup content must provide the initial visual owner."),
                config.StartCovered
                    ? MessageType.Info
                    : MessageType.Warning);
        }
    }

    [CustomEditor(typeof(UnityTransitionView))]
    internal sealed class UnityTransitionViewEditor :
        UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty canvasGroup =
                serializedObject.FindProperty("canvasGroup");
            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUILayout.PropertyField(canvasGroup);

                if (canvasGroup.objectReferenceValue == null)
                {
                    UnityTransitionView view =
                        (UnityTransitionView)target;
                    CanvasGroup localGroup =
                        view.GetComponent<CanvasGroup>();

                    using (new EditorGUI.DisabledScope(localGroup == null))
                    {
                        if (GUILayout.Button("Assign Local CanvasGroup"))
                        {
                            canvasGroup.objectReferenceValue = localGroup;
                        }
                    }
                }
            }

            serializedObject.ApplyModifiedProperties();

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Transition view references are read-only during Play Mode.",
                    MessageType.Warning);
            }

            try
            {
                ((UnityTransitionView)target).Validate();
                EditorGUILayout.HelpBox(
                    "Transition view hierarchy is valid.",
                    MessageType.Info);
            }
            catch (System.Exception exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }
    }
}
