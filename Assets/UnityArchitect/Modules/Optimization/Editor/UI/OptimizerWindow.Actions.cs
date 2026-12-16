using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public sealed partial class OptimizerWindow : EditorWindow
    {
        private void AnalyzeProject()
        {
            if (_config == null || IsEditorBusy())
            {
                return;
            }

            Execute(
                "Analyzing project assets...",
                () =>
                {
                    OptimizationModels.AnalysisResult analysis;
                    try
                    {
                        analysis = _auditService.Analyze(_config,
                            (path, progress) => EditorUtility.DisplayCancelableProgressBar(
                                "Analyzing assets", path, progress));
                    }
                    finally
                    {
                        EditorUtility.ClearProgressBar();
                    }
                    _analysis = analysis;
                    _findingPage = 0;
                    _planPage = 0;
                    _plan = _planBuilder.Build(_analysis);
                    _approvedReviewChangeKeys.Clear();
                    _isSnapshotStale = false;
                    SetStatus(
                        $"Analysis complete: {_analysis.Findings.Count} " +
                        $"finding(s), {_plan?.Changes.Count ?? 0} planned " +
                        "field change(s).");
                    SelectPage(Page.Analysis);
                });
        }

        private void ApplySafeChanges()
        {
            if (_plan == null || _plan.Changes.Count == 0 || IsEditorBusy())
            {
                return;
            }

            int safeCount = CountSafeChanges();
            if (safeCount == 0)
            {
                SetStatus(
                    "No Safe changes are available. Review-required items " +
                    "must be changed deliberately.");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Apply Safe Optimization Changes",
                $"Apply {safeCount} Safe importer change(s)? A restore " +
                "point is created first.",
                "Apply",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            Execute(
                "Applying safe changes...",
                () =>
                {
                    OptimizationModels.OptimizationApplyResult result =
                        _applyService.ApplySafe(_plan);
                    SetStatus(result.Message);
                    if (result.Status ==
                        OptimizationModels.OptimizationApplyStatus.Succeeded)
                    {
                        _analysis = null;
                        _plan = null;
                        _approvedReviewChangeKeys.Clear();
                        _isSnapshotStale = true;
                        SelectPage(Page.History);
                    }
                    else if (!result.IsSuccess)
                    {
                        _isSnapshotStale = true;
                    }
                });
        }

        private void ApplyApprovedReviewChanges()
        {
            if (_plan == null || _plan.Changes.Count == 0 || IsEditorBusy())
            {
                return;
            }

            int approvedCount = CountApprovedReviewChanges();
            if (approvedCount == 0)
            {
                SetStatus(
                    "Select one or more Review Required field changes " +
                    "before applying them.");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Apply Approved Optimization Changes",
                $"Apply {approvedCount} explicitly approved Review Required " +
                $"field change(s) for {_plan.Platform.DisplayName}? " +
                $"{GetApprovedReviewScopeSummary()} A restore point is " +
                "created first.",
                "Apply",
                "Cancel");
            if (!confirmed)
            {
                return;
            }

            var selectionKeys = new List<string>(
                _approvedReviewChangeKeys);
            Execute(
                "Applying approved reviewed changes...",
                () =>
                {
                    OptimizationModels.OptimizationApplyResult result =
                        _applyService.ApplyApprovedReviewChanges(
                            _plan,
                            selectionKeys);
                    SetStatus(result.Message);
                    if (result.Status ==
                        OptimizationModels.OptimizationApplyStatus.Succeeded)
                    {
                        _analysis = null;
                        _plan = null;
                        _approvedReviewChangeKeys.Clear();
                        _isSnapshotStale = true;
                        SelectPage(Page.History);
                    }
                    else if (!result.IsSuccess)
                    {
                        _isSnapshotStale = true;
                    }
                });
        }

        private void CreateConfig()
        {
            if (IsEditorBusy())
            {
                return;
            }

            string path = EditorUtility.SaveFilePanelInProject(
                "Create Optimization Project Config",
                "OptimizationProjectConfig",
                "asset",
                "Choose a project-owned location for the optimizer config.");
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            OptimizationProjectConfig config =
                CreateInstance<OptimizationProjectConfig>();
            config.InitializeNew();
            AssetDatabase.CreateAsset(config, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = config;
            EditorGUIUtility.PingObject(config);
            SetConfig(config);
        }

        /// <summary>Shows the active config, or offers every config in the project when none is active.</summary>
        private void SelectConfig()
        {
            if (_config != null)
            {
                Selection.activeObject = _config;
                EditorGUIUtility.PingObject(_config);
                return;
            }

            List<OptimizationProjectConfig> configs = FindProjectConfigs();
            if (configs.Count == 0)
            {
                SetStatus("No optimization config exists in this project. Use Create Config.");
                return;
            }

            var menu = new GenericMenu();
            foreach (OptimizationProjectConfig candidate in configs)
            {
                OptimizationProjectConfig target = candidate;
                menu.AddItem(new GUIContent(AssetDatabase.GetAssetPath(target).Replace('/', '\\')), false,
                    () => SetConfig(target));
            }

            menu.ShowAsContext();
        }

        private static List<OptimizationProjectConfig> FindProjectConfigs()
        {
            var configs = new List<OptimizationProjectConfig>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(OptimizationProjectConfig)))
            {
                var config = AssetDatabase.LoadAssetAtPath<OptimizationProjectConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null)
                {
                    configs.Add(config);
                }
            }

            return configs;
        }

        private void RestoreLatest()
        {
            if (IsEditorBusy() || !EditorUtility.DisplayDialog(
                    "Restore Optimization Settings",
                    "Restore importer settings from the latest restore point?",
                    "Restore",
                    "Cancel"))
            {
                return;
            }

            Execute(
                "Restoring import settings...",
                () =>
                {
                    OptimizationModels.OptimizationApplyResult result =
                        _restoreService.RestoreLatestResult();
                    SetStatus(result.Message);
                    if (result.Status ==
                        OptimizationModels.OptimizationApplyStatus.Succeeded)
                    {
                        _analysis = null;
                        _plan = null;
                        _isSnapshotStale = true;
                    }
                });
        }

        private void Execute(string status, Action action)
        {
            _isBusy = true;
            SetStatus(status);
            RefreshActions();
            try
            {
                action();
            }
            catch (OperationCanceledException)
            {
                SetStatus("Analysis cancelled. No importer was changed.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                SetStatus(exception.Message);
                EditorUtility.DisplayDialog(
                    "Unity Architect Optimizer",
                    exception.Message,
                    "OK");
            }
            finally
            {
                _isBusy = false;
                RefreshActions();
                DrawPage();
            }
        }

        private int CountSafeChanges()
        {
            int count = 0;
            if (_plan == null)
            {
                return count;
            }

            for (int index = 0; index < _plan.Changes.Count; index++)
            {
                if (_plan.Changes[index].Safety ==
                    OptimizationModels.ChangeSafety.Safe)
                {
                    count++;
                }
            }

            return count;
        }

        private int CountApprovedReviewChanges()
        {
            int count = 0;
            if (_plan == null)
            {
                return count;
            }

            for (int index = 0; index < _plan.Changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    _plan.Changes[index];
                if (change.Safety ==
                        OptimizationModels.ChangeSafety.ReviewRequired &&
                    _approvedReviewChangeKeys.Contains(
                        change.SelectionKey))
                {
                    count++;
                }
            }

            return count;
        }

        private void SetAllReviewChangesApproved(bool isApproved)
        {
            if (_plan == null || IsEditorBusy() || (isApproved && _isSnapshotStale))
            {
                return;
            }
            _approvedReviewChangeKeys.Clear();
            if (isApproved)
            {
                foreach (OptimizationModels.OptimizationPlanChange change in _plan.Changes)
                {
                    if (change.Safety == OptimizationModels.ChangeSafety.ReviewRequired)
                    {
                        _approvedReviewChangeKeys.Add(change.SelectionKey);
                    }
                }
            }
            RefreshActions();
            DrawPage();
        }

        private void SetReviewChangeApproval(
            OptimizationModels.OptimizationPlanChange change,
            bool isApproved)
        {
            if (IsEditorBusy() || _isSnapshotStale || _plan == null || change == null || change.Safety !=
                OptimizationModels.ChangeSafety.ReviewRequired)
            {
                return;
            }

            if (isApproved)
            {
                SetReviewChangeApproval(change, true, _plan.Changes);
            }
            else
            {
                SetReviewChangeApproval(change, false, _plan.Changes);
            }

            RefreshActions();
            DrawPage();
        }

        private void SetReviewChangeApproval(
            OptimizationModels.OptimizationPlanChange source,
            bool isApproved,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes)
        {
            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange candidate =
                    changes[index];
                if (!ArePairedAudioSampleRateChanges(source, candidate) &&
                    candidate != source)
                {
                    continue;
                }

                if (isApproved)
                {
                    _approvedReviewChangeKeys.Add(candidate.SelectionKey);
                }
                else
                {
                    _approvedReviewChangeKeys.Remove(candidate.SelectionKey);
                }
            }
        }

        private static bool ArePairedAudioSampleRateChanges(
            OptimizationModels.OptimizationPlanChange left,
            OptimizationModels.OptimizationPlanChange right)
        {
            if (left == null || right == null || left == right ||
                left.Safety != OptimizationModels.ChangeSafety.ReviewRequired ||
                right.Safety != OptimizationModels.ChangeSafety.ReviewRequired ||
                !string.Equals(
                    left.AssetGuid,
                    right.AssetGuid,
                    StringComparison.OrdinalIgnoreCase) ||
                left.Scope != right.Scope)
            {
                return false;
            }

            return (left.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting &&
                    right.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride) ||
                   (left.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride &&
                    right.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting);
        }

        private string GetApprovedReviewScopeSummary()
        {
            int defaultCount = 0;
            int overrideCount = 0;
            int namedCount = 0;
            if (_plan != null)
            {
                for (int index = 0; index < _plan.Changes.Count; index++)
                {
                    OptimizationModels.OptimizationPlanChange change =
                        _plan.Changes[index];
                    if (change.Safety !=
                            OptimizationModels.ChangeSafety.ReviewRequired ||
                        !_approvedReviewChangeKeys.Contains(
                            change.SelectionKey))
                    {
                        continue;
                    }

                    if (change.Scope ==
                        OptimizationModels.ImporterSettingScope.PlatformOverride)
                    {
                        overrideCount++;
                    }
                    else if (change.Scope ==
                             OptimizationModels.ImporterSettingScope.NamedPlatformOverride)
                    {
                        namedCount++;
                    }
                    else
                    {
                        defaultCount++;
                    }
                }
            }

            string targetName = _plan?.Platform?.DisplayName ?? "target";
            return $"Shared default settings: {defaultCount}; existing " +
                   $"{targetName} override settings: {overrideCount}; profile platform " +
                   $"override settings: {namedCount}.";
        }
    }
}
