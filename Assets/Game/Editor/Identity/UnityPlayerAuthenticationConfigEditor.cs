using System;
using System.Collections.Generic;
using System.ComponentModel;
using Unity.Services.Core.Editor.Environments;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    [CustomEditor(typeof(UnityPlayerAuthenticationConfig))]
    public sealed class UnityPlayerAuthenticationConfigEditor : UnityEditor.Editor
    {
        private readonly EnvironmentChoices _choices = new EnvironmentChoices();
        private IEnvironmentsApi _api;
        private bool _isRefreshing;
        private bool _isEnabled;
        private int _generation;
        private string _projectId;
        private string _error;

        private void OnEnable()
        {
            _isEnabled = true;
            _projectId = CloudProjectSettings.projectId;
            EditorApplication.projectChanged += ProjectChanged;
            BindApi();
            UpdateChoices();
        }

        private void OnDisable()
        {
            _isEnabled = false;
            _generation++;
            EditorApplication.projectChanged -= ProjectChanged;
            if (_api != null)
            {
                _api.PropertyChanged -= EnvironmentChanged;
            }
        }

        private void BindApi()
        {
            try
            {
                if (_api != null)
                {
                    _api.PropertyChanged -= EnvironmentChanged;
                }
                _api = EnvironmentsApi.Instance;
                _api.PropertyChanged += EnvironmentChanged;
            }
            catch (Exception)
            {
                _api = null;
                _error = "Unity Services environment discovery is not ready. Refresh to try again.";
            }
        }

        private void ProjectChanged()
        {
            if (_projectId != CloudProjectSettings.projectId)
            {
                _generation++;
                _isRefreshing = false;
                _projectId = CloudProjectSettings.projectId;
                _error = null;
                _choices.Reset();
                BindApi();
            }
            UpdateChoices();
        }

        private void EnvironmentChanged(object sender, PropertyChangedEventArgs args) => UpdateChoices();

        private void UpdateChoices()
        {
            if (!_isEnabled || target == null)
            {
                return;
            }
            serializedObject.Update();
            try
            {
                IReadOnlyCollection<EnvironmentInfo> environments = _api?.Environments;
                if (environments != null)
                {
                    _error = null;
                }
                _choices.Update(environments, serializedObject.FindProperty("environmentName").stringValue,
                    _isRefreshing, _error);
            }
            catch (Exception)
            {
                _choices.Update(null, serializedObject.FindProperty("environmentName").stringValue,
                    _isRefreshing, "Environment discovery is unavailable. The configured value is preserved.");
            }
            Repaint();
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty environment = serializedObject.FindProperty("environmentName");
            if (_choices.SelectedName != environment.stringValue)
            {
                UpdateChoices();
            }
            using (new EditorGUI.DisabledScope(
                EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                _isRefreshing))
            {
                int selected = EditorGUILayout.Popup("Environment", _choices.SelectedIndex, _choices.Labels);
                if (selected != _choices.SelectedIndex)
                {
                    environment.stringValue = _choices.Names[selected];
                }
                if (GUILayout.Button(_isRefreshing ? "Refreshing..." : "Refresh environments"))
                {
                    RefreshEnvironments();
                }
                if (GUILayout.Button("Open Unity Services Environments"))
                {
                    SettingsService.OpenProjectSettings("Project/Services/Environments");
                }
            }
            if (!string.IsNullOrEmpty(_choices.Message))
            {
                EditorGUILayout.HelpBox(_choices.Message, _choices.IsWarning ? MessageType.Warning : MessageType.Info);
            }
            serializedObject.ApplyModifiedProperties();
        }

        private async void RefreshEnvironments()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating ||
                _isRefreshing)
            {
                return;
            }

            int generation = ++_generation;
            string projectId = CloudProjectSettings.projectId;
            _isRefreshing = true;
            _error = null;
            try
            {
                if (_api == null)
                {
                    BindApi();
                }
                if (_api == null)
                {
                    return;
                }
                UpdateChoices();
                await _api.RefreshAsync();
            }
            catch (Exception)
            {
                if (_isEnabled && generation == _generation && projectId == CloudProjectSettings.projectId)
                {
                    _error = "Could not refresh environments. Check your Editor connection and try again. " +
                        "The configured value is preserved.";
                }
            }
            finally
            {
                if (_isEnabled && generation == _generation && projectId == CloudProjectSettings.projectId)
                {
                    _isRefreshing = false;
                    UpdateChoices();
                }
            }
        }

        internal sealed class EnvironmentChoices
        {
            internal string[] Names { get; private set; } = Array.Empty<string>();
            internal string[] Labels { get; private set; } = Array.Empty<string>();
            internal int SelectedIndex { get; private set; }
            internal string SelectedName { get; private set; }
            internal string Message { get; private set; }
            internal bool IsWarning { get; private set; }

            internal void Reset()
            {
                Names = Array.Empty<string>();
                Labels = Array.Empty<string>();
                SelectedName = null;
            }

            internal void Update(IReadOnlyCollection<EnvironmentInfo> environments, string selected,
                bool isRefreshing, string error)
            {
                List<string> names = new List<string>();
                if (environments != null)
                {
                    foreach (EnvironmentInfo item in environments)
                    {
                        if (!string.IsNullOrEmpty(item.Name) && !names.Contains(item.Name))
                        {
                            names.Add(item.Name);
                        }
                    }
                }
                names.Sort(StringComparer.Ordinal);
                int index = names.IndexOf(selected);
                bool isVerified = index >= 0;
                if (!isVerified)
                {
                    names.Insert(0, selected);
                    index = 0;
                }
                Names = names.ToArray();
                Labels = names.ToArray();
                SelectedIndex = index;
                SelectedName = selected;
                if (!isVerified)
                {
                    Labels[index] = selected + " (not verified)";
                }
                IsWarning = !isRefreshing && (!string.IsNullOrEmpty(error) || environments != null && !isVerified);
                Message = isRefreshing ? "Loading environments. Your configured value is preserved." :
                    environments == null ? error ?? "Environment list has not been loaded. Refresh to verify your selection." :
                    !isVerified ? "The configured environment was not found in this project's environment list." : null;
            }
        }
    }
}
