using System;
using Game.Persistent;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(PlayerProgressCloudConfig), true)]
    public sealed class PlayerProgressCloudConfigEditor : UnityEditor.Editor
    {
        private static readonly string[] PlatformIds = { "editor", "android", "ios", "windows", "macos", "linux" };
        private static readonly string[] PlatformNames = { "Unity Editor", "Android", "iOS", "Windows", "macOS", "Linux" };
        private static readonly GUIContent AutoSaveLabel = new GUIContent("Auto Save Cloud");
        private static readonly GUIContent IntervalLabel = new GUIContent("Interval (seconds)");
        private static readonly GUIContent PlatformsLabel = new GUIContent("Platform IDs");
        private string _validationError;
        private bool _isQueued;
        private bool _showAdvancedPlatforms;
        private int _selectedLogin;
        private string[] _loginLabels = Array.Empty<string>();
        private bool[] _supportedPlatforms = new bool[6];

        internal bool ShowManagerButton { get; set; } = true;

        private void OnEnable()
        {
            EditorApplication.projectChanged += QueueValidation;
            Undo.undoRedoPerformed += QueueValidation;
            RefreshValidation();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= QueueValidation;
            Undo.undoRedoPerformed -= QueueValidation;
            EditorApplication.delayCall -= RefreshValidation;
        }

        public override void OnInspectorGUI()
        {
            if (ShowManagerButton && EditorUiLayout.CompactButton("Open Progress Manager"))
            {
                PlayerProgressManagerWindow.Open((PlayerProgressCloudConfig)target);
                GUIUtility.ExitGUI();
            }
            serializedObject.Update();
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                EditorGUILayout.HelpBox("Stop Play Mode and wait for compilation/import to edit.", MessageType.Info);
            }
            using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit))
            {
                DrawPropertiesExcluding(serializedObject, "m_Script", "logins", "autoSave");
                SerializedProperty logins = serializedObject.FindProperty("logins");
                EditorUiLayout.DrawSectionHeader("Login providers");
                if (logins.arraySize > 0 && _loginLabels.Length == logins.arraySize)
                {
                    int next = EditorGUILayout.Popup(_selectedLogin, _loginLabels);
                    if (next != _selectedLogin)
                    {
                        _selectedLogin = next;
                        RefreshPlatforms();
                    }
                    SerializedProperty entry = logins.GetArrayElementAtIndex(_selectedLogin);
                    SerializedProperty provider = entry.FindPropertyRelative("provider");
                    EditorGUILayout.PropertyField(provider);
                    if (provider.objectReferenceValue != null && EditorUiLayout.CompactButton("Open login Inspector"))
                    {
                        Selection.activeObject = provider.objectReferenceValue;
                    }
                    DrawPlatforms(entry.FindPropertyRelative("platforms"));
                    if (EditorUiLayout.CompactButton("Remove selected login"))
                    {
                        logins.DeleteArrayElementAtIndex(_selectedLogin);
                    }
                }
                else if (logins.arraySize == 0)
                {
                    EditorGUILayout.HelpBox("Add a login supported by this cloud, then choose its platforms. " +
                        "Existing legacy login references remain active until a new login list is configured.",
                        MessageType.Info);
                }
                if (EditorUiLayout.CompactButton("Add login"))
                {
                    _selectedLogin = logins.arraySize++;
                    SerializedProperty entry = logins.GetArrayElementAtIndex(_selectedLogin);
                    entry.FindPropertyRelative("provider").objectReferenceValue = null;
                    entry.FindPropertyRelative("platforms").arraySize = 0;
                }
                EditorUiLayout.DrawSectionHeader("Cloud auto-save");
                SerializedProperty autoSave = serializedObject.FindProperty("autoSave");
                SerializedProperty enabled = autoSave.FindPropertyRelative("isEnabled");
                EditorGUILayout.PropertyField(enabled, AutoSaveLabel);
                if (enabled.boolValue)
                {
                    EditorGUILayout.PropertyField(autoSave.FindPropertyRelative("intervalSeconds"), IntervalLabel);
                }
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                QueueValidation();
            }
            if (!string.IsNullOrEmpty(_validationError))
            {
                EditorGUILayout.HelpBox(_validationError, MessageType.Error);
            }
        }

        private void DrawPlatforms(SerializedProperty property)
        {
            EditorGUILayout.LabelField("Supported login platforms", EditorStyles.wordWrappedLabel);
            for (int index = 0; index < PlatformIds.Length; index++)
            {
                int selectedIndex = FindPlatform(property, PlatformIds[index]);
                bool isSelected = selectedIndex >= 0;
                using (new EditorGUI.DisabledScope(!_supportedPlatforms[index] && !isSelected))
                {
                    bool next = EditorGUILayout.ToggleLeft(PlatformNames[index], isSelected);
                    if (next == isSelected)
                    {
                        continue;
                    }
                    if (next)
                    {
                        int addedIndex = property.arraySize++;
                        property.GetArrayElementAtIndex(addedIndex).stringValue = PlatformIds[index];
                    }
                    else
                    {
                        property.DeleteArrayElementAtIndex(selectedIndex);
                    }
                }
            }
            _showAdvancedPlatforms = EditorGUILayout.Foldout(
                _showAdvancedPlatforms, "Advanced platform IDs", true);
            if (_showAdvancedPlatforms)
            {
                EditorGUILayout.HelpBox(
                    "Use the checkboxes above for standard platforms. Edit IDs only when adding a custom platform.",
                    MessageType.Info);
                EditorGUILayout.PropertyField(property, PlatformsLabel, true);
            }
        }

        private static int FindPlatform(SerializedProperty property, string platform)
        {
            for (int index = 0; index < property.arraySize; index++)
            {
                if (property.GetArrayElementAtIndex(index).stringValue == platform)
                {
                    return index;
                }
            }
            return -1;
        }

        private void QueueValidation()
        {
            if (_isQueued)
            {
                return;
            }
            _isQueued = true;
            EditorApplication.delayCall += RefreshValidation;
        }

        private void RefreshValidation()
        {
            EditorApplication.delayCall -= RefreshValidation;
            _isQueued = false;
            if (target == null)
            {
                return;
            }
            serializedObject.Update();
            SerializedProperty logins = serializedObject.FindProperty("logins");
            _selectedLogin = Mathf.Clamp(_selectedLogin, 0, Math.Max(0, logins.arraySize - 1));
            _loginLabels = new string[logins.arraySize];
            for (int index = 0; index < logins.arraySize; index++)
            {
                UnityEngine.Object provider = logins.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("provider").objectReferenceValue;
                _loginLabels[index] = (index + 1) + ". " + (provider == null ? "Missing provider" : provider.name);
            }
            RefreshPlatforms();
            _validationError = null;
            try
            {
                ((PlayerProgressCloudConfig)target).Validate();
            }
            catch (Exception error)
            {
                _validationError = error.Message;
            }
            Repaint();
        }

        private void RefreshPlatforms()
        {
            Array.Clear(_supportedPlatforms, 0, _supportedPlatforms.Length);
            SerializedProperty logins = serializedObject.FindProperty("logins");
            if (_selectedLogin >= logins.arraySize)
            {
                return;
            }
            PlayerLoginProviderConfig provider = logins.GetArrayElementAtIndex(_selectedLogin)
                .FindPropertyRelative("provider").objectReferenceValue as PlayerLoginProviderConfig;
            if (provider == null)
            {
                return;
            }
            for (int index = 0; index < PlatformIds.Length; index++)
            {
                _supportedPlatforms[index] = provider.SupportsHost(PlatformIds[index]);
            }
        }
    }
}
