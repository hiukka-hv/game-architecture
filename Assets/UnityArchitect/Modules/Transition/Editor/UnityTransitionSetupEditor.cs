using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Transition.Editor
{
    [CustomEditor(typeof(UnityTransitionSetup))]
    public sealed partial class UnityTransitionSetupEditor :
        UnityEditor.Editor
    {
        private const string DefaultConfigName = "TransitionConfig";
        private const string AdaptiveCanvasScalerTypeName =
            "UnityArchitect.Platforms.Unity.UGUI.Presentation." +
            "UGuiAdaptiveCanvasScaler, " +
            "UnityArchitect.Platforms.Unity.UGUI.Presentation";

        private SerializedProperty _transitionConfig;
        private SerializedProperty _transitionVisual;
        private SerializedProperty _inputBlocker;

        private void OnEnable()
        {
            _transitionConfig =
                serializedObject.FindProperty("transitionConfig");
            _transitionVisual =
                serializedObject.FindProperty("transitionVisual");
            _inputBlocker =
                serializedObject.FindProperty("inputBlocker");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Transition Setup owns one visual driver and one input blocker beneath the consuming project's " +
                "persistent application root. Create Missing Setup uses the built-in CanvasGroup Fade visual when " +
                "no custom visual is assigned.",
                MessageType.Info);

            EditorGUILayout.PropertyField(_transitionConfig, new GUIContent("Config"));
            EditorGUILayout.PropertyField(_transitionVisual, new GUIContent("Visual"));
            EditorGUILayout.PropertyField(_inputBlocker, new GUIContent("Input Blocker"));
            serializedObject.ApplyModifiedProperties();

            var setup = (UnityTransitionSetup)target;
            bool setupComplete = setup.Config != null && setup.Visual != null && setup.InputBlocker != null;
            DrawWarnings(setup, setupComplete);

            EditorGUILayout.Space(8f);
            EditorUiLayout.DrawSectionHeader("Setup Actions");
            DrawActions(setup, setupComplete);
        }

        private static void DrawWarnings(UnityTransitionSetup setup, bool setupComplete)
        {
            if (setup.transform.parent == null)
            {
                EditorGUILayout.HelpBox(
                    "Transition Setup is currently a scene root. If the composition host uses another application " +
                    "root, move this Setup beneath that root before Play Mode.",
                    MessageType.Warning);
            }

            if (setupComplete && HasInvalidPresentationScale(setup))
            {
                EditorGUILayout.HelpBox(
                    "The Transition presentation has a zero or non-finite effective scale. Use Repair Presentation " +
                    "before Play Mode.",
                    MessageType.Error);
            }
        }

        private void DrawActions(UnityTransitionSetup setup, bool setupComplete)
        {
            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Create Missing Setup...",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Repair Presentation",
                EditorUiStyles.CompactButton,
                140f);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Validate Setup",
                EditorUiStyles.PrimaryButton);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!setupComplete && EditorUiLayout.PrimaryButton("Create Missing Setup...", actionWidth))
                {
                    CreateMissingSetup(setup);
                }

                using (new EditorGUI.DisabledScope(!setupComplete))
                {
                    if (EditorUiLayout.CompactButton("Repair Presentation", actionWidth))
                    {
                        RepairPresentation(setup);
                    }

                    if (EditorUiLayout.PrimaryButton("Validate Setup", actionWidth))
                    {
                        ValidateSetup(setup);
                    }
                }
            }
        }

        private void CreateMissingSetup(UnityTransitionSetup setup)
        {
            if (setup == null)
            {
                return;
            }

            try
            {
                TransitionConfig config = setup.Config != null ? setup.Config : ResolveOrCreateConfig();

                if (config == null)
                {
                    return;
                }

                ResolveParts(setup, config, out UnityTransitionVisual visual, out UnityTransitionInputBlocker blocker);
                NormalizePresentation(visual, blocker, config);
                AssignSetup(setup, config, visual, blocker);
                setup.ValidateSetup();
                SchedulePresentationVerification(setup);

                serializedObject.Update();
                Selection.activeObject = visual.gameObject;
                EditorGUIUtility.PingObject(visual.gameObject);
                Debug.Log($"Completed Transition setup for '{setup.name}'.", setup);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, setup);
                EditorUtility.DisplayDialog("Transition Setup", exception.Message, "OK");
            }
        }

        private static void ResolveParts(
            UnityTransitionSetup setup,
            TransitionConfig config,
            out UnityTransitionVisual visual,
            out UnityTransitionInputBlocker inputBlocker)
        {
            visual = setup.Visual != null
                ? setup.Visual
                : FindUniqueInApplicationRoot<UnityTransitionVisual>(setup, "transition visuals");
            inputBlocker = setup.InputBlocker != null
                ? setup.InputBlocker
                : FindUniqueInApplicationRoot<UnityTransitionInputBlocker>(setup, "transition input blockers");

            if (visual == null && inputBlocker == null)
            {
                CreatePresentationCanvas(setup, config, true, out visual, out inputBlocker);
                return;
            }

            if (inputBlocker == null)
            {
                inputBlocker = ResolveOrCreateInputBlocker(setup, visual, config);
            }

            if (visual == null)
            {
                visual = ResolveOrCreateFadeVisual(inputBlocker, config);
            }
        }

        private static void AssignSetup(
            UnityTransitionSetup setup,
            TransitionConfig config,
            UnityTransitionVisual visual,
            UnityTransitionInputBlocker inputBlocker)
        {
            Undo.RecordObject(setup, "Complete Transition Setup");
            var serializedSetup = new SerializedObject(setup);
            serializedSetup.FindProperty("transitionConfig").objectReferenceValue = config;
            serializedSetup.FindProperty("transitionVisual").objectReferenceValue = visual;
            serializedSetup.FindProperty("inputBlocker").objectReferenceValue = inputBlocker;
            serializedSetup.ApplyModifiedProperties();
            EditorUtility.SetDirty(setup);
            EditorSceneManager.MarkSceneDirty(setup.gameObject.scene);
            AssetDatabase.SaveAssets();
        }

        private static void RepairPresentation(UnityTransitionSetup setup)
        {
            try
            {
                NormalizePresentation(setup.Visual, setup.InputBlocker, setup.Config);
                EditorSceneManager.MarkSceneDirty(setup.gameObject.scene);
                setup.ValidateSetup();
                SchedulePresentationVerification(setup);
                Debug.Log(
                    $"Repaired Transition presentation for '{setup.name}'.",
                    setup);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, setup);
                EditorUtility.DisplayDialog("Transition Repair", exception.Message, "OK");
            }
        }

        private static void ValidateSetup(UnityTransitionSetup setup)
        {
            try
            {
                setup.ValidateSetup();
                EditorUtility.DisplayDialog("Transition Validation", "Transition setup is valid.", "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, setup);
                EditorUtility.DisplayDialog("Transition Validation", exception.Message, "OK");
            }
        }
    }
}
