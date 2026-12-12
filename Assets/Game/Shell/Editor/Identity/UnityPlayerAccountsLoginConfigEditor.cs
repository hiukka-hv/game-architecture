using System;
using System.Collections.Generic;
using Game.Persistent;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(UnityPlayerAccountsLoginConfig))]
    public sealed class UnityPlayerAccountsLoginConfigEditor : UnityEditor.Editor
    {
        private const string SettingsPath = "Project/Services/Unity Player Accounts";
        private readonly Func<string> _readClientId = UnityPlayerAccountsLoginProvider.GetConfiguredClientId;
        private readonly Action<string> _openSettings = path => SettingsService.OpenProjectSettings(path);
        private Func<string, bool> _supportsHost = null;
        private bool _isEnabled;
        private bool _isQueued;
        private string _clientId = string.Empty;
        private string _providerId = string.Empty;
        private string _providerName = string.Empty;
        private string _status;
        private string _message;
        private MessageType _messageType;
        private string[] _platformRows = Array.Empty<string>();
        private string _platformError;
        private string _navigationError;

        private void OnEnable()
        {
            _isEnabled = true;
            EditorApplication.projectChanged += QueueRefresh;
            Undo.undoRedoPerformed += QueueRefresh;
            Undo.postprocessModifications += OnModifications;
            RefreshDetails();
        }

        private void OnDisable()
        {
            _isEnabled = false;
            EditorApplication.projectChanged -= QueueRefresh;
            Undo.undoRedoPerformed -= QueueRefresh;
            Undo.postprocessModifications -= OnModifications;
            EditorApplication.delayCall -= RefreshDetails;
            _isQueued = false;
        }

        public override void OnInspectorGUI()
        {
            EditorUiLayout.DrawPageHeader(_providerName, "Configure the login provider through Unity Services.");
            EditorGUILayout.LabelField("Provider ID", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(_providerId, GUILayout.Height(EditorGUIUtility.singleLineHeight));

            using (EditorUiPage.Card("Configuration"))
            {
                EditorGUILayout.LabelField(_status, EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(_message, _messageType);
                EditorGUILayout.LabelField("Source: Unity Player Accounts SDK settings", EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Client ID (read-only)", EditorStyles.boldLabel);
                EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(_clientId) ? "Not configured" : _clientId,
                    EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
                using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit))
                {
                    if (EditorUiLayout.CompactButton("Refresh"))
                    {
                        RefreshDetails();
                    }
                    if (EditorUiLayout.CompactButton("Open Unity Player Accounts Settings"))
                    {
                        OpenSettings();
                        GUIUtility.ExitGUI();
                    }
                }
                if (!string.IsNullOrEmpty(_navigationError))
                {
                    EditorGUILayout.HelpBox(_navigationError, MessageType.Error);
                }
                if (!PlayerProgressEditorUtility.CanEdit)
                {
                    EditorUiPage.Hint("Stop Play Mode and wait for compilation/import to configure the provider.");
                }
            }

            using (EditorUiPage.Card("Supported platforms"))
            {
                foreach (string row in _platformRows)
                {
                    EditorGUILayout.LabelField(row, EditorStyles.wordWrappedLabel);
                }
                if (!string.IsNullOrEmpty(_platformError))
                {
                    EditorGUILayout.HelpBox(_platformError, MessageType.Error);
                }
                EditorUiPage.Hint("These capabilities use the default platform catalog. Choose enabled platforms " +
                    "on each cloud's login entry. A shared provider does not share those selections. " +
                    "The environment belongs to the cloud authentication config.");
            }
        }

        private void OpenSettings()
        {
            _navigationError = null;
            try
            {
                _openSettings(SettingsPath);
            }
            catch (Exception)
            {
                _navigationError = "Could not open settings. Use Services > Unity Player Accounts > Configure.";
            }
        }

        private UndoPropertyModification[] OnModifications(UndoPropertyModification[] modifications)
        {
            // The SDK settings type is internal. Observe serialized asset edits without depending on that type.
            foreach (UndoPropertyModification modification in modifications)
            {
                if (modification.currentValue?.target is ScriptableObject ||
                    modification.previousValue?.target is ScriptableObject)
                {
                    QueueRefresh();
                    break;
                }
            }
            return modifications;
        }

        private void QueueRefresh()
        {
            if (!_isEnabled || _isQueued)
            {
                return;
            }
            _isQueued = true;
            EditorApplication.delayCall += RefreshDetails;
        }

        private void RefreshDetails()
        {
            EditorApplication.delayCall -= RefreshDetails;
            _isQueued = false;
            if (!_isEnabled || target == null)
            {
                return;
            }
            UnityPlayerAccountsLoginConfig provider = (UnityPlayerAccountsLoginConfig)target;
            _providerId = provider.ProviderId;
            _providerName = provider.DisplayName;
            RefreshClientStatus(provider);
            RefreshPlatformRows(provider);
            Repaint();
        }

        private void RefreshClientStatus(UnityPlayerAccountsLoginConfig provider)
        {
            _clientId = string.Empty;
            _navigationError = null;
            try
            {
                provider.Validate();
                _clientId = _readClientId() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(_clientId))
                {
                    _status = "Missing Client ID";
                    _message = "Open Unity Player Accounts Settings to configure the SDK, then Refresh.";
                    _messageType = MessageType.Warning;
                }
                else if (_clientId != _clientId.Trim())
                {
                    _status = "Invalid Client ID";
                    _message = "The SDK Client ID contains leading or trailing whitespace. " +
                        "Correct it in Unity Player Accounts Settings, then Refresh.";
                    _messageType = MessageType.Error;
                }
                else
                {
                    _status = "Configured locally";
                    _message = "A Client ID is present in SDK settings. This does not verify its remote " +
                        "registration or confirm a successful login.";
                    _messageType = MessageType.Info;
                }
            }
            catch (Exception)
            {
                _status = "Configuration unavailable";
                _message = "Could not read or validate the local configuration. Check SDK settings and Refresh.";
                _messageType = MessageType.Error;
            }
        }

        private void RefreshPlatformRows(UnityPlayerAccountsLoginConfig provider)
        {
            _platformRows = Array.Empty<string>();
            _platformError = null;
            try
            {
                IReadOnlyList<PlayerLoginPlatformDescriptor> platforms = PlayerLoginPlatformCatalog.Default.Platforms;
                string[] rows = new string[platforms.Count];
                for (int index = 0; index < platforms.Count; index++)
                {
                    PlayerLoginPlatformDescriptor platform = platforms[index];
                    bool supported = _supportsHost == null ? provider.SupportsHost(platform.Id) :
                        _supportsHost(platform.Id);
                    rows[index] = platform.DisplayName + (supported ? " — Supported" : " — Not supported");
                }
                _platformRows = rows;
            }
            catch (Exception)
            {
                _platformError = "Could not read provider capabilities. Refresh to try again.";
            }
        }
    }
}
