using System;
using System.Collections.Generic;
using Game.Persistent;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(PlayerProgressCloudConfig), true)]
    public sealed class PlayerProgressCloudConfigEditor : UnityEditor.Editor
    {
        private static readonly GUIContent AutoSaveLabel = new GUIContent("Auto Save Cloud");
        private static readonly GUIContent IntervalLabel = new GUIContent("Interval (seconds)");
        private static readonly GUIContent PlatformsLabel = new GUIContent("Platform IDs");
        private string _validationError;
        private bool _isQueued;
        private bool _showAdvancedPlatforms;
        private int _selectedLogin;
        private string[] _loginLabels = Array.Empty<string>();
        private IReadOnlyList<PlayerLoginPlatformDescriptor> _platforms = Array.Empty<PlayerLoginPlatformDescriptor>();
        private bool[] _supportedPlatforms = Array.Empty<bool>();
        private string _platformError;

        internal bool ShowManagerButton { get; set; } = true;

        private void OnEnable()
        {
            EditorApplication.projectChanged += QueueValidation;
            Undo.undoRedoPerformed += QueueValidation;
            Undo.postprocessModifications += OnModifications;
            RefreshValidation();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= QueueValidation;
            Undo.undoRedoPerformed -= QueueValidation;
            Undo.postprocessModifications -= OnModifications;
            EditorApplication.delayCall -= RefreshValidation;
        }

        public override void OnInspectorGUI()
        {
            if (ShowManagerButton && EditorUiLayout.CompactButton("Open Progress Manager"))
            {
                PlayerProgressManagerWindow.Open((PlayerProgressCloudConfig)target);
                GUIUtility.ExitGUI();
            }
            PlayerProgressLookupConfig lookup = ((PlayerProgressCloudConfig)target).LookupProvider;
            if (lookup != null && EditorUiLayout.CompactButton("Open Lookup Setup"))
            {
                Selection.activeObject = lookup;
                GUIUtility.ExitGUI();
            }
            serializedObject.Update();
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                EditorUiPage.Hint("Stop Play Mode and wait for compilation/import to edit.");
            }
            using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit))
            {
                DrawPropertiesExcluding(serializedObject, "m_Script", "logins", "autoSave");
                DrawLogins(serializedObject.FindProperty("logins"));
                DrawAutoSave(serializedObject.FindProperty("autoSave"));
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                QueueValidation();
            }
            if (!string.IsNullOrEmpty(_platformError))
            {
                EditorGUILayout.HelpBox(_platformError, MessageType.Error);
            }
            if (!string.IsNullOrEmpty(_validationError) && _validationError != _platformError)
            {
                EditorGUILayout.HelpBox(_validationError, MessageType.Error);
            }
        }

        private void DrawLogins(SerializedProperty logins)
        {
            using (EditorUiPage.Card("Login providers"))
            {
                if (logins.arraySize > 0 && _loginLabels.Length == logins.arraySize)
                {
                    DrawSelectedLogin(logins);
                }
                else if (logins.arraySize == 0)
                {
                    EditorUiPage.Hint("Add a login supported by this cloud, then choose its platforms. " +
                        "Existing legacy login references remain active until a new login list is configured.");
                }
                if (EditorUiLayout.CompactButton("Add login"))
                {
                    _selectedLogin = logins.arraySize++;
                    SerializedProperty entry = logins.GetArrayElementAtIndex(_selectedLogin);
                    entry.FindPropertyRelative("provider").objectReferenceValue = null;
                    entry.FindPropertyRelative("platforms").arraySize = 0;
                }
            }
        }

        private void DrawSelectedLogin(SerializedProperty logins)
        {
            int next = EditorGUILayout.Popup(_selectedLogin, _loginLabels);
            if (next != _selectedLogin)
            {
                _selectedLogin = next;
                RefreshPlatforms();
            }
            SerializedProperty entry = logins.GetArrayElementAtIndex(_selectedLogin);
            SerializedProperty provider = entry.FindPropertyRelative("provider");
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(provider);
            if (EditorGUI.EndChangeCheck())
            {
                RefreshPlatforms();
            }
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

        private static void DrawAutoSave(SerializedProperty autoSave)
        {
            using (EditorUiPage.Card("Cloud auto-save"))
            {
                SerializedProperty enabled = autoSave.FindPropertyRelative("isEnabled");
                EditorGUILayout.PropertyField(enabled, AutoSaveLabel);
                if (enabled.boolValue)
                {
                    EditorGUILayout.PropertyField(autoSave.FindPropertyRelative("intervalSeconds"), IntervalLabel);
                }
            }
        }

        private void DrawPlatforms(SerializedProperty property)
        {
            EditorGUILayout.LabelField("Supported login platforms", EditorStyles.wordWrappedLabel);
            for (int index = 0; index < _platforms.Count; index++)
            {
                int selectedIndex = FindPlatform(property, _platforms[index].Id);
                bool isSelected = selectedIndex >= 0;
                using (new EditorGUI.DisabledScope(!_supportedPlatforms[index] && !isSelected))
                {
                    bool next = EditorGUILayout.ToggleLeft(_platforms[index].DisplayName, isSelected);
                    if (next == isSelected)
                    {
                        continue;
                    }
                    if (next)
                    {
                        int addedIndex = property.arraySize++;
                        property.GetArrayElementAtIndex(addedIndex).stringValue = _platforms[index].Id;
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
                EditorUiPage.Hint(
                    "Use the catalog checkboxes above. Unknown IDs are preserved here for repair. " +
                    "A custom platform requires an execution mapping in this cloud's PlatformCatalog.");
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

        private UndoPropertyModification[] OnModifications(UndoPropertyModification[] modifications)
        {
            foreach (UndoPropertyModification modification in modifications)
            {
                UnityEngine.Object changed = modification.currentValue.target;
                if (changed == target || changed is PlayerLoginProviderConfig)
                {
                    QueueValidation();
                    break;
                }
            }
            return modifications;
        }

        private void RefreshPlatforms()
        {
            _platformError = null;
            _platforms = Array.Empty<PlayerLoginPlatformDescriptor>();
            _supportedPlatforms = Array.Empty<bool>();
            try
            {
                PlayerLoginPlatformCatalog catalog = ((PlayerProgressCloudConfig)target).PlatformCatalog ??
                    throw new InvalidOperationException("This cloud requires a platform catalog.");
                _platforms = catalog.Platforms;
                _supportedPlatforms = new bool[_platforms.Count];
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
                for (int index = 0; index < _platforms.Count; index++)
                {
                    _supportedPlatforms[index] = ((PlayerProgressCloudConfig)target)
                        .SupportsLoginOnPlatform(provider, _platforms[index].Id);
                }
            }
            catch (Exception error)
            {
                Array.Clear(_supportedPlatforms, 0, _supportedPlatforms.Length);
                _platformError = error.Message;
            }
        }
    }
}
