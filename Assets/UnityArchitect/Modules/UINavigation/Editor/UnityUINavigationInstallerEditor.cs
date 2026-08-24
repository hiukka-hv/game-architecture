using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomEditor(typeof(UnityUINavigationInstaller))]
    public sealed class UnityUINavigationInstallerEditor : UnityEditor.Editor
    {
        private SerializedProperty _initialScreenRoute;
        private SerializedProperty _popupBaseSortingOrder;
        private SerializedProperty _targets;
        private SerializedProperty _catalogs;
        private SerializedProperty _popupRoot;

        private void OnEnable()
        {
            _initialScreenRoute =
                serializedObject.FindProperty("initialScreenRoute");
            _popupBaseSortingOrder =
                serializedObject.FindProperty("popupBaseSortingOrder");
            _targets = serializedObject.FindProperty("targets");
            _catalogs = serializedObject.FindProperty("catalogs");
            _popupRoot = serializedObject.FindProperty("popupRoot");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Resident screens under the same UnitySceneRoot are " +
                "discovered automatically. Use Additional Targets only " +
                "for compatible scene-local screens outside that root.",
                MessageType.Info);
            EditorGUILayout.PropertyField(
                _targets,
                new GUIContent(
                    "Additional Targets",
                    "Optional scene-local resident screens not owned by " +
                    "the installer's UnitySceneRoot."),
                true);
            DrawInitialScreenRoute();
            EditorGUILayout.PropertyField(_catalogs, true);
            EditorGUILayout.PropertyField(_popupRoot);
            EditorGUILayout.PropertyField(_popupBaseSortingOrder);
            DrawPropertiesExcluding(
                serializedObject,
                "m_Script",
                "initialScreenRoute",
                "popupBaseSortingOrder",
                "targets",
                "catalogs",
                "popupRoot");
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawInitialScreenRoute()
        {
            UINavigationRouteEditorUtility.ScreenOption[] options =
                UINavigationRouteEditorUtility.GetAssignedScreenOptions(
                    _targets);
            int currentIndex =
                UINavigationRouteEditorUtility.FindRouteIndex(
                    options,
                    _initialScreenRoute.stringValue);
            bool missing =
                !string.IsNullOrEmpty(_initialScreenRoute.stringValue) &&
                currentIndex < 0;
            GUIContent[] labels =
                UINavigationRouteEditorUtility.BuildLabels(
                    options,
                    _initialScreenRoute.stringValue,
                    missing);
            int displayedIndex = missing
                ? labels.Length - 1
                : currentIndex + 1;
            int nextIndex = EditorGUILayout.Popup(
                new GUIContent("Initial Screen Route"),
                displayedIndex,
                labels);

            if (nextIndex <= 0)
            {
                _initialScreenRoute.stringValue = string.Empty;
            }
            else if (nextIndex <= options.Length)
            {
                _initialScreenRoute.stringValue =
                    options[nextIndex - 1].Route;
            }

            if (missing)
            {
                EditorGUILayout.HelpBox(
                    $"Initial screen route " +
                    $"'{_initialScreenRoute.stringValue}' is not owned by " +
                    "an automatically discovered screen or Additional " +
                    "Target.",
                    MessageType.Warning);
            }
        }
    }
}
