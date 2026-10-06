using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Unity.Services.Core.Editor.Environments;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.PlayerProgress;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.Editor
{
    public sealed class UnityPlayerProgressEditorLookupProvider : IPlayerProgressEditorLookupProvider
    {
        private string _token = string.Empty;
        private string _project = string.Empty;
        private string _environment = string.Empty;
        private string _error;
        private IEnvironmentsApi _api;
        private EnvironmentInfo[] _environments = Array.Empty<EnvironmentInfo>();
        private bool _isDisposed;
        private bool _isRefreshing;
        private long _credentialRevision;
        private string[] _environmentLabels = { "Choose environment" };

        public UnityPlayerProgressEditorLookupProvider()
        {
            _project = CloudProjectSettings.projectId;
            try
            {
                _api = EnvironmentsApi.Instance;
                _api.PropertyChanged += EnvironmentChanged;
                UpdateEnvironments();
            }
            catch (Exception)
            {
                _error = "Environment discovery is not ready. Open Unity Services Environments to configure it.";
            }
        }

        public bool Supports(PlayerProgressCloudConfig cloud) => cloud is UnityPlayerProgressCloudConfig;
        public string ContextId => _project + "/" + _environment + "/" + _credentialRevision;
        public string UnavailableReason => _isDisposed ? "Lookup adapter is closed." :
            string.IsNullOrWhiteSpace(_project) ? "Link this Editor project to a Unity cloud project." :
            string.IsNullOrWhiteSpace(_environment) ? "Select an environment for lookup." :
            string.IsNullOrWhiteSpace(_token) ?
                "Enter a project-authorized read bearer token for this Editor session." :
            null;

        public void DrawSettings(PlayerProgressCloudConfig cloud)
        {
            if (!Supports(cloud))
            {
                throw new ArgumentException("This lookup adapter requires a Unity cloud configuration.");
            }
            if (_project != CloudProjectSettings.projectId)
            {
                _project = CloudProjectSettings.projectId;
                _environment = string.Empty;
                _token = string.Empty;
            }
            EditorGUILayout.LabelField("Project ID", _project);

            int selected = 0;
            for (int index = 0; index < _environments.Length; index++)
            {
                if (_environments[index].Id.ToString("D") == _environment)
                {
                    selected = index + 1;
                }
            }
            int next = EditorGUILayout.Popup("Lookup environment", selected, _environmentLabels);
            if (next != selected)
            {
                _environment = next == 0 ? string.Empty : _environments[next - 1].Id.ToString("D");
            }
            string nextToken = EditorGUILayout.PasswordField("Read bearer token", _token);
            if (nextToken != _token)
            {
                _token = nextToken;
                _credentialRevision++;
            }
            EditorGUILayout.HelpBox("Use a short-lived, project-authorized Service Account read token. " +
                "It stays in this window's memory and is never saved in assets or player builds.", MessageType.Info);
            using (new EditorGUI.DisabledScope(_isRefreshing))
            {
                if (GUILayout.Button("Refresh lookup environments"))
                {
                    RefreshEnvironments();
                }
            }
            if (GUILayout.Button("Open access setup documentation"))
            {
                Application.OpenURL("https://docs.unity.com/en-us/cloud-save/tutorials/rest-api");
            }
            if (!string.IsNullOrEmpty(_error))
            {
                EditorGUILayout.HelpBox(_error, MessageType.Warning);
            }
        }

        private void EnvironmentChanged(object sender, System.ComponentModel.PropertyChangedEventArgs args)
            => UpdateEnvironments();

        private void UpdateEnvironments()
        {
            IReadOnlyCollection<EnvironmentInfo> current = _api?.Environments;
            List<EnvironmentInfo> captured = new List<EnvironmentInfo>();
            if (current != null)
            {
                captured.AddRange(current);
            }
            captured.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));
            _environments = captured.ToArray();
            _environmentLabels = new string[_environments.Length + 1];
            _environmentLabels[0] = "Choose environment";
            bool selectedExists = false;
            for (int index = 0; index < _environments.Length; index++)
            {
                _environmentLabels[index + 1] = _environments[index].Name;
                selectedExists |= _environments[index].Id.ToString("D") == _environment;
            }
            if (!selectedExists)
            {
                _environment = string.Empty;
            }
        }

        private async void RefreshEnvironments()
        {
            _isRefreshing = true;
            try
            {
                if (_api == null)
                {
                    _api = EnvironmentsApi.Instance;
                    _api.PropertyChanged += EnvironmentChanged;
                }
                await _api.RefreshAsync();
                if (!_isDisposed)
                {
                    UpdateEnvironments();
                    _error = null;
                }
            }
            catch (Exception)
            {
                if (!_isDisposed)
                {
                    _error = "Cannot refresh environments. Check Unity Editor project access and try again.";
                }
            }
            finally
            {
                _isRefreshing = false;
            }
        }

        public async Task<PlayerProgressCloudReadResult> FetchAsync(PlayerProgressCloudConfig cloud, string playerId,
            IMainThreadDispatcher dispatcher, CancellationToken cancellationToken)
        {
            if (!Supports(cloud) || !string.IsNullOrEmpty(UnavailableReason))
            {
                throw new InvalidOperationException(UnavailableReason ?? "Unsupported cloud configuration.");
            }
            UnityPlayerProgressCloudConfig unity = (UnityPlayerProgressCloudConfig)cloud;
            IPlayerProgressCloudSession session = new UnityCloudSaveProgressLookupSession(dispatcher,
                _project, _environment, playerId, _token, unity.CaptureCapacity(), unity.CaptureTiming());
            IPlayerProgressCloudReadOperation operation = null;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!session.TryCapture(out operation))
                {
                    throw new InvalidOperationException("Lookup session could not be captured.");
                }
                return await operation.ReadAsync(cancellationToken);
            }
            finally
            {
                try
                {
                    if (operation != null)
                    {
                        await operation.CloseAsync();
                    }
                }
                finally
                {
                    await session.CloseAsync();
                }
            }
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            _token = string.Empty;
            if (_api != null)
            {
                _api.PropertyChanged -= EnvironmentChanged;
                _api = null;
            }
            _environments = Array.Empty<EnvironmentInfo>();
        }
    }
}
