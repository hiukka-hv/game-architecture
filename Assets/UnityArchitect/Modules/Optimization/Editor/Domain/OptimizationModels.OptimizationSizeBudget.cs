using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        internal sealed class OptimizationSizeBudget
        {
            private const double BytesPerMegabyte = 1024d * 1024d;

            [SerializeField]
            private string platformId = "*";

            [SerializeField]
            [Min(0f)]
            private float totalBuildMegabytes;

            [SerializeField]
            [Min(0f)]
            private float textureTotalMegabytes;

            [SerializeField]
            [Min(0f)]
            private float audioTotalMegabytes;

            [SerializeField]
            [Min(0f)]
            private float singleAssetMegabytes;

            internal string PlatformId => platformId;

            internal bool TryValidate(out string error)
            {
                error = string.Empty;
                if (!IsValidPlatformId(platformId))
                {
                    error = "Platform ID must be '*' or contain only letters, " +
                            "numbers, '.', '-', and '_'.";
                    return false;
                }

                if (!IsValidMegabyteValue(totalBuildMegabytes) ||
                    !IsValidMegabyteValue(textureTotalMegabytes) ||
                    !IsValidMegabyteValue(audioTotalMegabytes) ||
                    !IsValidMegabyteValue(singleAssetMegabytes))
                {
                    error = "Size budget values must be finite, non-negative " +
                            "megabyte values.";
                    return false;
                }

                return true;
            }

            internal OptimizationSizeSnapshot.Budget ToRuntimeBudget(
                string analysisPlatformId,
                bool isExactMatch)
            {
                return new OptimizationSizeSnapshot.Budget(
                    platformId,
                    analysisPlatformId,
                    true,
                    isExactMatch,
                    ToBytes(totalBuildMegabytes),
                    ToBytes(textureTotalMegabytes),
                    ToBytes(audioTotalMegabytes),
                    ToBytes(singleAssetMegabytes));
            }

            internal static OptimizationSizeBudget Create(string targetId)
            {
                return new OptimizationSizeBudget
                {
                    platformId = targetId
                };
            }

            private static bool IsValidPlatformId(string value)
            {
                if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
                {
                    return false;
                }

                if (string.Equals(value, "*", StringComparison.Ordinal))
                {
                    return true;
                }

                for (int index = 0; index < value.Length; index++)
                {
                    char character = value[index];
                    if (!char.IsLetterOrDigit(character) &&
                        character != '.' && character != '-' &&
                        character != '_')
                    {
                        return false;
                    }
                }

                return true;
            }

            private static bool IsValidMegabyteValue(float value)
            {
                return !float.IsNaN(value) &&
                       !float.IsInfinity(value) &&
                       value >= 0f &&
                       value * BytesPerMegabyte <= long.MaxValue;
            }

            private static long ToBytes(float megabytes)
            {
                if (!IsValidMegabyteValue(megabytes) || megabytes <= 0f)
                {
                    return 0L;
                }

                return (long)Math.Ceiling(
                    megabytes * BytesPerMegabyte);
            }
        }
    }
}
