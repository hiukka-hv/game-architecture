using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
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
            TexturePlatformOverrides = 256,
            LegacyDefaults = TextureMaxSize | TextureCompression | TextureCompressionQuality |
                             AudioLoadType | AudioCompressionFormat | AudioQuality | AudioSampleRate,
            MobileDefaults = LegacyDefaults | TexturePlatformOverrides,
            All = LegacyDefaults | TextureReadable | TexturePlatformOverrides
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
            AudioSampleRateOverride,
            TextureOverrideEnabled
        }

        internal enum ImporterSettingScope
        {
            Default,
            PlatformOverride,
            NamedPlatformOverride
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
    }
}
