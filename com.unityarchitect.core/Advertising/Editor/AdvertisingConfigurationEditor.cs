using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    [CustomEditor(typeof(AdvertisingConfiguration))]
    public sealed class AdvertisingConfigurationEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty catalog =
                serializedObject.FindProperty("catalog");
            SerializedProperty consentEnabled =
                serializedObject.FindProperty("consentEnabled");
            SerializedProperty primaryConsentProvider =
                serializedObject.FindProperty("primaryConsentProvider");
            SerializedProperty accessPolicyFactory =
                serializedObject.FindProperty("accessPolicyFactory");

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    "Script",
                    MonoScript.FromScriptableObject((AdvertisingConfiguration)target),
                    typeof(MonoScript),
                    false);
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(catalog, new GUIContent("Catalog"));
                AdvertisingConfigurationEditorGUI.DrawConsentFields(catalog, consentEnabled, primaryConsentProvider);
                EditorGUILayout.PropertyField(
                    accessPolicyFactory,
                    new GUIContent(
                        "Access Policy (Optional)",
                        "Optional global advertising gate. When empty, all configured placements remain eligible before their own show conditions are evaluated."));
            }

            if (serializedObject.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(target);
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .Invalidate();
            }

            if (consentEnabled.boolValue &&
                primaryConsentProvider.objectReferenceValue is
                    UnityAdvertisingProviderFactoryAsset provider)
            {
                AdvertisingConsentProviderEditorIntegrationRegistry
                    .DrawStatus(provider);
            }
        }
    }
}
