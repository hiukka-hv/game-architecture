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
            SetDisabledReasons(isReady);
        }

        /// <summary>Explains on hover why each action button is unavailable.</summary>
        private void SetDisabledReasons(bool isReady)
        {
            string blocked = !isReady ? "The Editor is busy (compiling, importing or in Play Mode)."
                : _config == null ? "Select or create an optimization config first."
                : string.Empty;
            string planBlocked = blocked.Length > 0 ? blocked
                : _plan == null ? "Run Analyze / Preview Policy first."
                : _isSnapshotStale ? "The project changed since analysis. Analyze again."
                : _plan.Changes.Count == 0 ? "The analysis found no changes."
                : string.Empty;
            SetTooltip(_analyzeButton, blocked);
            SetTooltip(_applyButton, planBlocked.Length > 0 ? planBlocked
                : CountSafeChanges() == 0 ? "No Safe changes. Review changes in the Plan tab and use Apply Approved."
                : string.Empty);
            SetTooltip(_applyApprovedButton, planBlocked.Length > 0 ? planBlocked
                : CountApprovedReviewChanges() == 0 ? "Tick the review changes to apply in the Plan tab."
                : string.Empty);
        }

        private static void SetTooltip(Button button, string reason)
        {
            if (button != null)
            {
                button.tooltip = reason;
            }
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
