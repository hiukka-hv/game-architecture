using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Analytics.Editor
{
    [CustomEditor(typeof(AnalyticsConfig))]
    internal sealed class AnalyticsConfigEditor : UnityEditor.Editor
    {
        private SerializedProperty _collectionEnabled;
        private SerializedProperty _logEventsInEditor;
        private SerializedProperty _queueCapacity;
        private SerializedProperty _batchSize;
        private SerializedProperty _maximumPropertiesPerEvent;
        private SerializedProperty _maximumStringLength;
        private SerializedProperty _analyticsEventChannel;
        private SerializedProperty _userProperties;
        private SerializedProperty _retiredNames;
        private string _validationMessage;
        private MessageType _validationType;
        private bool _showRetiredNames;

        private void OnEnable()
        {
            _collectionEnabled = serializedObject.FindProperty(
                "collectionEnabled");
            _logEventsInEditor = serializedObject.FindProperty(
                "logEventsInEditor");
            _queueCapacity = serializedObject.FindProperty("queueCapacity");
            _batchSize = serializedObject.FindProperty("batchSize");
            _maximumPropertiesPerEvent = serializedObject.FindProperty(
                "maximumPropertiesPerEvent");
            _maximumStringLength = serializedObject.FindProperty(
                "maximumStringLength");
            _analyticsEventChannel = serializedObject.FindProperty(
                "analyticsEventChannel");
            _userProperties = serializedObject.FindProperty("userProperties");
            _retiredNames = serializedObject.FindProperty(
                "retiredUserPropertyNames");
            RefreshValidation();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            bool editorBusy =
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating;
            using (new EditorGUI.DisabledScope(editorBusy))
            {
                EditorUiLayout.DrawSectionHeader("Collection & Delivery");
                EditorGUILayout.PropertyField(_collectionEnabled);
                EditorGUILayout.PropertyField(_logEventsInEditor);
                EditorGUILayout.PropertyField(_queueCapacity);
                EditorGUILayout.PropertyField(_batchSize);
                EditorGUILayout.PropertyField(_maximumPropertiesPerEvent);
                EditorGUILayout.PropertyField(_maximumStringLength);

                EditorGUILayout.Space();
                EditorUiLayout.DrawSectionHeader("Typed Events");
                EditorGUILayout.PropertyField(
                    _analyticsEventChannel,
                    new GUIContent("Event Request Channel"));
                EditorGUILayout.HelpBox(
                    "Gameplay raises immutable AnalyticsEventRequest objects " +
                    "through this optional shared channel. Direct service " +
                    "calls remain available.",
                    MessageType.Info);

                EditorGUILayout.Space();
                DrawUserProperties();
                DrawRetiredNames();
            }

            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed)
            {
                RefreshValidation();
            }

            if (!string.IsNullOrEmpty(_validationMessage))
            {
                EditorGUILayout.Space();
                EditorGUILayout.HelpBox(
                    _validationMessage,
                    _validationType);
            }
        }

        private void DrawUserProperties()
        {
            EditorUiLayout.DrawSectionHeader("User Properties");
            EditorGUILayout.HelpBox(
                "Each property reads its initial value from a Variable and " +
                "updates automatically when that Variable changes.",
                MessageType.Info);

            for (int index = 0; index < _userProperties.arraySize; index++)
            {
                SerializedProperty binding =
                    _userProperties.GetArrayElementAtIndex(index);
                SerializedProperty name = binding.FindPropertyRelative(
                    "propertyName");
                SerializedProperty source = binding.FindPropertyRelative(
                    "source");

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                string previousName = name.stringValue;
                string nextName = EditorGUILayout.DelayedTextField(
                    "Property",
                    previousName);

                using (new EditorGUI.DisabledScope(index == 0))
                {
                    if (EditorUiLayout.CompactButton(
                            "▲",
                            26f,
                            "Move this user property up."))
                    {
                        _userProperties.MoveArrayElement(index, index - 1);
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.EndVertical();
                        serializedObject.ApplyModifiedProperties();
                        RefreshValidation();
                        GUIUtility.ExitGUI();
                    }
                }

                using (new EditorGUI.DisabledScope(
                           index >= _userProperties.arraySize - 1))
                {
                    if (EditorUiLayout.CompactButton(
                            "▼",
                            26f,
                            "Move this user property down."))
                    {
                        _userProperties.MoveArrayElement(index, index + 1);
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.EndVertical();
                        serializedObject.ApplyModifiedProperties();
                        RefreshValidation();
                        GUIUtility.ExitGUI();
                    }
                }

                if (EditorUiLayout.CompactButton(
                        "×",
                        26f,
                        "Remove this user property."))
                {
                    _userProperties.DeleteArrayElementAtIndex(index);
                    Retire(previousName);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    serializedObject.ApplyModifiedProperties();
                    RefreshValidation();
                    GUIUtility.ExitGUI();
                }

                EditorGUILayout.EndHorizontal();

                if (!string.Equals(
                        previousName,
                        nextName,
                        StringComparison.Ordinal))
                {
                    name.stringValue = nextName;
                    Retire(previousName);
                    Unretire(nextName);
                }

                EditorGUILayout.PropertyField(
                    source,
                    new GUIContent("Variable"));
                EditorGUILayout.EndVertical();
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode ||
                       EditorApplication.isCompiling ||
                       EditorApplication.isUpdating))
            {
                if (EditorUiLayout.PrimaryButton("Add User Property"))
                {
                    int index = _userProperties.arraySize;
                    _userProperties.InsertArrayElementAtIndex(index);
                    SerializedProperty binding =
                        _userProperties.GetArrayElementAtIndex(index);
                    binding.FindPropertyRelative("propertyName").stringValue =
                        string.Empty;
                    binding.FindPropertyRelative("source")
                        .objectReferenceValue = null;
                }
            }
        }

        private void DrawRetiredNames()
        {
            _showRetiredNames = EditorGUILayout.Foldout(
                _showRetiredNames,
                $"Retired Names To Clear ({_retiredNames.arraySize})",
                true);
            if (!_showRetiredNames)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                "Keep retired names through the releases that must clear " +
                "values persisted by provider SDKs. Forget a name only when " +
                "older installations no longer need migration.",
                MessageType.None);

            for (int index = 0; index < _retiredNames.arraySize; index++)
            {
                EditorGUILayout.BeginHorizontal();
                SerializedProperty name =
                    _retiredNames.GetArrayElementAtIndex(index);
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField(name.stringValue);
                }

                if (EditorUiLayout.CompactButton("Forget"))
                {
                    _retiredNames.DeleteArrayElementAtIndex(index);
                    EditorGUILayout.EndHorizontal();
                    serializedObject.ApplyModifiedProperties();
                    RefreshValidation();
                    GUIUtility.ExitGUI();
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        private void Retire(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();
            for (int index = 0; index < _userProperties.arraySize; index++)
            {
                string activeName = _userProperties.GetArrayElementAtIndex(index).FindPropertyRelative("propertyName").stringValue;
                if (string.Equals(activeName?.Trim(), normalized, StringComparison.Ordinal))
                {
                    return;
                }
            }

            for (int index = 0; index < _retiredNames.arraySize; index++)
            {
                if (string.Equals(
                        _retiredNames.GetArrayElementAtIndex(index).stringValue?.Trim(),
                        normalized,
                        StringComparison.Ordinal))
                {
                    return;
                }
            }

            int newIndex = _retiredNames.arraySize;
            _retiredNames.InsertArrayElementAtIndex(newIndex);
            _retiredNames.GetArrayElementAtIndex(newIndex).stringValue =
                normalized;
        }

        private void Unretire(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            string normalized = value.Trim();
            for (int index = _retiredNames.arraySize - 1;
                 index >= 0;
                 index--)
            {
                if (string.Equals(
                        _retiredNames.GetArrayElementAtIndex(index).stringValue?.Trim(),
                        normalized,
                        StringComparison.Ordinal))
                {
                    _retiredNames.DeleteArrayElementAtIndex(index);
                }
            }
        }

        private void RefreshValidation()
        {
            try
            {
                ((AnalyticsConfig)target).Validate();
                _validationMessage = "Configuration is valid.";
                _validationType = MessageType.Info;
            }
            catch (Exception exception)
            {
                _validationMessage = exception.Message;
                _validationType = MessageType.Error;
            }
        }
    }
}
