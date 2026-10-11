using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static class OptimizationModels
    {
        public enum ImportAutomationMode
        {
            Disabled,
            NewAssetsOnly,
            EnforcePolicy
        }

        [Flags]
        public enum ManagedImportFields
        {
            None = 0,
            TextureMaxSize = 1,
            TextureCompression = 2,
            TextureCompressionQuality = 4,
            AudioLoadType = 8,
            AudioCompressionFormat = 16,
            AudioQuality = 32,
            AudioSampleRate = 64,
            TextureReadable = 128,
            LegacyDefaults = TextureMaxSize | TextureCompression | TextureCompressionQuality |
                             AudioLoadType | AudioCompressionFormat | AudioQuality | AudioSampleRate,
            All = LegacyDefaults | TextureReadable
        }

        public enum AssetKind
        {
            Unknown,
            Texture,
            Audio,
            Build
        }

        public enum FindingSeverity
        {
            Information,
            Warning,
            Error
        }

        public enum ChangeSafety
        {
            Safe,
            ReviewRequired,
            ManualAction
        }

        public enum EvidenceKind
        {
            Calculated,
            Estimated,
            Measured
        }

        public enum ChangeKind
        {
            TextureSettings,
            AudioSettings
        }

        internal enum ImporterProperty
        {
            None,
            TextureReadable,
            TextureMaxSize,
            TextureCompression,
            AudioLoadType,
            AudioCompressionFormat,
            AudioQuality,
            TextureCompressionQuality,
            TextureFormat,
            AudioSampleRateSetting,
            AudioSampleRateOverride
        }

        internal enum ImporterSettingScope
        {
            Default,
            PlatformOverride
        }

        internal enum PropertyValueKind
        {
            Boolean,
            Integer,
            Float
        }

        internal enum OptimizationApplyStatus
        {
            Succeeded,
            NoChanges,
            RejectedStale,
            FailedBeforeMutation,
            FailedRolledBack,
            FailedRollbackIncomplete
        }

        [Serializable]
        public sealed class OptimizationProfile
        {
            [SerializeField]
            [Tooltip("Checked fields use the configured value. Unchecked fields keep existing importer settings.")]
            private ManagedImportFields managedFields = ManagedImportFields.LegacyDefaults;

            [SerializeField]
            private bool textureReadable;

            [SerializeField]
            private string id = "balanced";

            [SerializeField]
            private string displayName = "Balanced";

            [SerializeField]
            private int maxTextureSize = 2048;

            [SerializeField]
            [Range(0, 100)]
            private int textureCompressionQuality = 70;

            [SerializeField]
            private TextureImporterCompression textureCompression =
                TextureImporterCompression.Compressed;

            [SerializeField]
            [HideInInspector]
            private TextureImporterFormat textureFormat =
                TextureImporterFormat.Automatic;

            [SerializeField]
            private AudioCompressionFormat audioCompressionFormat =
                AudioCompressionFormat.Vorbis;

            [SerializeField]
            [Range(0f, 1f)]
            private float audioQuality = 0.7f;

            [SerializeField]
            private AudioSampleRateSetting audioSampleRateSetting =
                AudioSampleRateSetting.OptimizeSampleRate;

            [SerializeField]
            private int audioSampleRateOverride = 44100;

            [SerializeField]
            private AudioClipLoadType audioLoadType =
                AudioClipLoadType.CompressedInMemory;

            [SerializeField]
            [HideInInspector]
            private float streamingThresholdSeconds = 10f;

            public ManagedImportFields ManagedFields => managedFields;
            public bool TextureReadable => textureReadable;

            internal bool Manages(ManagedImportFields field) => (managedFields & field) != 0;

            public string Id => id;
            public string DisplayName => displayName;
            public int MaxTextureSize => maxTextureSize;
            public int TextureCompressionQuality =>
                textureCompressionQuality;
            public TextureImporterCompression TextureCompression =>
                textureCompression;
            public TextureImporterFormat TextureFormat => textureFormat;
            public AudioCompressionFormat AudioCompressionFormat =>
                audioCompressionFormat;
            public float AudioQuality => audioQuality;
            public AudioSampleRateSetting AudioSampleRateSetting =>
                audioSampleRateSetting;
            public int AudioSampleRateOverride => audioSampleRateOverride;
            public AudioClipLoadType AudioLoadType => audioLoadType;
            public float StreamingThresholdSeconds =>
                streamingThresholdSeconds;

            internal bool TryValidate(out string error)
            {
                error = string.Empty;
                if ((managedFields & ~ManagedImportFields.All) != 0)
                {
                    error = "Profile contains unsupported managed import fields.";
                    return false;
                }
                if (string.IsNullOrWhiteSpace(id))
                {
                    error = "Profile ID is required.";
                    return false;
                }

                if (Manages(ManagedImportFields.TextureMaxSize) &&
                    (maxTextureSize <= 0 || !Mathf.IsPowerOfTwo(maxTextureSize)))
                {
                    error = "Texture max size must be a positive power of two.";
                    return false;
                }

                if (Manages(ManagedImportFields.TextureCompressionQuality) &&
                    (textureCompressionQuality < 0 || textureCompressionQuality > 100))
                {
                    error = "Texture compression quality must be 0 to 100.";
                    return false;
                }

                if ((Manages(ManagedImportFields.TextureCompression) &&
                     !Enum.IsDefined(typeof(TextureImporterCompression), textureCompression)) ||
                    (Manages(ManagedImportFields.AudioCompressionFormat) &&
                     !Enum.IsDefined(typeof(AudioCompressionFormat), audioCompressionFormat)) ||
                    (Manages(ManagedImportFields.AudioSampleRate) &&
                     !Enum.IsDefined(typeof(AudioSampleRateSetting), audioSampleRateSetting)) ||
                    (Manages(ManagedImportFields.AudioLoadType) &&
                     !Enum.IsDefined(typeof(AudioClipLoadType), audioLoadType)))
                {
                    error = "A managed field contains an unsupported importer enum.";
                    return false;
                }

                if (Manages(ManagedImportFields.AudioQuality) &&
                    (float.IsNaN(audioQuality) || float.IsInfinity(audioQuality) ||
                     audioQuality < 0f || audioQuality > 1f))
                {
                    error = "Audio quality must be between zero and one.";
                    return false;
                }

                if (Manages(ManagedImportFields.AudioSampleRate) &&
                    audioSampleRateSetting == AudioSampleRateSetting.OverrideSampleRate &&
                    audioSampleRateOverride <= 0)
                {
                    error = "Audio sample-rate override must be positive.";
                    return false;
                }

                return true;
            }

            internal static OptimizationProfile Create(
                string id,
                string displayName,
                int maxTextureSize,
                int textureCompressionQuality,
                float audioQuality,
                AudioClipLoadType audioLoadType,
                TextureImporterCompression textureCompression =
                    TextureImporterCompression.Compressed,
                TextureImporterFormat textureFormat =
                    TextureImporterFormat.Automatic,
                AudioCompressionFormat audioCompressionFormat =
                    AudioCompressionFormat.Vorbis,
                AudioSampleRateSetting audioSampleRateSetting =
                    AudioSampleRateSetting.OptimizeSampleRate,
                int audioSampleRateOverride = 44100,
                float streamingThresholdSeconds = 10f)
            {
                return new OptimizationProfile
                {
                    id = id,
                    displayName = displayName,
                    maxTextureSize = maxTextureSize,
                    textureCompressionQuality = textureCompressionQuality,
                    textureCompression = textureCompression,
                    textureFormat = textureFormat,
                    audioCompressionFormat = audioCompressionFormat,
                    audioQuality = audioQuality,
                    audioSampleRateSetting = audioSampleRateSetting,
                    audioSampleRateOverride = audioSampleRateOverride,
                    audioLoadType = audioLoadType,
                    streamingThresholdSeconds = streamingThresholdSeconds
                };
            }
        }

        [Serializable]
        public sealed class OptimizationPathRule
        {
            [SerializeField]
            private string pathPrefix = "Assets/";

            [SerializeField]
            private AssetKind assetKind = AssetKind.Unknown;

            [SerializeField]
            private string profileId = "balanced";

            [SerializeField]
            private bool isExcluded;

            public string PathPrefix => pathPrefix;
            public AssetKind AssetKind => assetKind;
            public string ProfileId => profileId;
            public bool IsExcluded => isExcluded;

            internal static OptimizationPathRule Create(
                string pathPrefix,
                AssetKind assetKind,
                string profileId,
                bool isExcluded)
            {
                return new OptimizationPathRule
                {
                    pathPrefix = pathPrefix,
                    assetKind = assetKind,
                    profileId = profileId,
                    isExcluded = isExcluded
                };
            }
        }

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

        [Serializable]
        public sealed class PlatformDescriptor
        {
            public PlatformDescriptor(
                string id,
                string displayName,
                BuildTarget target,
                BuildTargetGroup group,
                string importerPlatformName,
                bool isActive,
                bool isSupported)
            {
                Id = id;
                DisplayName = displayName;
                Target = target;
                Group = group;
                ImporterPlatformName = importerPlatformName;
                IsActive = isActive;
                IsSupported = isSupported;
            }

            public string Id { get; }
            public string DisplayName { get; }
            public BuildTarget Target { get; }
            public BuildTargetGroup Group { get; }
            public string ImporterPlatformName { get; }
            public bool IsActive { get; }
            public bool IsSupported { get; }
        }

        [Serializable]
        public sealed class EvidenceEntry
        {
            public EvidenceEntry(
                string id,
                string title,
                string documentationUrl,
                string applicability,
                string verifiedDate)
            {
                Id = id;
                Title = title;
                DocumentationUrl = documentationUrl;
                Applicability = applicability;
                VerifiedDate = verifiedDate;
            }

            public string Id { get; }
            public string Title { get; }
            public string DocumentationUrl { get; }
            public string Applicability { get; }
            public string VerifiedDate { get; }
        }

        [Serializable]
        public sealed class OptimizationFinding
        {
            public OptimizationFinding(
                string ruleId,
                string assetPath,
                AssetKind assetKind,
                FindingSeverity severity,
                ChangeSafety safety,
                EvidenceKind evidenceKind,
                string title,
                string details,
                long currentBytes,
                long estimatedBytes)
                : this(
                    ruleId,
                    assetPath,
                    assetKind,
                    severity,
                    safety,
                    evidenceKind,
                    title,
                    details,
                    currentBytes,
                    estimatedBytes,
                    null)
            {
            }

            internal OptimizationFinding(
                string ruleId,
                string assetPath,
                AssetKind assetKind,
                FindingSeverity severity,
                ChangeSafety safety,
                EvidenceKind evidenceKind,
                string title,
                string details,
                long currentBytes,
                long estimatedBytes,
                OptimizationChangeProposal proposal)
            {
                RuleId = ruleId;
                AssetPath = assetPath;
                AssetKind = assetKind;
                Severity = severity;
                Safety = safety;
                EvidenceKind = evidenceKind;
                Title = title;
                Details = details;
                CurrentBytes = currentBytes;
                EstimatedBytes = estimatedBytes;
                Proposal = proposal;
            }

            public string RuleId { get; }
            public string AssetPath { get; }
            public AssetKind AssetKind { get; }
            public FindingSeverity Severity { get; }
            public ChangeSafety Safety { get; }
            public EvidenceKind EvidenceKind { get; }
            public string Title { get; }
            public string Details { get; }
            public long CurrentBytes { get; }
            public long EstimatedBytes { get; }
            public long EstimatedSavingsBytes =>
                Math.Max(0L, CurrentBytes - EstimatedBytes);
            internal OptimizationChangeProposal Proposal { get; }
        }

        internal sealed class OptimizationPropertyValue :
            IEquatable<OptimizationPropertyValue>
        {
            private OptimizationPropertyValue(
                PropertyValueKind kind,
                bool booleanValue,
                int integerValue,
                float floatValue)
            {
                Kind = kind;
                BooleanValue = booleanValue;
                IntegerValue = integerValue;
                FloatValue = floatValue;
            }

            public PropertyValueKind Kind { get; }
            public bool BooleanValue { get; }
            public int IntegerValue { get; }
            public float FloatValue { get; }

            public static OptimizationPropertyValue FromBoolean(bool value)
            {
                return new OptimizationPropertyValue(
                    PropertyValueKind.Boolean,
                    value,
                    0,
                    0f);
            }

            public static OptimizationPropertyValue FromInteger(int value)
            {
                return new OptimizationPropertyValue(
                    PropertyValueKind.Integer,
                    false,
                    value,
                    0f);
            }

            public static OptimizationPropertyValue FromFloat(float value)
            {
                return new OptimizationPropertyValue(
                    PropertyValueKind.Float,
                    false,
                    0,
                    value);
            }

            public bool Equals(OptimizationPropertyValue other)
            {
                if (ReferenceEquals(other, null) || Kind != other.Kind)
                {
                    return false;
                }

                switch (Kind)
                {
                    case PropertyValueKind.Boolean:
                        return BooleanValue == other.BooleanValue;
                    case PropertyValueKind.Integer:
                        return IntegerValue == other.IntegerValue;
                    case PropertyValueKind.Float:
                        return FloatValue.Equals(other.FloatValue);
                    default:
                        return false;
                }
            }

            public override bool Equals(object obj)
            {
                return Equals(obj as OptimizationPropertyValue);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (int)Kind;
                    hash = (hash * 397) ^ BooleanValue.GetHashCode();
                    hash = (hash * 397) ^ IntegerValue;
                    hash = (hash * 397) ^ FloatValue.GetHashCode();
                    return hash;
                }
            }

            public string ToDisplayString(ImporterProperty property)
            {
                switch (property)
                {
                    case ImporterProperty.TextureCompression:
                        return ((TextureImporterCompression)IntegerValue)
                            .ToString();
                    case ImporterProperty.TextureCompressionQuality:
                        return IntegerValue + "%";
                    case ImporterProperty.TextureFormat:
                        return ((TextureImporterFormat)IntegerValue).ToString();
                    case ImporterProperty.AudioLoadType:
                        return ((AudioClipLoadType)IntegerValue).ToString();
                    case ImporterProperty.AudioCompressionFormat:
                        return ((AudioCompressionFormat)IntegerValue)
                            .ToString();
                    case ImporterProperty.AudioQuality:
                        return FloatValue.ToString("0.00");
                    case ImporterProperty.AudioSampleRateSetting:
                        return ((AudioSampleRateSetting)IntegerValue)
                            .ToString();
                    case ImporterProperty.AudioSampleRateOverride:
                        return IntegerValue + " Hz";
                    case ImporterProperty.TextureReadable:
                        return BooleanValue ? "Enabled" : "Disabled";
                    default:
                        return IntegerValue.ToString();
                }
            }
        }

        internal sealed class OptimizationChangeProposal
        {
            public OptimizationChangeProposal(
                ImporterProperty property,
                ImporterSettingScope scope,
                OptimizationPropertyValue expectedValue,
                OptimizationPropertyValue desiredValue)
            {
                Property = property;
                Scope = scope;
                ExpectedValue = expectedValue ??
                    throw new ArgumentNullException(nameof(expectedValue));
                DesiredValue = desiredValue ??
                    throw new ArgumentNullException(nameof(desiredValue));
            }

            public ImporterProperty Property { get; }
            public ImporterSettingScope Scope { get; }
            public OptimizationPropertyValue ExpectedValue { get; }
            public OptimizationPropertyValue DesiredValue { get; }
        }

        internal sealed class OptimizationPlanChange
        {
            public OptimizationPlanChange(
                string assetPath,
                string assetGuid,
                string assetStateFingerprint,
                AssetKind assetKind,
                string ruleId,
                ChangeSafety safety,
                ImporterProperty property,
                ImporterSettingScope scope,
                OptimizationPropertyValue expectedValue,
                OptimizationPropertyValue desiredValue,
                string reason)
            {
                AssetPath = assetPath;
                AssetGuid = assetGuid;
                AssetStateFingerprint = assetStateFingerprint;
                AssetKind = assetKind;
                RuleId = ruleId;
                Safety = safety;
                Property = property;
                Scope = scope;
                ExpectedValue = expectedValue;
                DesiredValue = desiredValue;
                Reason = reason;
            }

            public string AssetPath { get; }
            public string AssetGuid { get; }
            public string AssetStateFingerprint { get; }
            public AssetKind AssetKind { get; }
            public string RuleId { get; }
            public ChangeSafety Safety { get; }
            public ImporterProperty Property { get; }
            public ImporterSettingScope Scope { get; }
            public OptimizationPropertyValue ExpectedValue { get; }
            public OptimizationPropertyValue DesiredValue { get; }
            public string Reason { get; }
            public string SelectionKey =>
                $"{AssetGuid}|{(int)Scope}|{(int)Property}";
        }

        internal sealed class OptimizationPlan
        {
            private readonly IReadOnlyList<OptimizationPlanChange> _changes;

            public OptimizationPlan(
                string configGuid,
                string configFingerprint,
                PlatformDescriptor platform,
                DateTime capturedAtUtc,
                IEnumerable<OptimizationPlanChange> changes)
            {
                ConfigGuid = configGuid;
                ConfigFingerprint = configFingerprint;
                Platform = platform ??
                    throw new ArgumentNullException(nameof(platform));
                CapturedAtUtc = capturedAtUtc;
                var copiedChanges = changes == null
                    ? new List<OptimizationPlanChange>()
                    : new List<OptimizationPlanChange>(changes);
                _changes = copiedChanges.AsReadOnly();
            }

            public string ConfigGuid { get; }
            public string ConfigFingerprint { get; }
            public PlatformDescriptor Platform { get; }
            public DateTime CapturedAtUtc { get; }
            public IReadOnlyList<OptimizationPlanChange> Changes => _changes;
        }

        internal sealed class OptimizationApplyResult
        {
            public OptimizationApplyResult(
                OptimizationApplyStatus status,
                int appliedAssetCount,
                string restorePointPath,
                string message)
            {
                Status = status;
                AppliedAssetCount = appliedAssetCount;
                RestorePointPath = restorePointPath ?? string.Empty;
                Message = message ?? string.Empty;
            }

            public OptimizationApplyStatus Status { get; }
            public int AppliedAssetCount { get; }
            public string RestorePointPath { get; }
            public string Message { get; }
            public bool IsSuccess =>
                Status == OptimizationApplyStatus.Succeeded ||
                Status == OptimizationApplyStatus.NoChanges;
        }

        [Serializable]
        public sealed class OptimizationChange
        {
            public OptimizationChange(
                string assetPath,
                ChangeKind kind,
                ChangeSafety safety,
                OptimizationProfile profile,
                string reason)
            {
                AssetPath = assetPath;
                Kind = kind;
                Safety = safety;
                Profile = profile;
                Reason = reason;
            }

            public string AssetPath { get; }
            public ChangeKind Kind { get; }
            public ChangeSafety Safety { get; }
            public OptimizationProfile Profile { get; }
            public string Reason { get; }
        }

        [Serializable]
        public sealed class AnalysisResult
        {
            private readonly List<OptimizationFinding> _findings;

            public AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings)
                : this(snapshot, findings, string.Empty, string.Empty)
            {
            }

            internal AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings,
                string configGuid,
                string configFingerprint)
                : this(
                    snapshot,
                    findings,
                    configGuid,
                    configFingerprint,
                    null)
            {
            }

            internal AnalysisResult(
                OptimizationAssetSnapshot snapshot,
                List<OptimizationFinding> findings,
                string configGuid,
                string configFingerprint,
                OptimizationSizeSnapshot sizeSnapshot)
            {
                Snapshot = snapshot;
                _findings = findings ?? new List<OptimizationFinding>();
                ConfigGuid = configGuid ?? string.Empty;
                ConfigFingerprint = configFingerprint ?? string.Empty;
                SizeSnapshot = sizeSnapshot;
            }

            public OptimizationAssetSnapshot Snapshot { get; }
            public IReadOnlyList<OptimizationFinding> Findings => _findings;
            internal string ConfigGuid { get; }
            internal string ConfigFingerprint { get; }
            internal OptimizationSizeSnapshot SizeSnapshot { get; }
        }
    }
}
