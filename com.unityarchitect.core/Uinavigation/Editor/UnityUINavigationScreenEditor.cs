using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    [CustomEditor(typeof(UnityUINavigationScreen), true)]
    public sealed class UnityUINavigationScreenEditor : UnityEditor.Editor
    {
        private SerializedProperty _route;
        private SerializedProperty _canvasGroup;
        private SerializedProperty _visualRoot;
        private SerializedProperty _transition;
        private SerializedProperty _hideWhenPaused;

        private void OnEnable()
        {
            _route = serializedObject.FindProperty("route");
            _canvasGroup = serializedObject.FindProperty("canvasGroup");
            _visualRoot = serializedObject.FindProperty("visualRoot");
            _transition = serializedObject.FindProperty("transition");
            _hideWhenPaused = serializedObject.FindProperty("hideWhenPaused");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Script",
                    MonoScript.FromMonoBehaviour(
                        (UnityUINavigationScreen)target),
                    typeof(MonoScript),
                    false);
                EditorGUILayout.LabelField("Layer", "Screen");
            }

            DrawRouteIdentity();
            EditorGUILayout.PropertyField(_canvasGroup);
            EditorGUILayout.PropertyField(_visualRoot);
            EditorGUILayout.PropertyField(
                _transition,
                new GUIContent("Transition", "None uses an immediate transition."));
            EditorGUILayout.PropertyField(_hideWhenPaused);
            DrawPropertiesExcluding(
                serializedObject,
                "m_Script",
                "route",
                "canvasGroup",
                "visualRoot",
                "transition",
                "hideWhenPaused");
            serializedObject.ApplyModifiedProperties();
        }

        private void DrawRouteIdentity()
        {
            using (EditorUiPage.Card("Route Identity"))
            {
                string route = _route.stringValue;
                string[] choices = string.IsNullOrWhiteSpace(route)
                    ? new[] { "<None>" }
                    : new[] { route };

                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.Popup("Route ID", 0, choices);
                    }

                    using (new EditorGUI.DisabledScope(
                               EditorApplication.isPlayingOrWillChangePlaymode))
                    {
                        if (!string.IsNullOrWhiteSpace(route))
                        {
                            if (EditorUiLayout.CompactButton(
                                    "Rename...",
                                    84f))
                            {
                                serializedObject.ApplyModifiedProperties();
                                UINavigationRouteRenameWindow.Open(
                                    (UnityUINavigationScreen)target);
                            }
                        }
                        else if (EditorUiLayout.CompactButton(
                                     "Generate",
                                     84f))
                        {
                            GenerateRoute();
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(route) &&
                    !UINavigationRouteEditorUtility.IsRegistered(
                        (UnityUINavigationScreen)target))
                {
                    EditorGUILayout.HelpBox(
                        "This screen route is not registered. Place it under " +
                        "the same UnitySceneRoot as a loaded UI Navigation " +
                        "Installer, or add it to that installer's Additional " +
                        "Targets before selecting it from [ScreenRoute].",
                        MessageType.Warning);
                }
            }
        }

        private void GenerateRoute()
        {
            string generated = UINavigationRouteEditorUtility
                .BuildDefaultScreenRoute(
                    ((UnityUINavigationScreen)target).name);

            if (TryGetDuplicateOwner(generated, out string duplicateOwner))
            {
                EditorUtility.DisplayDialog(
                    "Generate Screen Route",
                    $"Screen route '{generated}' is already owned " +
                    $"by '{duplicateOwner}'. Rename this GameObject " +
                    "before generating its route.",
                    "OK");
            }
            else
            {
                _route.stringValue = generated;
            }
        }

        private bool TryGetDuplicateOwner(
            string generated,
            out string duplicateOwner)
        {
            return UINavigationRouteEditorUtility
                .TryGetLoadedScreenRouteOwner(
                    generated,
                    (UnityUINavigationScreen)target,
                    out duplicateOwner);
        }
    }
}
