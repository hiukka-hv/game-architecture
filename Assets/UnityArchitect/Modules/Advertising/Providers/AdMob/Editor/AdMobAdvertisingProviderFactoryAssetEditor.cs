using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.AdMob.Editor
{
    [CustomEditor(typeof(AdMobAdvertisingProviderFactoryAsset))]
    public sealed class AdMobAdvertisingProviderFactoryAssetEditor :
        UnityEditor.Editor
    {
        private const string SetupGuideUrl =
            "https://developers.google.com/admob/unity/privacy";
        private const string SettingsMenu =
            "Assets/Google Mobile Ads/Settings...";

        private SerializedProperty _tagForUnderAgeOfConsent;
        private SerializedProperty _debugGeography;
        private SerializedProperty _testDeviceHashedIds;

        private void OnEnable()
        {
            _tagForUnderAgeOfConsent = serializedObject.FindProperty(
                "tagForUnderAgeOfConsent");
            _debugGeography = serializedObject.FindProperty(
                "debugGeography");
            _testDeviceHashedIds = serializedObject.FindProperty(
                "testDeviceHashedIds");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                DrawPropertiesExcluding(
                    serializedObject,
                    "m_Script",
                    "tagForUnderAgeOfConsent",
                    "debugGeography",
                    "testDeviceHashedIds");

                EditorGUILayout.Space();
                EditorUiLayout.DrawSectionHeader(
                    "Google UMP Advertising Consent");
                EditorGUILayout.HelpBox(
                    "UMP updates consent information on startup and shows a " +
                    "published form only when required. Dashboard messages " +
                    "and mediated partners still require explicit setup.",
                    MessageType.Info);
                EditorGUILayout.PropertyField(
                    _tagForUnderAgeOfConsent,
                    new GUIContent("Under Age Of Consent"));
                EditorGUILayout.PropertyField(
                    _debugGeography,
                    new GUIContent("Debug Geography"));
                EditorGUILayout.PropertyField(
                    _testDeviceHashedIds,
                    new GUIContent("Test Device Hashed IDs"));
            }

            if (EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox(
                    "Advertising provider assets cannot be changed while " +
                    "entering or running Play Mode.",
                    MessageType.Warning);
            }

            try
            {
                ((AdMobAdvertisingProviderFactoryAsset)target)
                    .ValidateConsentConfiguration();
                EditorGUILayout.HelpBox(
                    "Google UMP local settings are valid.",
                    MessageType.Info);
            }
            catch (InvalidOperationException exception)
            {
                EditorGUILayout.HelpBox(
                    exception.Message,
                    MessageType.Error);
            }

            EditorGUILayout.Space();
            EditorUiLayout.DrawSectionHeader("Provider Actions");

            float actionWidth = 0f;
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Google Mobile Ads Settings",
                EditorUiStyles.PrimaryButton);
            actionWidth = EditorUiLayout.AccumulateButtonGroupWidth(
                actionWidth,
                "Open Google UMP Setup Guide",
                EditorUiStyles.CompactButton,
                184f);

            if (EditorUiLayout.PrimaryButton(
                    "Open Google Mobile Ads Settings",
                    actionWidth))
            {
                EditorApplication.ExecuteMenuItem(SettingsMenu);
            }

            if (EditorUiLayout.CompactButton(
                    "Open Google UMP Setup Guide",
                    actionWidth))
            {
                Application.OpenURL(SetupGuideUrl);
            }
        }
    }
}
