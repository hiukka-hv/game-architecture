using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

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

            EditorUiLayout.DrawSectionHeader("Fetch Policy");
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

            EditorUiLayout.DrawSectionHeader("Provider Resources");
            if (EditorUiLayout.CompactButton(
                    "Open Firebase Documentation",
                    184f))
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
