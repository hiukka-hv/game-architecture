using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed partial class OptimizerWindow : EditorWindow
    {
        private void DrawProfiles()
        {
            AddPageTitle("Profiles & Rules");
            if (_config == null)
            {
                AddEmpty("Create or select a project config first.");
                return;
            }

            var help = new HelpBox(
                "Profiles are editable project data. Automatic import uses " +
                "the most specific matching path rule, then the default " +
                "profile. Exclusions take precedence. Size budget values " +
                "are MB (1,048,576 bytes); zero disables that limit. " +
                "Texture, audio, and single-asset limits use measured " +
                "pre-compression packed contribution.",
                HelpBoxMessageType.Info);
            _content.Add(help);
            _content.Add(new HelpBox(
                "Import Mode: " + _config.ImportMode + ". Checked Managed Fields = Set Value; " +
                "unchecked = Keep Existing. New Assets Only applies when no import settings/meta exist. " +
                "Enforce Policy reapplies managed fields on reimport. Analyze previews existing assets " +
                "without changing them; Apply Approved creates a restore point. Platform overrides stay unchanged. " +
                "Load Type is an explicit per-profile choice; use path rules for music versus short effects.",
                HelpBoxMessageType.Info));

            _content.Add(new HelpBox(
                "Enforce Policy can reimport existing matching assets when this config is saved, " +
                "and overwrite their managed default fields. Automatic imports do not create restore history. " +
                "Use version control for recovery. For a preview and restore point, keep Import Mode Disabled, " +
                "save the config, Analyze, then Apply Approved. New Assets Only preserves existing meta settings.",
                HelpBoxMessageType.Warning));

            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            _config.TryResolveSizeBudget(
                platform,
                out OptimizationSizeSnapshot.Budget activeBudget);
            string budgetStatus = activeBudget.IsConfigured
                ? $"Current target {platform.Id} resolves to " +
                  $"'{activeBudget.ConfiguredPlatformId}' " +
                  $"({(activeBudget.IsExactMatch ? "exact" : "wildcard")})."
                : $"Current target {platform.Id} has no size budget.";
            Label budgetLabel = new Label(budgetStatus);
            budgetLabel.AddToClassList("muted-label");
            _content.Add(budgetLabel);

            if (!_config.HasExactSizeBudget(platform.Id))
            {
                var addBudget = new Button(AddCurrentTargetSizeBudget)
                {
                    text = "Add Current Target Budget"
                };
                addBudget.SetEnabled(
                    platform.IsSupported && !IsEditorBusy());
                _content.Add(addBudget);
            }

            var inspector = new InspectorElement(_config);
            inspector.SetEnabled(!IsEditorBusy());
            inspector.RegisterCallback<SerializedPropertyChangeEvent>(
                _ => InvalidateAnalysisForConfigEdit());
            _content.Add(inspector);
        }

        private void InvalidateAnalysisForConfigEdit()
        {
            if (_analysis == null && _plan == null)
            {
                return;
            }

            _analysis = null;
            _plan = null;
            _approvedReviewChangeKeys.Clear();
            _isSnapshotStale = false;
            SetStatus(
                "Optimization config changed. Save it, then run Analyze " +
                "Project to create a new snapshot.");
            RefreshActions();
        }
    }
}
