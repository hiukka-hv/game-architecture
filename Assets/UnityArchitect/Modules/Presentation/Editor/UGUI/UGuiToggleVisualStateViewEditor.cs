using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    [CustomEditor(typeof(UGuiToggleVisualStateView))]
    internal sealed class UGuiToggleVisualStateViewEditor : UnityEditor.Editor
    {
        private UGuiToggleVisualStateView.VisualState _previewState;

        private void OnEnable()
        {
            UGuiToggleVisualStateView view =
                target as UGuiToggleVisualStateView;
            if (view != null)
            {
                _previewState = view.ResolveCurrentState();
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawPropertiesExcluding(serializedObject, "m_Script");
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            DrawValidation((UGuiToggleVisualStateView)target);
            EditorGUILayout.Space();
            DrawPreview((UGuiToggleVisualStateView)target);
        }

        private static void DrawValidation(UGuiToggleVisualStateView view)
        {
            try
            {
                view.ValidateConfiguration();
                EditorGUILayout.HelpBox(
                    "Visual state configuration is valid.",
                    MessageType.Info);
            }
            catch (InvalidOperationException exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }
        }

        private void DrawPreview(UGuiToggleVisualStateView view)
        {
            EditorGUILayout.LabelField(
                "Editor Preview",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Preview applies the same sprite, tint, and active-object " +
                "path used at runtime. The operation is Undoable.",
                MessageType.None);

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                EditorGUI.BeginChangeCheck();
                UGuiToggleVisualStateView.VisualState nextState =
                    (UGuiToggleVisualStateView.VisualState)
                    EditorGUILayout.EnumPopup("State", _previewState);
                if (EditorGUI.EndChangeCheck())
                {
                    _previewState = nextState;
                    ApplyPreview(view, _previewState);
                }

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Preview State"))
                {
                    ApplyPreview(view, _previewState);
                }

                if (GUILayout.Button("Use Runtime State"))
                {
                    ApplyPreview(view, view.ResolveCurrentState());
                }

                EditorGUILayout.EndHorizontal();
            }

            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox(
                    "Editor preview is disabled while runtime owns state.",
                    MessageType.Info);
            }
        }

        private static void ApplyPreview(
            UGuiToggleVisualStateView view,
            UGuiToggleVisualStateView.VisualState state)
        {
            UnityEngine.Object[] targets = CollectPreviewTargets(view);
            Undo.RecordObjects(targets, $"Preview UGUI {state} State");
            if (!ApplyToggleState(view, state))
            {
                view.PreviewState(state);
            }

            for (int index = 0; index < targets.Length; index++)
            {
                UnityEngine.Object previewTarget = targets[index];
                EditorUtility.SetDirty(previewTarget);
                PrefabUtility.RecordPrefabInstancePropertyModifications(
                    previewTarget);
            }

            SceneView.RepaintAll();
        }

        private static bool ApplyToggleState(
            UGuiToggleVisualStateView view,
            UGuiToggleVisualStateView.VisualState state)
        {
            if (state != UGuiToggleVisualStateView.VisualState.Off &&
                state != UGuiToggleVisualStateView.VisualState.On)
            {
                return false;
            }

            bool isOn = state == UGuiToggleVisualStateView.VisualState.On;
            UGuiSwitchView switchView = view.GetComponent<UGuiSwitchView>();
            if (switchView != null)
            {
                switchView.SetIsOn(isOn);
                return true;
            }

            UGuiToggleView toggleView = view.GetComponent<UGuiToggleView>();
            if (toggleView != null)
            {
                toggleView.SetIsOn(isOn);
                return true;
            }

            return false;
        }

        private static UnityEngine.Object[] CollectPreviewTargets(
            UGuiToggleVisualStateView view)
        {
            List<UnityEngine.Object> targets =
                new List<UnityEngine.Object>(view.GetPreviewTargets());
            AddUnique(targets, view.GetComponent<Toggle>());

            UGuiSwitchView switchView = view.GetComponent<UGuiSwitchView>();
            AddUnique(targets, switchView);
            if (switchView != null)
            {
                SerializedObject serializedSwitch =
                    new SerializedObject(switchView);
                SerializedProperty handle =
                    serializedSwitch.FindProperty("handle");
                AddUnique(targets, handle?.objectReferenceValue);
            }

            AddUnique(targets, view.GetComponent<UGuiToggleView>());
            return targets.ToArray();
        }

        private static void AddUnique(
            ICollection<UnityEngine.Object> targets,
            UnityEngine.Object value)
        {
            if (value != null && !targets.Contains(value))
            {
                targets.Add(value);
            }
        }
    }
}
