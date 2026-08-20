using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.RemoteConfig.Firebase.Editor
{
    [CustomEditor(typeof(FirebaseRemoteConfigSourceAsset))]
    internal sealed class FirebaseRemoteConfigSourceAssetEditor :
        UnityEditor.Editor
    {
        private const string DocumentationUrl =
            "https://firebase.google.com/docs/remote-config/unity/get-started";

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty policy =
                serializedObject.FindProperty("fetchPolicy");
            bool locked = EditorApplication.isPlayingOrWillChangePlaymode ||
                          EditorApplication.isCompiling ||
                          EditorApplication.isUpdating;

            using (new EditorGUI.DisabledScope(locked))
            {
                EditorGUILayout.PropertyField(policy);
                if ((FirebaseRemoteConfigFetchPolicy)
                    policy.enumValueIndex ==
                    FirebaseRemoteConfigFetchPolicy.Custom)
                {
                    EditorGUILayout.PropertyField(
                        serializedObject.FindProperty(
                            "customMinimumFetchIntervalHours"));
                }

                EditorGUILayout.PropertyField(
                    serializedObject.FindProperty("fetchTimeoutSeconds"));
            }

            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox(
                GetPolicyDescription(
                    (FirebaseRemoteConfigFetchPolicy)
                    policy.enumValueIndex),
                MessageType.Info);

            if (GUILayout.Button("Open Firebase Remote Config Documentation"))
            {
                Application.OpenURL(DocumentationUrl);
            }
        }

        private static string GetPolicyDescription(
            FirebaseRemoteConfigFetchPolicy policy)
        {
            switch (policy)
            {
                case FirebaseRemoteConfigFetchPolicy.Production:
                    return "Production uses Firebase's 12-hour minimum " +
                           "fetch interval.";
                case FirebaseRemoteConfigFetchPolicy.Development:
                    return "Development permits every startup refresh to " +
                           "contact the backend.";
                case FirebaseRemoteConfigFetchPolicy.Custom:
                    return "Custom uses the configured minimum fetch " +
                           "interval.";
                default:
                    return "The selected fetch policy is invalid.";
            }
        }
    }
}
