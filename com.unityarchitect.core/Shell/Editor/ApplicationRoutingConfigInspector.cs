using System;
using System.Collections.Generic;
using Game.ApplicationRouting;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(ApplicationRoutingConfig))]
    internal sealed class ApplicationRoutingConfigInspector : UnityEditor.Editor
    {
        private ReorderableList _overrides;
        private IReadOnlyList<ApplicationRoute> _routes;
        private GUIContent[] _routeLabels;
        private string _validationMessage;
        private bool _needsRefresh = true;
        private bool _showProgress;

        private void OnEnable()
        {
            _overrides = new ReorderableList(serializedObject,
                serializedObject.FindProperty("routeOverrides"), false, true, true, true);
            _overrides.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Route Overrides");
            _overrides.elementHeightCallback = OverrideHeight;
            _overrides.drawElementCallback = DrawOverride;
            _overrides.onAddCallback = list =>
            {
                int index = list.serializedProperty.arraySize++;
                SerializedProperty entry = list.serializedProperty.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("fromRoute").objectReferenceValue = null;
                entry.FindPropertyRelative("toRoute").objectReferenceValue = null;
                entry.FindPropertyRelative("loadingScene").objectReferenceValue = null;
                entry.FindPropertyRelative("customTiming").boolValue = false;
                list.index = index;
            };
            Undo.undoRedoPerformed += Invalidate;
            EditorApplication.projectChanged += Invalidate;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Invalidate;
            EditorApplication.projectChanged -= Invalidate;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("startupLoadingScene"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("navigationLoadingScene"),
                    new GUIContent("Default Loading", "Used by every pair without an override."));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("initialRoute"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("routes"), true);
                if (serializedObject.ApplyModifiedProperties())
                {
                    _needsRefresh = true;
                }
                if (_needsRefresh)
                {
                    RefreshChoicesAndValidation();
                }

                EditorGUILayout.Space(EditorUiMetrics.InnerSpacing);
                EditorUiPage.Hint(
                    "Unlisted pairs use Default Loading. From → To is directional; " +
                    "the return trip uses its own rule. Scene Override replaces Default Loading; " +
                    "None uses the same transition-only flow as an empty Default Loading. " +
                    "Custom Timing gives the pair its own cover and reveal seconds instead of the Transition Config's.");
                _overrides.DoLayoutList();

                _showProgress = EditorGUILayout.Foldout(_showProgress, "Progress Weights", true);
                if (_showProgress)
                {
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("sceneLoadProgressWeight"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("routePreparationProgressWeight"));
                    EditorGUILayout.PropertyField(serializedObject.FindProperty("routeCommitProgressWeight"));
                }
                if (serializedObject.ApplyModifiedProperties())
                {
                    RefreshChoicesAndValidation();
                    Repaint();
                }
            }
            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.HelpBox(_validationMessage, MessageType.Error);
            }
        }

        private void DrawOverride(Rect rect, int index, bool isActive, bool isFocused)
        {
            SerializedProperty entry = _overrides.serializedProperty.GetArrayElementAtIndex(index);
            rect.y += 3f;
            rect.height = EditorGUIUtility.singleLineHeight;
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Min(100f, rect.width * 0.4f);
            try
            {
                DrawRoute(rect, entry.FindPropertyRelative("fromRoute"), "From");
                rect.y += rect.height + 3f;
                DrawRoute(rect, entry.FindPropertyRelative("toRoute"), "To");
                rect.y += rect.height + 3f;
                EditorGUI.PropertyField(rect, entry.FindPropertyRelative("loadingScene"),
                    new GUIContent("Scene Override",
                        "None uses transition only; an assigned GameScene owns loading presentation."));
                rect.y += rect.height + 3f;
                SerializedProperty customTiming = entry.FindPropertyRelative("customTiming");
                EditorGUI.PropertyField(rect, customTiming);
                if (customTiming.boolValue)
                {
                    rect.y += rect.height + 3f;
                    EditorGUI.PropertyField(rect, entry.FindPropertyRelative("coverDuration"));
                    rect.y += rect.height + 3f;
                    EditorGUI.PropertyField(rect, entry.FindPropertyRelative("revealDuration"));
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
        }

        private float OverrideHeight(int index)
        {
            SerializedProperty entry = _overrides.serializedProperty.GetArrayElementAtIndex(index);
            int lines = entry.FindPropertyRelative("customTiming").boolValue ? 6 : 4;
            return lines * (EditorGUIUtility.singleLineHeight + 3f) + 6f;
        }

        private void DrawRoute(Rect rect, SerializedProperty property, string label)
        {
            GUIContent content = new GUIContent(label);
            EditorGUI.BeginProperty(rect, content, property);
            try
            {
                int selected = 0;
                for (int index = 0; index < _routes.Count; index++)
                {
                    if (_routes[index] != null && _routes[index] == property.objectReferenceValue)
                    {
                        selected = index + 1;
                        break;
                    }
                }
                GUIContent[] labels = _routeLabels;
                if (selected == 0 && property.objectReferenceValue != null)
                {
                    labels = (GUIContent[])_routeLabels.Clone();
                    labels[0] = new GUIContent("Unregistered: " + property.objectReferenceValue.name);
                }
                EditorGUI.BeginChangeCheck();
                int chosen = EditorGUI.Popup(rect, content, selected, labels);
                if (EditorGUI.EndChangeCheck())
                {
                    property.objectReferenceValue = chosen == 0 ? null : _routes[chosen - 1];
                }
            }
            finally
            {
                EditorGUI.EndProperty();
            }
        }

        private void Invalidate()
        {
            _needsRefresh = true;
            Repaint();
        }

        private void RefreshChoicesAndValidation()
        {
            ApplicationRoutingConfig config = (ApplicationRoutingConfig)target;
            _routes = config.GetRoutes();
            _routeLabels = new GUIContent[_routes.Count + 1];
            _routeLabels[0] = new GUIContent("Select route");
            for (int index = 0; index < _routes.Count; index++)
            {
                ApplicationRoute route = _routes[index];
                _routeLabels[index + 1] = new GUIContent(route == null ? "Missing route" : route.Id);
            }
            try
            {
                config.Validate();
                _validationMessage = null;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
            }
            _needsRefresh = false;
        }
    }
}
