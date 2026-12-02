using System;
using System.Collections.Generic;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed partial class OptimizationApplyService
    {
        private static bool TryValidateApprovedReviewSelection(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange>
                planChanges,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange>
                approvedChanges,
            out string error)
        {
            error = string.Empty;
            var approvedKeys = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < approvedChanges.Count; index++)
            {
                approvedKeys.Add(approvedChanges[index].SelectionKey);
            }

            for (int index = 0; index < approvedChanges.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange change =
                    approvedChanges[index];
                if (IsSettingMissingApprovedOverride(planChanges, approvedChanges, change) ||
                    IsOverrideMissingApprovedSetting(planChanges, approvedKeys, change))
                {
                    error = "Audio Override Sample Rate requires approving " +
                            "both its policy and Hz field together.";
                    return false;
                }
            }

            return true;
        }

        /// <summary>An approved OverrideSampleRate setting whose Hz change exists in the plan but is not approved.</summary>
        private static bool IsSettingMissingApprovedOverride(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> planChanges,
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> approvedChanges,
            OptimizationModels.OptimizationPlanChange change)
        {
            return change.Property ==
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting &&
                change.DesiredValue != null &&
                (AudioSampleRateSetting)change.DesiredValue.IntegerValue ==
                    AudioSampleRateSetting.OverrideSampleRate &&
                ContainsApprovedSampleRateProperty(
                    planChanges,
                    change,
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride) &&
                !ContainsApprovedSampleRateProperty(
                    approvedChanges,
                    change,
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride);
        }

        /// <summary>An approved Hz change whose OverrideSampleRate setting exists in the plan but is not approved.</summary>
        private static bool IsOverrideMissingApprovedSetting(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> planChanges,
            HashSet<string> approvedKeys,
            OptimizationModels.OptimizationPlanChange change)
        {
            if (change.Property !=
                OptimizationModels.ImporterProperty
                    .AudioSampleRateOverride)
            {
                return false;
            }

            for (int planIndex = 0;
                 planIndex < planChanges.Count;
                 planIndex++)
            {
                OptimizationModels.OptimizationPlanChange candidate =
                    planChanges[planIndex];
                if (candidate == null || candidate.Property !=
                        OptimizationModels.ImporterProperty
                            .AudioSampleRateSetting ||
                    !IsSameAssetAndScope(change, candidate) ||
                    candidate.DesiredValue == null ||
                    (AudioSampleRateSetting)
                    candidate.DesiredValue.IntegerValue !=
                        AudioSampleRateSetting.OverrideSampleRate)
                {
                    continue;
                }

                if (!approvedKeys.Contains(candidate.SelectionKey))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsApprovedSampleRateProperty(
            IReadOnlyList<OptimizationModels.OptimizationPlanChange> changes,
            OptimizationModels.OptimizationPlanChange source,
            OptimizationModels.ImporterProperty property)
        {
            for (int index = 0; index < changes.Count; index++)
            {
                OptimizationModels.OptimizationPlanChange candidate =
                    changes[index];
                if (candidate.Property == property &&
                    IsSameAssetAndScope(source, candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSameAssetAndScope(
            OptimizationModels.OptimizationPlanChange left,
            OptimizationModels.OptimizationPlanChange right)
        {
            return left != null && right != null &&
                   string.Equals(
                       left.AssetGuid,
                       right.AssetGuid,
                       StringComparison.OrdinalIgnoreCase) &&
                   left.Scope == right.Scope;
        }

        private static bool TryValidatePlanChange(
            OptimizationModels.OptimizationPlanChange change,
            out string error)
        {
            error = string.Empty;
            if (change == null ||
                string.IsNullOrWhiteSpace(change.AssetGuid) ||
                string.IsNullOrWhiteSpace(change.AssetPath) ||
                string.IsNullOrWhiteSpace(change.AssetStateFingerprint) ||
                change.ExpectedValue == null ||
                change.DesiredValue == null ||
                change.Property ==
                    OptimizationModels.ImporterProperty.None ||
                !Enum.IsDefined(
                    typeof(OptimizationModels.ImporterProperty),
                    change.Property) ||
                !Enum.IsDefined(
                    typeof(OptimizationModels.ImporterSettingScope),
                    change.Scope) ||
                (change.AssetKind != OptimizationModels.AssetKind.Texture &&
                 change.AssetKind != OptimizationModels.AssetKind.Audio))
            {
                error = "The plan contains an incomplete importer change.";
                return false;
            }

            if (change.ExpectedValue.Equals(change.DesiredValue))
            {
                error = $"Plan change {change.AssetPath} / " +
                        $"{change.Property} is a no-op.";
                return false;
            }

            return true;
        }

        private static bool PlatformsEqual(
            OptimizationImporterGateway.PlatformState left,
            OptimizationImporterGateway.PlatformState right)
        {
            return left != null && right != null &&
                   left.buildTarget == right.buildTarget &&
                   left.buildTargetGroup == right.buildTargetGroup &&
                   string.Equals(
                       left.importerPlatformName,
                       right.importerPlatformName,
                       StringComparison.Ordinal);
        }
    }
}
