using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationAssetPostprocessor : AssetPostprocessor
    {
        private const uint ProcessorVersion = 4;
        private const string SuppressionDirectory =
            "Library/UnityArchitect/Optimization/ImportSuppression";
        private static readonly TimeSpan SuppressionLifetime =
            TimeSpan.FromHours(2d);
        private static readonly int CurrentProcessId = GetCurrentProcessId();
        private static readonly OptimizationRuleResolver RuleResolver =
            new OptimizationRuleResolver();

        private static int _suppressionCount;

        public override uint GetVersion()
        {
            return ProcessorVersion;
        }

        private void OnPreprocessTexture()
        {
            if (!CanProcessPath(assetPath) ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            OptimizationProjectConfig config = GetActiveConfig();
            RegisterDependencies(config);
            if (IsSuppressed(assetPath) || config == null ||
                !config.ShouldApplyImport(assetImporter.importSettingsMissing))
            {
                return;
            }

            if (EditorUtility.IsDirty(config))
            {
                UnityEngine.Debug.LogError(
                    $"Optimizer skipped {assetPath}: save the active config " +
                    "before importing assets.",
                    config);
                return;
            }

            if (!config.TryValidate(out string configError))
            {
                UnityEngine.Debug.LogError(
                    $"Optimizer skipped {assetPath}: {configError}",
                    config);
                return;
            }

            if (EditorUtility.IsDirty(config))
            {
                UnityEngine.Debug.LogError(
                    $"Optimizer skipped {assetPath}: save the active config " +
                    "before importing assets.",
                    config);
                return;
            }

            OptimizationModels.OptimizationProfile profile =
                RuleResolver.Resolve(
                    config,
                    assetPath,
                    OptimizationModels.AssetKind.Texture);
            if (profile != null && assetImporter is TextureImporter importer)
            {
                if (!profile.TryValidate(out string error))
                {
                    UnityEngine.Debug.LogError(
                        $"Optimizer skipped {assetPath}: {error}",
                        config);
                    return;
                }

                OptimizationImportPolicy.Apply(
                    importer,
                    profile);
            }
        }

        private void OnPreprocessAudio()
        {
            if (!CanProcessPath(assetPath) ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            OptimizationProjectConfig config = GetActiveConfig();
            RegisterDependencies(config);
            if (IsSuppressed(assetPath) || config == null ||
                !config.ShouldApplyImport(assetImporter.importSettingsMissing))
            {
                return;
            }

            if (EditorUtility.IsDirty(config))
            {
                UnityEngine.Debug.LogError(
                    $"Optimizer skipped {assetPath}: save the active config " +
                    "before importing assets.",
                    config);
                return;
            }

            if (!config.TryValidate(out string configError))
            {
                UnityEngine.Debug.LogError(
                    $"Optimizer skipped {assetPath}: {configError}",
                    config);
                return;
            }

            if (EditorUtility.IsDirty(config))
            {
                UnityEngine.Debug.LogError(
                    $"Optimizer skipped {assetPath}: save the active config " +
                    "before importing assets.",
                    config);
                return;
            }

            OptimizationModels.OptimizationProfile profile =
                RuleResolver.Resolve(
                    config,
                    assetPath,
                    OptimizationModels.AssetKind.Audio);
            if (profile != null && assetImporter is AudioImporter importer)
            {
                if (!profile.TryValidate(out string error))
                {
                    UnityEngine.Debug.LogError(
                        $"Optimizer skipped {assetPath}: {error}",
                        config);
                    return;
                }

                OptimizationImportPolicy.Apply(
                    importer,
                    profile);
            }
        }

        internal static bool CanProcessPath(string path)
        {
            return !string.IsNullOrWhiteSpace(path) &&
                   path.StartsWith(
                       "Assets/",
                       StringComparison.OrdinalIgnoreCase);
        }

        internal static IDisposable Suppress()
        {
            _suppressionCount++;
            return new SuppressionScope(Array.Empty<string>(), true);
        }

        internal static IDisposable Suppress(
            IEnumerable<string> assetPaths)
        {
            var markers = new List<string>();
            try
            {
                if (assetPaths != null)
                {
                    foreach (string assetPath in assetPaths)
                    {
                        string markerPath = CreateSuppressionMarker(assetPath);
                        if (!string.IsNullOrEmpty(markerPath))
                        {
                            markers.Add(markerPath);
                        }
                    }
                }

                return new SuppressionScope(markers, false);
            }
            catch
            {
                for (int index = 0; index < markers.Count; index++)
                {
                    DeleteMarker(markers[index]);
                }

                throw;
            }
        }

        private void RegisterDependencies(OptimizationProjectConfig config)
        {
            context.DependsOnCustomDependency(
                OptimizationProjectConfig.ActiveConfigDependencyName);
            if (config == null)
            {
                return;
            }

            string configPath = AssetDatabase.GetAssetPath(config);
            if (!string.IsNullOrEmpty(configPath))
            {
                context.DependsOnArtifact(configPath);
            }
        }

        private static OptimizationProjectConfig GetActiveConfig()
        {
            return OptimizationProjectConfig.TryGetActive(
                out OptimizationProjectConfig config)
                ? config
                : null;
        }

        internal static bool IsSuppressed(string path)
        {
            if (_suppressionCount > 0)
            {
                return true;
            }

            string markerPath = GetSuppressionMarkerPath(path);
            if (string.IsNullOrEmpty(markerPath) || !File.Exists(markerPath))
            {
                return false;
            }

            try
            {
                string[] values = File.ReadAllText(markerPath).Split('|');
                if (values.Length != 2 ||
                    !int.TryParse(
                        values[0],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out int processId) ||
                    !long.TryParse(
                        values[1],
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture,
                        out long createdTicks) ||
                    createdTicks < DateTime.MinValue.Ticks ||
                    createdTicks > DateTime.MaxValue.Ticks)
                {
                    return ShouldKeepMalformedMarker(markerPath);
                }

                DateTime createdAtUtc = new DateTime(
                    createdTicks,
                    DateTimeKind.Utc);
                if (DateTime.UtcNow - createdAtUtc > SuppressionLifetime ||
                    !IsProcessRunning(processId))
                {
                    DeleteMarker(markerPath);
                    return false;
                }

                return true;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        private static string CreateSuppressionMarker(string path)
        {
            string markerPath = GetSuppressionMarkerPath(path);
            if (string.IsNullOrEmpty(markerPath))
            {
                return string.Empty;
            }

            Directory.CreateDirectory(SuppressionDirectory);
            string value =
                CurrentProcessId.ToString(
                    CultureInfo.InvariantCulture) +
                "|" +
                DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
            File.WriteAllText(markerPath, value);
            return markerPath;
        }

        private static string GetSuppressionMarkerPath(string path)
        {
            if (!CanProcessPath(path))
            {
                return string.Empty;
            }

            string normalized = path.Replace('\\', '/').ToLowerInvariant();
            string name = Hash128.Compute(normalized) + ".lock";
            return Path.Combine(SuppressionDirectory, name)
                .Replace('\\', '/');
        }

        private static bool IsProcessRunning(int processId)
        {
            try
            {
                using (Process process = Process.GetProcessById(processId))
                {
                    return !process.HasExited;
                }
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return true;
            }
            catch (NotSupportedException)
            {
                return true;
            }
        }

        private static int GetCurrentProcessId()
        {
            using (Process process = Process.GetCurrentProcess())
            {
                return process.Id;
            }
        }

        private static bool ShouldKeepMalformedMarker(string markerPath)
        {
            try
            {
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(markerPath) <=
                    SuppressionLifetime)
                {
                    return true;
                }

                DeleteMarker(markerPath);
                return false;
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
        }

        private static void DeleteMarker(string markerPath)
        {
            try
            {
                if (File.Exists(markerPath))
                {
                    File.Delete(markerPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private sealed class SuppressionScope : IDisposable
        {
            private readonly IReadOnlyList<string> _markerPaths;
            private readonly bool _isGlobal;
            private bool _isDisposed;

            public SuppressionScope(
                IReadOnlyList<string> markerPaths,
                bool isGlobal)
            {
                _markerPaths = markerPaths ?? Array.Empty<string>();
                _isGlobal = isGlobal;
            }

            public void Dispose()
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                for (int index = 0; index < _markerPaths.Count; index++)
                {
                    DeleteMarker(_markerPaths[index]);
                }

                if (_isGlobal)
                {
                    _suppressionCount = Math.Max(0, _suppressionCount - 1);
                }
            }
        }
    }
}
