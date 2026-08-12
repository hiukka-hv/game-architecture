using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Network.Editor
{
    [CustomEditor(typeof(UnityNetworkConfig))]
    public sealed class UnityNetworkConfigEditor :
        UnityEditor.Editor
    {
        private SerializedProperty _mode;
        private SerializedProperty _interfacePollIntervalSeconds;
        private SerializedProperty _connectivityEndpoint;
        private SerializedProperty _connectivityTimeoutSeconds;
        private SerializedProperty _expectedStatusCode;
        private SerializedProperty _onlineCheckIntervalSeconds;
        private SerializedProperty _offlineRetryIntervalSeconds;
        private string _validationMessage;
        private MessageType _validationMessageType;

        private void OnEnable()
        {
            _mode = serializedObject.FindProperty("mode");
            _interfacePollIntervalSeconds =
                serializedObject.FindProperty(
                    "interfacePollIntervalSeconds");
            _connectivityEndpoint =
                serializedObject.FindProperty(
                    "connectivityEndpoint");
            _connectivityTimeoutSeconds =
                serializedObject.FindProperty(
                    "connectivityTimeoutSeconds");
            _expectedStatusCode =
                serializedObject.FindProperty(
                    "expectedStatusCode");
            _onlineCheckIntervalSeconds =
                serializedObject.FindProperty(
                    "onlineCheckIntervalSeconds");
            _offlineRetryIntervalSeconds =
                serializedObject.FindProperty(
                    "offlineRetryIntervalSeconds");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Choose the network behavior without changing module " +
                "composition. Disabled performs no polling or requests; " +
                "Local Interface observes only the platform route; " +
                "Backend Connectivity also probes the configured service.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUILayout.PropertyField(_mode);
                DrawSelectedMode();
            }

            serializedObject.ApplyModifiedProperties();

            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.HelpBox(
                    _validationMessage,
                    _validationMessageType);
            }

            EditorGUILayout.Space(6f);
            if (GUILayout.Button(
                    "Validate Network Config",
                    GUILayout.Height(32f)))
            {
                ValidateConfig();
            }
        }

        private void DrawSelectedMode()
        {
            UnityNetworkMode mode =
                (UnityNetworkMode)_mode.enumValueIndex;

            switch (mode)
            {
                case UnityNetworkMode.Disabled:
                    EditorGUILayout.HelpBox(
                        "No network services, interface polling, endpoint " +
                        "requests, or global network policy are activated.",
                        MessageType.None);
                    return;
                case UnityNetworkMode.LocalInterface:
                    EditorGUILayout.Space(4f);
                    DrawInterfaceOptions();
                    EditorGUILayout.HelpBox(
                        "This mode reports Wi-Fi, carrier, or LAN routing. " +
                        "It does not prove Internet or backend reachability.",
                        MessageType.None);
                    return;
                case UnityNetworkMode.BackendConnectivity:
                    EditorGUILayout.Space(4f);
                    DrawInterfaceOptions();
                    EditorGUILayout.Space(4f);
                    DrawBackendOptions();
                    return;
            }
        }

        private void DrawInterfaceOptions()
        {
            EditorGUILayout.LabelField(
                "Local Interface",
                EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                _interfacePollIntervalSeconds,
                new GUIContent("Poll Interval (Seconds)"));
        }

        private void DrawBackendOptions()
        {
            EditorGUILayout.LabelField(
                "Backend Connectivity",
                EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(
                _connectivityEndpoint,
                new GUIContent("Health Endpoint"));
            EditorGUILayout.PropertyField(
                _connectivityTimeoutSeconds,
                new GUIContent("Timeout (Seconds)"));
            EditorGUILayout.PropertyField(
                _expectedStatusCode,
                new GUIContent("Expected HTTP Status"));
            EditorGUILayout.PropertyField(
                _onlineCheckIntervalSeconds,
                new GUIContent("Online Check Interval (Seconds)"));
            EditorGUILayout.PropertyField(
                _offlineRetryIntervalSeconds,
                new GUIContent("Offline Retry Interval (Seconds)"));

            EditorGUILayout.HelpBox(
                "Use an unauthenticated HTTPS health endpoint owned by " +
                "the game backend. A 204 response without a body is " +
                "recommended.",
                MessageType.None);
        }

        private void ValidateConfig()
        {
            try
            {
                ((UnityNetworkConfig)target).Validate();
                _validationMessage =
                    "Network config is valid for its selected mode.";
                _validationMessageType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
                _validationMessageType = MessageType.Error;
            }
        }
    }
}
