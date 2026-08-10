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

            EditorGUILayout.PropertyField(_targets, true);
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
                    "an assigned target.",
                    MessageType.Warning);
            }
        }
    }
}
