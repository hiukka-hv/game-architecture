using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal static class OptimizationEvidenceCatalog
    {
        private const string VerifiedDate = "2026-08-31";

        public static IReadOnlyList<OptimizationModels.EvidenceEntry> Create()
        {
            return new List<OptimizationModels.EvidenceEntry>
            {
                new OptimizationModels.EvidenceEntry(
                    "texture-importer",
                    "Texture importer settings",
                    "https://docs.unity3d.com/ScriptReference/TextureImporter.html",
                    "Use current Editor API; review target format support.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "texture-platform-settings",
                    "Texture platform overrides",
                    "https://docs.unity3d.com/ScriptReference/" +
                    "TextureImporterPlatformSettings.html",
                    "Override flag, target name, format, and compression " +
                    "quality are target-specific data.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "audio-sample-settings",
                    "Audio sample settings",
                    "https://docs.unity3d.com/ScriptReference/" +
                    "AudioImporterSampleSettings.html",
                    "Quality is normalized from 0 to 1; sample-rate policy " +
                    "controls import conversion.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "asset-postprocessor",
                    "Versioned import processing",
                    "https://docs.unity3d.com/ScriptReference/" +
                    "AssetPostprocessor.html",
                    "Behavior changes require a processor version bump.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "build-report",
                    "Measured build output",
                    "https://docs.unity3d.com/ScriptReference/" +
                    "Build.Reporting.BuildReport.html",
                    "A matching successful report supplies total build " +
                    "output; the last successful report is stored per " +
                    "target under Library.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "build-report-packed-assets",
                    "Packed asset contribution",
                    "https://docs.unity3d.com/ScriptReference/" +
                    "Build.Reporting.BuildReport-packedAssets.html",
                    "PackedAssetInfo is a pre-compression contribution and " +
                    "is measured only when complete asset contents are " +
                    "available for the analyzed target.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "editor-native-memory",
                    "Editor native memory measurement",
                    "https://docs.unity3d.com/ScriptReference/Profiling." +
                    "Profiler.GetRuntimeMemorySizeLong.html",
                    "Measures native memory reported by the Editor profiler; " +
                    "zero is treated as unavailable and is not device proof.",
                    VerifiedDate),
                new OptimizationModels.EvidenceEntry(
                    "build-report-postprocessor",
                    "Successful build report capture",
                    "https://docs.unity3d.com/ScriptReference/Build." +
                    "IPostprocessBuildWithReport.html",
                    "Successful reports are persisted after a build; capture " +
                    "errors warn without failing the player build.",
                    VerifiedDate)
            };
        }
    }
}
