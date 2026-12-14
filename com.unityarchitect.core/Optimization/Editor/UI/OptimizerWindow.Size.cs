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
        private void DrawSize()
        {
            AddPageTitle("Size Intelligence");
            OptimizationSizeSnapshot size = _analysis?.SizeSnapshot;
            if (size == null)
            {
                AddEmpty(
                    "Analyze Project to capture source size, Editor native " +
                    "memory, imported estimates, and BuildReport evidence.");
                return;
            }

            AddSizeSummaryCards(size);
            bool hasMatchingBuild = size.Build.IsAvailable &&
                                    size.Build.MatchesTarget;
            _content.Add(new HelpBox(
                size.Build.Status,
                hasMatchingBuild
                    ? HelpBoxMessageType.Info
                    : HelpBoxMessageType.Warning));
            if (size.Build.IsAvailable)
            {
                Label report = new Label(
                    $"Report: {size.Build.SourceLabel} · " +
                    $"Target {size.Build.Target} · " +
                    $"{size.Build.BuildEndedAtUtc:u}");
                report.AddToClassList("muted-label");
                _content.Add(report);
            }

            _content.Add(new HelpBox(
                "Texture payload uses the imported Editor graphics format and mip levels; " +
                "it excludes CPU copies, driver overhead and build compression. Audio encoded size " +
                "requires a detailed build. The subtotal covers textures with a known format only.",
                HelpBoxMessageType.Info));
            DrawBuildComparison(size.Build);
            DrawBudgetStatus(size);
            var search = new TextField("Filter assets");
            search.SetValueWithoutNotify(_sizeSearchText);
            _content.Add(search);
            var rows = new VisualElement();
            _content.Add(rows);
            search.RegisterValueChangedCallback(
                change =>
                {
                    _sizeSearchText = change.newValue ?? string.Empty;
                    DrawSizeAssetRows(rows, size);
                });
            DrawSizeAssetRows(rows, size);
        }

        private void AddSizeSummaryCards(OptimizationSizeSnapshot size)
        {
            VisualElement cards = new VisualElement();
            cards.AddToClassList("summary-row");
            AddSummaryCard(
                cards,
                FormatBytes(size.SourceBytes),
                "Source files · Calculated");
            AddSummaryCard(
                cards,
                size.NativeMemoryBytes > 0L
                    ? FormatBytes(size.NativeMemoryBytes)
                    : "Unavailable",
                "Editor native memory · Measured");
            AddSummaryCard(
                cards,
                FormatBytes(size.EstimatedImportedBytes),
                "Texture payload subtotal · Estimated");
            bool hasPackedDetails = size.Build.IsAvailable &&
                                    size.Build.MatchesTarget &&
                                    size.Build.HasPackedAssetDetails;
            AddSummaryCard(
                cards,
                hasPackedDetails
                    ? FormatBytes(size.MappedPackedBytes)
                    : "Unavailable",
                "Packed contribution · Measured");
            bool hasMatchingBuild = size.Build.IsAvailable &&
                                    size.Build.MatchesTarget;
            AddSummaryCard(
                cards,
                hasMatchingBuild
                    ? FormatBytes(size.Build.TotalBytes)
                    : "Unavailable",
                "Build output · Measured");
            _content.Add(cards);
        }

        private void DrawBuildComparison(OptimizationSizeSnapshot.BuildMeasurement current)
        {
            Button capture = new Button(() =>
            {
                _buildBaseline = current;
                DrawPage();
            }) { text = "Use This Build as Baseline" };
            capture.SetEnabled(current.IsAvailable && current.MatchesTarget && !_isSnapshotStale);
            _content.Add(capture);
            if (_buildBaseline == null)
            {
                _content.Add(new Label("Capture a baseline, apply reviewed changes, rebuild, then Analyze again."));
                return;
            }
            string text;
            if (OptimizationSizeSnapshot.TryCompareBuilds(
                    _buildBaseline, current, out long savedBytes, out string reason))
            {
                text = $"Baseline {_buildBaseline.BuildEndedAtUtc:u}: " +
                       FormatBytes(_buildBaseline.TotalBytes) + " → " + FormatBytes(current.TotalBytes) +
                       (savedBytes >= 0L ? " · Reduced by " : " · Increased by ") +
                       FormatBytes(Math.Abs(savedBytes)) +
                       ". Use identical build settings and content for a controlled comparison. " +
                       "This measures build output only; check quality, memory and loading separately.";
            }
            else
            {
                text = reason;
            }
            _content.Add(new HelpBox(text, HelpBoxMessageType.Info));
        }

        private void DrawBudgetStatus(OptimizationSizeSnapshot size)
        {
            OptimizationSizeSnapshot.Budget budget = size.ActiveBudget;
            string message;
            if (!budget.IsConfigured)
            {
                message = "No size budget is configured for this target. " +
                          "Add one in Profiles & Rules when you want CI-style " +
                          "threshold warnings.";
            }
            else if (!budget.IsEnabled)
            {
                message = $"Budget '{budget.ConfiguredPlatformId}' is " +
                          "configured with all limits disabled (0 MB).";
            }
            else
            {
                string match = budget.IsExactMatch
                    ? "exact target"
                    : "wildcard fallback";
                message = $"Active budget: {budget.ConfiguredPlatformId} " +
                          $"({match}). Limits use 1 MB = 1,048,576 bytes. " +
                          BuildBudgetEvaluation(size);
            }

            Label label = new Label(message);
            label.AddToClassList("muted-label");
            _content.Add(label);
        }

        private static string BuildBudgetEvaluation(
            OptimizationSizeSnapshot size)
        {
            OptimizationSizeSnapshot.Budget budget = size.ActiveBudget;
            OptimizationSizeSnapshot.BuildMeasurement build = size.Build;
            if (!build.IsAvailable || !build.MatchesTarget)
            {
                return "Evaluation unavailable until a matching successful " +
                       "build exists.";
            }

            var metrics = new List<string>();
            if (budget.TotalBuildBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Build",
                    build.TotalBytes,
                    budget.TotalBuildBytes));
            }

            bool needsPacked = budget.TextureTotalBytes > 0L ||
                               budget.AudioTotalBytes > 0L ||
                               budget.SingleAssetBytes > 0L;
            if (needsPacked && !build.HasPackedAssetDetails)
            {
                metrics.Add("Packed limits unavailable (detailed report " +
                            "required)");
                return "Measured status: " + string.Join(" · ", metrics);
            }

            SumPackedBytes(
                size,
                out long textureBytes,
                out long audioBytes,
                out long largestAssetBytes);

            if (budget.TextureTotalBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Mapped textures",
                    textureBytes,
                    budget.TextureTotalBytes));
            }

            if (budget.AudioTotalBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Mapped audio",
                    audioBytes,
                    budget.AudioTotalBytes));
            }

            if (budget.SingleAssetBytes > 0L)
            {
                metrics.Add(FormatBudgetComparison(
                    "Largest packed asset",
                    largestAssetBytes,
                    budget.SingleAssetBytes));
            }

            return "Measured status: " + string.Join(" · ", metrics);
        }

        private static void SumPackedBytes(
            OptimizationSizeSnapshot size,
            out long textureBytes,
            out long audioBytes,
            out long largestAssetBytes)
        {
            textureBytes = 0L;
            audioBytes = 0L;
            largestAssetBytes = 0L;
            for (int index = 0; index < size.Assets.Count; index++)
            {
                OptimizationSizeSnapshot.AssetEntry entry =
                    size.Assets[index];
                if (!entry.HasPackedMeasurement)
                {
                    continue;
                }

                largestAssetBytes = Math.Max(
                    largestAssetBytes,
                    entry.PackedBytes);
                if (entry.AssetKind == OptimizationModels.AssetKind.Texture)
                {
                    textureBytes = AddSizeBytes(
                        textureBytes,
                        entry.PackedBytes);
                }
                else if (entry.AssetKind ==
                         OptimizationModels.AssetKind.Audio)
                {
                    audioBytes = AddSizeBytes(
                        audioBytes,
                        entry.PackedBytes);
                }
            }
        }

        private static string FormatBudgetComparison(
            string label,
            long measuredBytes,
            long budgetBytes)
        {
            return $"{label} {FormatBytes(measuredBytes)} / " +
                   $"{FormatBytes(budgetBytes)} " +
                   $"({(measuredBytes > budgetBytes ? "Over" : "Pass")})";
        }

        private static long AddSizeBytes(long left, long right)
        {
            long safeRight = Math.Max(0L, right);
            return left >= long.MaxValue - safeRight
                ? long.MaxValue
                : left + safeRight;
        }

        private void DrawSizeAssetRows(
            VisualElement parent,
            OptimizationSizeSnapshot size)
        {
            const int maximumRows = 100;
            parent.Clear();
            int displayed = 0;
            int matching = 0;
            string filter = (_sizeSearchText ?? string.Empty).Trim();
            for (int index = 0; index < size.Assets.Count; index++)
            {
                OptimizationSizeSnapshot.AssetEntry entry =
                    size.Assets[index];
                if (!string.IsNullOrEmpty(filter) &&
                    entry.AssetPath.IndexOf(
                        filter,
                        StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                matching++;
                if (displayed >= maximumRows)
                {
                    continue;
                }

                parent.Add(CreateSizeAssetRow(entry));
                displayed++;
            }

            if (matching == 0)
            {
                Label empty = new Label("No cached assets match the filter.");
                empty.AddToClassList("empty-state");
                parent.Add(empty);
            }
            else if (matching > maximumRows)
            {
                Label capped = new Label(
                    $"Showing the top {maximumRows} of {matching} cached " +
                    "assets. Refine the filter to narrow the list.");
                capped.AddToClassList("muted-label");
                parent.Add(capped);
            }
        }

        private VisualElement CreateSizeAssetRow(OptimizationSizeSnapshot.AssetEntry entry)
        {
            var row = new VisualElement();
            row.AddToClassList("finding-row");
            Label title = new Label(entry.AssetPath);
            title.AddToClassList("finding-title");
            row.Add(title);
            row.Add(new Label(
                "Packed (pre-compression): " +
                (entry.HasPackedMeasurement
                    ? FormatBytes(entry.PackedBytes) + " (Measured)"
                    : "Unavailable") +
                " · Editor native: " +
                (entry.NativeMemoryBytes > 0L
                    ? FormatBytes(entry.NativeMemoryBytes) +
                      " (Measured)"
                    : "Unavailable") +
                " · Texture payload: " +
                (entry.EstimatedImportedBytes > 0L
                    ? FormatBytes(entry.EstimatedImportedBytes) +
                      " (Estimated)"
                    : "Unavailable") +
                " · Source: " +
                (entry.SourceBytes > 0L
                    ? FormatBytes(entry.SourceBytes) + " (Calculated)"
                    : "Unavailable")));
            var actions = new VisualElement();
            actions.AddToClassList("finding-actions");
            actions.Add(new Button(() => SelectAsset(entry.AssetPath))
            {
                text = "Select Asset"
            });
            row.Add(actions);
            return row;
        }

        private void AddCurrentTargetSizeBudget()
        {
            if (_config == null || IsEditorBusy())
            {
                return;
            }

            OptimizationModels.PlatformDescriptor platform =
                _platformResolver.ResolveActive();
            if (!platform.IsSupported || string.IsNullOrEmpty(platform.Id))
            {
                SetStatus(
                    "The current target does not expose a supported generic " +
                    "budget ID.");
                return;
            }

            Undo.RecordObject(_config, "Add Optimization Size Budget");
            if (!_config.EnsureSizeBudget(platform.Id))
            {
                SetStatus(
                    "A size budget already exists for the current target.");
                return;
            }

            EditorUtility.SetDirty(_config);
            _analysis = null;
            _plan = null;
            _approvedReviewChangeKeys.Clear();
            _isSnapshotStale = false;
            SetStatus(
                $"Added a disabled size budget for {platform.DisplayName}. " +
                "Set only the limits you need, then save the config before " +
                "analysis.");
            RefreshActions();
            DrawPage();
        }

        private static string FormatBytes(long bytes)
        {
            double value = Math.Max(0L, bytes);
            string[] units = { "B", "KB", "MB", "GB" };
            int unit = 0;
            while (value >= 1024d && unit < units.Length - 1)
            {
                value /= 1024d;
                unit++;
            }

            return $"{value:0.##} {units[unit]}";
        }
    }
}
