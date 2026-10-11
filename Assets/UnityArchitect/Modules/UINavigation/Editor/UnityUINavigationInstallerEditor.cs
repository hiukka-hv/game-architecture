using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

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
            using (EditorUiProperty.AuthoringBusyScope())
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
        }

        private void DrawInitialScreenRoute()
        {
            var options = UINavigationRouteEditorUtility.GetAssignedScreenOptions(_targets);
            string route = _initialScreenRoute.stringValue;
            int count = UINavigationRouteEditorUtility.CountRouteMatches(options, route);
            string label = string.IsNullOrEmpty(route) ? "<None>" :
                count == 0 ? $"<Missing: {route}>" : count > 1 ? $"<Ambiguous: {route}>" : route;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Initial Screen Route");
                if (GUILayout.Button(label, EditorStyles.popup))
                {
                    serializedObject.ApplyModifiedProperties();
                    PopupWindow.Show(GUILayoutUtility.GetLastRect(), new UINavigationRoutePicker(
                        "Initial Screen Route",
                        UINavigationRouteEditorUtility.GetInitialRouteOptions(options),
                        route,
                        new UnityEngine.Object[] { target },
                        _initialScreenRoute.propertyPath,
                        () =>
                        {
                            if (this == null || target == null)
                            {
                                return Array.Empty<UINavigationRoutePicker.Option>();
                            }
                            serializedObject.Update();
                            return UINavigationRouteEditorUtility.GetInitialRouteOptions(
                                UINavigationRouteEditorUtility.GetAssignedScreenOptions(_targets));
                        },
                        () => this != null && target != null));
                }
            }
            if (!string.IsNullOrEmpty(route) && count != 1)
            {
                EditorGUILayout.HelpBox(
                    count > 1 ? "Multiple screens own this route. Repair the duplicate IDs before selecting it." :
                    "The initial route is not owned by this installer. Select a current route or clear it explicitly.",
                    MessageType.Warning);
            }
        }
    }
}
