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

            /// <summary>Sprites imported for the first time use Sprite Mode Single; existing sprites are kept.</summary>
            TextureSpriteMode = 512,
            AudioForceToMono = 1024,
            AudioPreload = 2048,
            AudioLoadInBackground = 4096,
            AudioClipFlags = AudioForceToMono | AudioPreload | AudioLoadInBackground,
            LegacyDefaults = TextureMaxSize | TextureCompression | TextureCompressionQuality |
                             AudioLoadType | AudioCompressionFormat | AudioQuality | AudioSampleRate,
            MobileDefaults = LegacyDefaults | TexturePlatformOverrides | TextureSpriteMode,
            All = LegacyDefaults | TextureReadable | TexturePlatformOverrides | TextureSpriteMode | AudioClipFlags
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
            TextureOverrideEnabled,
            AudioForceToMono,
            AudioPreload,
            AudioLoadInBackground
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
