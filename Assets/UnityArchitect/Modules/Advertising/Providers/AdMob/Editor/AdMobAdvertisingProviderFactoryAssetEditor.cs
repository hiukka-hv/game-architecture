using System;
using UnityEditor;
using UnityEngine;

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
                EditorGUILayout.LabelField(
                    "Google UMP Advertising Consent",
                    EditorStyles.boldLabel);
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

            if (GUILayout.Button("Open Google Mobile Ads Settings"))
            {
                EditorApplication.ExecuteMenuItem(SettingsMenu);
            }

            if (GUILayout.Button("Open Google UMP Setup Guide"))
            {
                Application.OpenURL(SetupGuideUrl);
            }
        }
    }
}
