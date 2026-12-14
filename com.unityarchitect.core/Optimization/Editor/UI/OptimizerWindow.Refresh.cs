using System.IO;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed partial class OptimizerWindow : EditorWindow
    {
        private void ScheduleProjectRefresh()
        {
            if (_refreshScheduled)
            {
                return;
            }

            _refreshScheduled = true;
            EditorApplication.delayCall += RunScheduledProjectRefresh;
        }

        private void RunScheduledProjectRefresh()
        {
            EditorApplication.delayCall -= RunScheduledProjectRefresh;
            _refreshScheduled = false;
            if (this == null)
            {
                return;
            }

            _isSnapshotStale = _analysis != null;
            RefreshEnvironment();
            RefreshActions();
            if (_isSnapshotStale)
            {
                DrawPage();
                SetStatus(
                    "Project assets changed. Run Analyze Project to refresh " +
                    "the snapshot before applying changes.");
            }
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            RefreshActions();
            DrawPage();
        }

        private void RefreshEnvironment()
        {
            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            string environment =
                $"Unity {Application.unityVersion} · {platform.DisplayName}";
            if (_environmentLabel != null)
            {
                _environmentLabel.text = environment;
            }

            if (_footerLabel != null)
            {
                _footerLabel.text =
                    $"Active target: {platform.DisplayName} · Importer key: " +
                    $"{platform.ImporterPlatformName} · " +
                    $"{(platform.IsSupported ? "Supported" : "Unavailable")}";
            }
        }

        private void RefreshActions()
        {
            bool isReady = !IsEditorBusy();
            _analyzeButton?.SetEnabled(_config != null && isReady);
            _applyButton?.SetEnabled(
                _plan != null &&
                _plan.Changes.Count > 0 &&
                CountSafeChanges() > 0 &&
                !_isSnapshotStale &&
                isReady);
            _applyApprovedButton?.SetEnabled(
                _plan != null &&
                _plan.Changes.Count > 0 &&
                CountApprovedReviewChanges() > 0 &&
                !_isSnapshotStale &&
                isReady);
        }

        private void SetStatus(string message)
        {
            if (_statusLabel != null)
            {
                _statusLabel.text = message ?? string.Empty;
            }
        }

        private void ShowLayoutError()
        {
            rootVisualElement.Clear();
            rootVisualElement.Add(new HelpBox(
                "Optimizer layout is incomplete. Reimport the module and " +
                "verify OptimizerWindow.uxml.",
                HelpBoxMessageType.Error));
        }

        private bool IsEditorBusy()
        {
            return _isBusy ||
                   EditorApplication.isPlayingOrWillChangePlaymode ||
                   EditorApplication.isCompiling ||
                   EditorApplication.isUpdating;
        }

        private string GetScriptDirectory()
        {
            MonoScript script = MonoScript.FromScriptableObject(this);
            string path = AssetDatabase.GetAssetPath(script);
            return Path.GetDirectoryName(path)?.Replace('\\', '/') ??
                   string.Empty;
        }
    }
}
