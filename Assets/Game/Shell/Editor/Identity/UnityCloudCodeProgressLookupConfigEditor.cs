using System;
using System.IO;
using System.Threading;
using Game.Persistent;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace Game.Editor
{
    [CustomEditor(typeof(UnityCloudCodeProgressLookupConfig))]
    public sealed class UnityCloudCodeProgressLookupConfigEditor : UnityEditor.Editor
    {
        private UnityCloudCodeLookupSetup _setup;
        private string _actionError;
        private const string PreferencePrefix = "UnityArchitect.CloudCode.Deployment.";
        private string _dotnetPath;
        private string _cliPath;
        private int _timeout;
        private UnityPlayerProgressCloudConfig _deployCloud;
        private CancellationTokenSource _operation;
        private int _operationGeneration;
        private bool _isEnabled;
        private string _deploymentStatus = "No deployment has been performed by this Inspector.";

        private void OnEnable()
        {
            _isEnabled = true;
            _setup = new UnityCloudCodeLookupSetup((UnityCloudCodeProgressLookupConfig)target);
            _setup.Changed += Repaint;
            string tools = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal),
                ".local", "share", "unity-architect", "tools");
            string extension = Application.platform == RuntimePlatform.WindowsEditor ? ".exe" : string.Empty;
            _dotnetPath = EditorPrefs.GetString(PreferencePrefix + "Dotnet",
                Path.Combine(tools, "dotnet", "dotnet" + extension));
            _cliPath = EditorPrefs.GetString(PreferencePrefix + "Ugs",
                Path.Combine(tools, "ugs", "ugs" + extension));
            _dotnetPath = UnityCloudCodeToolSetup.FindExecutable(_dotnetPath, "dotnet");
            _cliPath = UnityCloudCodeToolSetup.FindExecutable(_cliPath, "ugs");
            _timeout = EditorPrefs.GetInt(PreferencePrefix + "Timeout",
                UnityCloudCodeDeploymentOptions.DefaultTimeoutSeconds);
            AssemblyReloadEvents.beforeAssemblyReload += CancelOperation;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            _isEnabled = false;
            _operationGeneration++;
            CancelOperation();
            AssemblyReloadEvents.beforeAssemblyReload -= CancelOperation;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            _setup?.Dispose();
            _setup = null;
        }

        private static bool IsToolingBusy =>
            UnityCloudCodeModuleDeployment.IsBusy || UnityCloudCodeToolSetup.IsBusy;

        public override void OnInspectorGUI()
        {
            EditorUiLayout.DrawPageHeader(
                "Unity Cloud Code Lookup", "Build and deploy the C# module for the in-game QA dialog.");
            DrawModuleFields();
            DrawLocalConfiguration();
            DrawDeployment();
            DrawCloudAccess();
        }

        private void DrawModuleFields()
        {
            serializedObject.Update();
            if (!PlayerProgressEditorUtility.CanEdit)
            {
                EditorUiPage.Hint("Stop Play Mode and wait for compilation/import to edit.");
            }
            using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit || IsToolingBusy))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("moduleName"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("functionName"));
            }
            if (serializedObject.ApplyModifiedProperties())
            {
                _setup.Invalidate();
            }
            if (_setup.ScriptError != null)
            {
                EditorGUILayout.HelpBox(_setup.ScriptError, MessageType.Error);
            }
            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(
                ((UnityCloudCodeProgressLookupConfig)target).ModuleName)))
            {
                if (EditorUiLayout.CompactButton("Copy Module Name"))
                {
                    EditorGUIUtility.systemCopyBuffer = ((UnityCloudCodeProgressLookupConfig)target).ModuleName;
                }
            }
        }

        private void DrawLocalConfiguration()
        {
            using (EditorUiPage.Card("Local configuration"))
            {
                EditorGUILayout.LabelField("Linked project ID");
                EditorGUILayout.SelectableLabel(string.IsNullOrWhiteSpace(_setup.ProjectId)
                    ? "Missing — link this project in Project Settings > Services." : _setup.ProjectId,
                    EditorStyles.wordWrappedLabel);
                for (int index = 0; index < _setup.Owners.Length; index++)
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.ObjectField(_setup.Owners[index], typeof(PlayerProgressCloudConfig), false);
                    }
                    EditorGUILayout.HelpBox(_setup.OwnerDetails[index], MessageType.None);
                    if (EditorUiLayout.CompactButton("Open Cloud Config"))
                    {
                        Selection.activeObject = _setup.Owners[index];
                    }
                }
                EditorGUILayout.HelpBox(_setup.Summary ?? "Reading local configuration...",
                    _setup.HasLocalErrors ? MessageType.Warning : MessageType.Info);
                if (EditorUiLayout.CompactButton("Refresh Local Setup"))
                {
                    _setup.Refresh();
                }
            }
        }

        private void DrawCloudAccess()
        {
            using (EditorUiPage.Card("Cloud access"))
            {
                EditorUiPage.Hint(
                    "Authenticate UGS CLI using Unity Hub (ugs login --unity-hub) or an authorized service account. " +
                    "Keep credentials in the CLI credential store, never in this asset. " +
                    "After deployment, grant your QA caller access using the setup guide, then test in the game dialog.");
                if (EditorUiLayout.CompactButton("Open Unity Dashboard"))
                {
                    Application.OpenURL(UnityCloudCodeLookupSetup.DashboardUrl);
                }
                DrawFileAction("Open Module Source", UnityCloudCodeLookupSetup.ScriptPath, _setup.HasScript);
                DrawFileAction("Open Setup Guide", UnityCloudCodeLookupSetup.GuidePath, _setup.HasGuide);
                if (!string.IsNullOrEmpty(_actionError))
                {
                    EditorGUILayout.HelpBox(_actionError, MessageType.Error);
                }
            }
        }

        private void DrawDeployment()
        {
            using (EditorUiPage.Card("Build and deploy"))
            {
                if (_deployCloud == null && _setup.Owners.Length == 1)
                {
                    _deployCloud = _setup.Owners[0] as UnityPlayerProgressCloudConfig;
                }
                DrawDeploymentFields();
                EditorUiPage.Hint("Executable paths are stored on this machine only. " +
                    "The target environment comes from the chosen cloud's Authentication config. " +
                    "Build uses .NET SDK 9+; deploy requires authenticated UGS CLI 2.x.");
                DrawDeploymentButtons();
                if (_operation != null && EditorUiLayout.CompactButton("Cancel Operation"))
                {
                    CancelOperation();
                }
                EditorUiPage.Hint(_deploymentStatus);
                EditorUiPage.Hint("QA caller access is not verified by deployment.");
            }
        }

        private void DrawDeploymentFields()
        {
            using (new EditorGUI.DisabledScope(IsToolingBusy))
            {
                _deployCloud = (UnityPlayerProgressCloudConfig)EditorGUILayout.ObjectField(
                    "Cloud to deploy", _deployCloud, typeof(UnityPlayerProgressCloudConfig), false);
                EditorGUI.BeginChangeCheck();
                _dotnetPath = EditorGUILayout.TextField(".NET executable", _dotnetPath);
                _cliPath = EditorGUILayout.TextField("UGS executable", _cliPath);
                _timeout = EditorGUILayout.IntField("Step timeout (seconds)", _timeout);
                if (EditorGUI.EndChangeCheck())
                {
                    SavePreferences();
                }
            }
        }

        private void DrawDeploymentButtons()
        {
            using (new EditorGUI.DisabledScope(!PlayerProgressEditorUtility.CanEdit || IsToolingBusy))
            {
                if (EditorUiLayout.CompactButton("Detect Installed Tools"))
                {
                    SetupTools(false);
                }
                if (EditorUiLayout.CompactButton("Install Missing Tools"))
                {
                    SetupTools(true);
                }
                if (EditorUiLayout.CompactButton("Check Tools and Build"))
                {
                    RunDeployment(false);
                }
                if (EditorUiLayout.CompactButton("Build and Deploy Module"))
                {
                    RunDeployment(true);
                }
            }
        }

        private void SavePreferences()
        {
            EditorPrefs.SetString(PreferencePrefix + "Dotnet", _dotnetPath);
            EditorPrefs.SetString(PreferencePrefix + "Ugs", _cliPath);
            EditorPrefs.SetInt(PreferencePrefix + "Timeout", _timeout);
        }

        private bool CanStartOperation()
        {
            return PlayerProgressEditorUtility.CanEdit && !IsToolingBusy && _operation == null;
        }

        private void FinishOperation(int generation, CancellationTokenSource cancellation)
        {
            if (ReferenceEquals(_operation, cancellation))
            {
                _operation = null;
            }
            cancellation?.Dispose();
            if (IsCurrentGeneration(generation))
            {
                Repaint();
            }
        }

        private async void SetupTools(bool install)
        {
            if (!CanStartOperation())
            {
                return;
            }

            int generation = ++_operationGeneration;
            CancellationTokenSource cancellation = new CancellationTokenSource();
            _operation = cancellation;
            try
            {
                string[] paths = await new UnityCloudCodeToolSetup().PrepareAsync(
                    _dotnetPath, _cliPath, install, message =>
                    {
                        if (IsCurrentOperation(generation, cancellation))
                        {
                            _deploymentStatus = message;
                            Repaint();
                        }
                    }, cancellation.Token);
                if (!IsCurrentOperation(generation, cancellation))
                {
                    return;
                }
                _dotnetPath = paths[0];
                _cliPath = paths[1];
                SavePreferences();
                _deploymentStatus = "Tools verified. Run Check Tools and Build next. Cloud login is separate.";
            }
            catch (OperationCanceledException)
            {
                if (IsCurrentOperation(generation, cancellation))
                {
                    _deploymentStatus = "Tool setup canceled. Completed installations are kept for the next attempt.";
                }
            }
            catch (Exception error)
            {
                if (IsCurrentOperation(generation, cancellation))
                {
                    _deploymentStatus = "Tool setup failed: " + error.Message;
                }
            }
            finally
            {
                FinishOperation(generation, cancellation);
            }
        }

        private UnityCloudCodeDeploymentOptions CreateDeploymentOptions(UnityCloudCodeProgressLookupConfig config)
        {
            if (_deployCloud == null || _deployCloud.LookupProvider != config)
            {
                throw new InvalidOperationException("Choose a Unity cloud that references this lookup asset.");
            }
            config.Validate(_deployCloud);
            if (_deployCloud.Authentication == null)
            {
                throw new InvalidOperationException("The selected cloud needs an Authentication config.");
            }
            return new UnityCloudCodeDeploymentOptions(
                _dotnetPath, _cliPath, CloudProjectSettings.projectId,
                _deployCloud.Authentication.EnvironmentName, config.ModuleName, config.FunctionName, _timeout);
        }

        private static bool ConfirmDeployment(UnityCloudCodeDeploymentOptions options)
        {
            return EditorUtility.DisplayDialog("Deploy Cloud Code module",
                "Project: " + options.ProjectId + "\nEnvironment: " + options.Environment +
                "\nModule: " + options.Module +
                "\nThis publishes a new live module version. Other cloud content is not deleted.",
                "Build and Deploy", "Cancel");
        }

        private async void RunDeployment(bool deploy)
        {
            if (!CanStartOperation())
            {
                return;
            }

            int generation = ++_operationGeneration;
            CancellationTokenSource cancellation = null;
            try
            {
                UnityCloudCodeProgressLookupConfig config = (UnityCloudCodeProgressLookupConfig)target;
                if (!IsCurrentGeneration(generation))
                {
                    return;
                }
                UnityCloudCodeDeploymentOptions options = CreateDeploymentOptions(config);
                if (deploy && !ConfirmDeployment(options))
                {
                    return;
                }
                if (!PlayerProgressEditorUtility.CanEdit ||
                    !IsCurrentGeneration(generation))
                {
                    _deploymentStatus = "Operation stopped because the Editor became busy.";
                    return;
                }
                cancellation = new CancellationTokenSource();
                _operation = cancellation;
                _deploymentStatus = deploy ? "Building and deploying..." : "Checking tools and building...";
                _deploymentStatus = await new UnityCloudCodeModuleDeployment().RunAsync(options, deploy,
                    Directory.GetCurrentDirectory(), cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                if (IsCurrentGeneration(generation))
                {
                    _deploymentStatus = "Operation canceled before deployment.";
                }
            }
            catch (Exception error)
            {
                if (IsCurrentGeneration(generation))
                {
                    _deploymentStatus = error.Message;
                }
            }
            finally
            {
                FinishOperation(generation, cancellation);
            }
        }

        private void CancelOperation()
        {
            _operationGeneration++;
            _operation?.Cancel();
        }

        private bool IsCurrentGeneration(int generation)
        {
            return _isEnabled && this != null && generation == _operationGeneration;
        }

        private bool IsCurrentOperation(int generation, CancellationTokenSource cancellation)
        {
            return IsCurrentGeneration(generation) &&
                ReferenceEquals(_operation, cancellation);
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                CancelOperation();
            }
        }

        private void DrawFileAction(string label, string path, bool exists)
        {
            using (new EditorGUI.DisabledScope(!exists))
            {
                if (EditorUiLayout.CompactButton(label))
                {
                    _actionError = null;
                    if (File.Exists(path))
                    {
                        EditorUtility.OpenWithDefaultApp(Path.GetFullPath(path));
                    }
                    else
                    {
                        _actionError = "File no longer exists: " + path;
                        _setup.Invalidate();
                    }
                }
            }
            if (!exists)
            {
                EditorGUILayout.HelpBox("Missing local file: " + path, MessageType.Warning);
            }
        }
    }
}
