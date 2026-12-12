using System;
using System.Collections.Generic;
using System.IO;
using Game.Persistent;
using UnityEditor;
using UnityArchitect.Platforms.Unity.Authentication;

namespace Game.Editor
{
    internal sealed class UnityCloudCodeLookupSetup : IDisposable
    {
        internal const string DashboardUrl = "https://cloud.unity.com/";
        internal const string ScriptPath = "Tools/UnityArchitect.PlayerProgressQa/Module/PlayerProgressLookupModule.cs";
        internal const string GuidePath = "Tools/UnityArchitect.PlayerProgressQa/README.md";
        internal const string RemoteStatus = "Deployment and caller access: not verified.";

        private readonly UnityCloudCodeProgressLookupConfig _config;
        private readonly Func<PlayerProgressCloudConfig[]> _discover;
        private readonly Func<string> _projectId;
        private bool _isQueued;
        private bool _isDisposed;

        internal UnityCloudCodeLookupSetup(UnityCloudCodeProgressLookupConfig config,
            Func<PlayerProgressCloudConfig[]> discover = null, Func<string> projectId = null)
        {
            _config = config;
            _discover = discover ?? DiscoverClouds;
            _projectId = projectId ?? (() => CloudProjectSettings.projectId);
            EditorApplication.projectChanged += Invalidate;
            Undo.undoRedoPerformed += Invalidate;
            Undo.postprocessModifications += OnModifications;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            Refresh();
        }

        internal event Action Changed;
        internal PlayerProgressCloudConfig[] Owners { get; private set; } = Array.Empty<PlayerProgressCloudConfig>();
        internal string[] OwnerDetails { get; private set; } = Array.Empty<string>();
        internal string ProjectId { get; private set; }
        internal string ScriptError { get; private set; }
        internal string Summary { get; private set; }
        internal bool HasLocalErrors { get; private set; }
        internal bool HasScript { get; private set; }
        internal bool HasGuide { get; private set; }

        internal void Invalidate()
        {
            if (_isDisposed || _isQueued)
            {
                return;
            }
            _isQueued = true;
            EditorApplication.delayCall += Refresh;
        }

        internal void Refresh()
        {
            EditorApplication.delayCall -= Refresh;
            _isQueued = false;
            if (_isDisposed || _config == null)
            {
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                Invalidate();
                return;
            }
            ReadLocalFiles();
            List<PlayerProgressCloudConfig> owners = new List<PlayerProgressCloudConfig>();
            List<string> details = new List<string>();
            foreach (PlayerProgressCloudConfig cloud in _discover())
            {
                if (cloud == null || cloud.LookupProvider != _config)
                {
                    continue;
                }
                owners.Add(cloud);
                details.Add(DescribeOwner(cloud));
            }
            Owners = owners.ToArray();
            OwnerDetails = details.ToArray();
            if (Owners.Length == 0)
            {
                HasLocalErrors = true;
                Summary = "Assign this asset to Lookup Provider on a Unity Cloud Config.";
            }
            else
            {
                Summary = HasLocalErrors ? "Local setup needs attention." : "Local setup is valid.";
            }
            Changed?.Invoke();
        }

        private void ReadLocalFiles()
        {
            ProjectId = _projectId();
            HasScript = File.Exists(ScriptPath);
            HasGuide = File.Exists(GuidePath);
            ScriptError = null;
            try
            {
                UnityCloudCodeProgressLookupConfig.ValidateRoute(_config.ModuleName, _config.FunctionName);
            }
            catch (InvalidOperationException error)
            {
                ScriptError = error.Message;
            }
            HasLocalErrors = ScriptError != null || string.IsNullOrWhiteSpace(ProjectId);
        }

        /// <summary>Builds the Inspector detail text for one owning cloud and flags local errors.</summary>
        private string DescribeOwner(PlayerProgressCloudConfig cloud)
        {
            if (!(cloud is UnityPlayerProgressCloudConfig unity))
            {
                HasLocalErrors = true;
                return "Incompatible cloud. This lookup requires Unity Cloud.";
            }
            string environment = unity.Authentication == null ? null : unity.Authentication.EnvironmentName;
            string detail = "Environment: " + (string.IsNullOrWhiteSpace(environment) ? "Missing" : environment);
            try
            {
                ValidateOwner(unity);
                return detail + "\nLocal lookup settings are valid.";
            }
            catch (Exception error)
            {
                HasLocalErrors = true;
                return detail + "\n" + error.Message;
            }
        }

        private void ValidateOwner(UnityPlayerProgressCloudConfig unity)
        {
            _config.Validate(unity);
            if (unity.Authentication == null)
            {
                throw new InvalidOperationException("Assign an Authentication config on this cloud.");
            }
            string error = unity.Authentication.GetUnavailableReason();
            if (!string.IsNullOrEmpty(error))
            {
                throw new InvalidOperationException(error);
            }
            unity.CaptureCapacity();
            unity.CaptureTiming();
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            EditorApplication.projectChanged -= Invalidate;
            Undo.undoRedoPerformed -= Invalidate;
            Undo.postprocessModifications -= OnModifications;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.delayCall -= Refresh;
            Changed = null;
        }

        private UndoPropertyModification[] OnModifications(UndoPropertyModification[] modifications)
        {
            foreach (UndoPropertyModification modification in modifications)
            {
                UnityEngine.Object changed = modification.currentValue.target;
                if (changed == _config || changed is PlayerProgressCloudConfig ||
                    changed is UnityPlayerAuthenticationConfig)
                {
                    Invalidate();
                    break;
                }
            }
            return modifications;
        }

        private void OnPlayModeChanged(PlayModeStateChange state) => Invalidate();

        private static PlayerProgressCloudConfig[] DiscoverClouds()
        {
            string[] guids = AssetDatabase.FindAssets("t:PlayerProgressCloudConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            PlayerProgressCloudConfig[] clouds = new PlayerProgressCloudConfig[guids.Length];
            for (int index = 0; index < guids.Length; index++)
            {
                clouds[index] = AssetDatabase.LoadAssetAtPath<PlayerProgressCloudConfig>(
                    AssetDatabase.GUIDToAssetPath(guids[index]));
            }
            return clouds;
        }
    }
}
