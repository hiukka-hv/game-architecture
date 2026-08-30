using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    internal sealed class OptimizationImporterGateway
    {
        internal const int RestorePointSchemaVersion = 2;

        internal enum StoredValueSelection
        {
            Before,
            After
        }

        [Serializable]
        internal sealed class PlatformState
        {
            public int buildTarget;
            public int buildTargetGroup;
            public string importerPlatformName;

            public static PlatformState FromDescriptor(
                OptimizationModels.PlatformDescriptor descriptor)
            {
                if (descriptor == null)
                {
                    return null;
                }

                return new PlatformState
                {
                    buildTarget = (int)descriptor.Target,
                    buildTargetGroup = (int)descriptor.Group,
                    importerPlatformName =
                        descriptor.ImporterPlatformName ?? string.Empty
                };
            }

            public bool Matches(
                OptimizationModels.PlatformDescriptor descriptor)
            {
                return descriptor != null &&
                       buildTarget == (int)descriptor.Target &&
                       buildTargetGroup == (int)descriptor.Group &&
                       string.Equals(
                           importerPlatformName ?? string.Empty,
                           descriptor.ImporterPlatformName ?? string.Empty,
                           StringComparison.Ordinal);
            }
        }

        [Serializable]
        internal sealed class ValueState
        {
            public int kind;
            public bool booleanValue;
            public int integerValue;
            public float floatValue;

            public static ValueState FromModel(
                OptimizationModels.OptimizationPropertyValue value)
            {
                if (value == null)
                {
                    return null;
                }

                return new ValueState
                {
                    kind = (int)value.Kind,
                    booleanValue = value.BooleanValue,
                    integerValue = value.IntegerValue,
                    floatValue = value.FloatValue
                };
            }

            public OptimizationModels.OptimizationPropertyValue ToModel()
            {
                switch ((OptimizationModels.PropertyValueKind)kind)
                {
                    case OptimizationModels.PropertyValueKind.Boolean:
                        return OptimizationModels.OptimizationPropertyValue
                            .FromBoolean(booleanValue);
                    case OptimizationModels.PropertyValueKind.Integer:
                        return OptimizationModels.OptimizationPropertyValue
                            .FromInteger(integerValue);
                    case OptimizationModels.PropertyValueKind.Float:
                        return OptimizationModels.OptimizationPropertyValue
                            .FromFloat(floatValue);
                    default:
                        return null;
                }
            }

            public bool Matches(
                OptimizationModels.OptimizationPropertyValue value)
            {
                OptimizationModels.OptimizationPropertyValue stored =
                    ToModel();
                if (stored == null || value == null ||
                    stored.Kind != value.Kind)
                {
                    return false;
                }

                return stored.Kind ==
                       OptimizationModels.PropertyValueKind.Float
                    ? Math.Abs(stored.FloatValue - value.FloatValue) <= 0.0001f
                    : stored.Equals(value);
            }

        }

        [Serializable]
        internal sealed class PropertyState
        {
            public int property;
            public int scope;
            public ValueState beforeValue;
            public ValueState afterValue;

            public OptimizationModels.ImporterProperty Property =>
                (OptimizationModels.ImporterProperty)property;

            public OptimizationModels.ImporterSettingScope Scope =>
                (OptimizationModels.ImporterSettingScope)scope;
        }

        [Serializable]
        internal sealed class AssetState
        {
            public string assetGuid;
            public string assetPath;
            public int assetKind;
            public string preApplyFingerprint;
            public string postApplyFingerprint;
            public List<PropertyState> properties =
                new List<PropertyState>();

            public OptimizationModels.AssetKind AssetKind =>
                (OptimizationModels.AssetKind)assetKind;
        }

        [Serializable]
        internal sealed class RestorePointState
        {
            public int schemaVersion = RestorePointSchemaVersion;
            public string transactionId;
            public string createdAtUtc;
            public string committedAtUtc;
            public string restoredAtUtc;
            public string configGuid;
            public string configFingerprint;
            public bool isCommitted;
            public bool isRestored;
            public string failureMessage;
            public PlatformState platform;
            public List<AssetState> assets = new List<AssetState>();
        }

        internal sealed class ResolvedImporter
        {
            public ResolvedImporter(
                string guid,
                string path,
                AssetImporter importer)
            {
                Guid = guid;
                Path = path;
                Importer = importer;
            }

            public string Guid { get; }
            public string Path { get; }
            public AssetImporter Importer { get; }
        }

        internal bool TryGetActiveConfiguration(
            out string guid,
            out string fingerprint,
            out string error)
        {
            guid = string.Empty;
            fingerprint = string.Empty;
            error = string.Empty;

            try
            {
                if (!OptimizationProjectConfig.TryGetActive(
                        out OptimizationProjectConfig config) ||
                    config == null)
                {
                    error = "No active optimization config is registered.";
                    return false;
                }

                if (!config.TryGetIdentity(out guid, out fingerprint))
                {
                    error = "The active optimization config has no stable " +
                            "asset identity.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not inspect the active optimization config: " +
                        exception.Message;
                return false;
            }
        }

        internal bool TryGetActivePlatform(
            out OptimizationModels.PlatformDescriptor platform,
            out string error)
        {
            platform = null;
            error = string.Empty;

            try
            {
                platform = new OptimizationPlatformResolver().ResolveActive();
                if (platform == null || !platform.IsSupported ||
                    platform.Group == BuildTargetGroup.Unknown)
                {
                    error = "The active build target is not supported by the " +
                            "optimization importer transaction.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not resolve the active build target: " +
                        exception.Message;
                return false;
            }
        }

        internal bool TryResolveImporter(
            string assetGuid,
            string expectedPath,
            bool requireExpectedPath,
            OptimizationModels.AssetKind assetKind,
            out ResolvedImporter resolved,
            out string error)
        {
            resolved = null;
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(assetGuid))
            {
                error = "An importer transaction entry has no asset GUID.";
                return false;
            }

            try
            {
                string path = AssetDatabase.GUIDToAssetPath(assetGuid);
                if (string.IsNullOrEmpty(path))
                {
                    error = $"Asset GUID {assetGuid} no longer resolves.";
                    return false;
                }

                if (requireExpectedPath && !string.Equals(
                        path,
                        expectedPath,
                        StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Asset {assetGuid} moved from {expectedPath} " +
                            $"to {path}.";
                    return false;
                }

                string resolvedGuid = AssetDatabase.AssetPathToGUID(path);
                if (!string.Equals(
                        resolvedGuid,
                        assetGuid,
                        StringComparison.OrdinalIgnoreCase))
                {
                    error = $"Asset path {path} no longer maps to GUID " +
                            $"{assetGuid}.";
                    return false;
                }

                AssetImporter importer = AssetImporter.GetAtPath(path);
                if (importer == null)
                {
                    error = $"No importer exists for asset {path}.";
                    return false;
                }

                if (!ImporterMatchesKind(importer, assetKind))
                {
                    error = $"Importer type changed for asset {path}.";
                    return false;
                }

                resolved = new ResolvedImporter(
                    resolvedGuid,
                    path,
                    importer);
                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not resolve asset GUID {assetGuid}: " +
                        exception.Message;
                return false;
            }
        }

        internal bool IsEditorReady(out string error)
        {
            error = string.Empty;
            if (EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
            {
                error = "Importer transactions are unavailable while the " +
                        "Editor is playing, compiling, or updating assets.";
                return false;
            }

            return true;
        }

        internal bool TryGetAssetFingerprint(
            string assetPath,
            out string fingerprint,
            out string error)
        {
            fingerprint = string.Empty;
            error = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(assetPath))
                {
                    error = "Cannot fingerprint an empty asset path.";
                    return false;
                }

                fingerprint = AssetDatabase.GetAssetDependencyHash(assetPath)
                    .ToString();
                if (string.IsNullOrEmpty(fingerprint))
                {
                    error = $"Asset {assetPath} has no dependency hash.";
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not fingerprint asset {assetPath}: " +
                        exception.Message;
                return false;
            }
        }

        internal bool TryReadProperty(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;

            if (!TryValidatePropertyRequest(
                    importer,
                    property,
                    scope,
                    platform,
                    out error))
            {
                return false;
            }

            try
            {
                if (importer is TextureImporter textureImporter)
                {
                    return TryReadTextureProperty(
                        textureImporter,
                        property,
                        scope,
                        platform,
                        out value,
                        out error);
                }

                if (importer is AudioImporter audioImporter)
                {
                    return TryReadAudioProperty(
                        audioImporter,
                        property,
                        scope,
                        platform,
                        out value,
                        out error);
                }

                error = "Unsupported importer type.";
                return false;
            }
            catch (Exception exception)
            {
                error = $"Could not read importer property {property}: " +
                        exception.Message;
                return false;
            }
        }

        internal static bool TryValidateWriteProperty(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState value,
            out string error)
        {
            error = string.Empty;
            if (!TryValidatePropertyRequest(
                    importer,
                    property,
                    scope,
                    platform,
                    out error) ||
                !TryValidateValue(property, value, out error))
            {
                return false;
            }

            if (property != OptimizationModels.ImporterProperty.TextureFormat)
            {
                return true;
            }

            var textureImporter = importer as TextureImporter;
            if (textureImporter == null ||
                !TextureImporter.IsPlatformTextureFormatValid(
                    textureImporter.textureType,
                    (BuildTarget)platform.buildTarget,
                    (TextureImporterFormat)value.integerValue))
            {
                error = $"Texture format {(TextureImporterFormat)value.integerValue} " +
                        "is not valid for the captured target.";
                return false;
            }

            return true;
        }

        internal bool TryWriteAsset(
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            bool requireCapturedPath,
            string undoName,
            out string resolvedPath,
            out string error)
        {
            resolvedPath = string.Empty;
            error = string.Empty;
            if (state == null)
            {
                error = "Cannot write a null importer state.";
                return false;
            }

            if (!TryResolveImporter(
                    state.assetGuid,
                    state.assetPath,
                    requireCapturedPath,
                    state.AssetKind,
                    out ResolvedImporter resolved,
                    out error))
            {
                return false;
            }

            resolvedPath = resolved.Path;

            try
            {
                if (!string.IsNullOrEmpty(undoName))
                {
                    Undo.RegisterCompleteObjectUndo(
                        resolved.Importer,
                        undoName);
                }

                var handledPropertyIndexes = new HashSet<int>();
                for (int index = 0; index < state.properties.Count; index++)
                {
                    if (handledPropertyIndexes.Contains(index))
                    {
                        continue;
                    }

                    PropertyState propertyState = state.properties[index];
                    if (TryFindAudioSampleRatePair(
                            state.properties,
                            index,
                            out int sampleRateSettingIndex,
                            out int sampleRateOverrideIndex))
                    {
                        PropertyState sampleRateSetting =
                            state.properties[sampleRateSettingIndex];
                        PropertyState sampleRateOverride =
                            state.properties[sampleRateOverrideIndex];
                        ValueState selectedSetting = selection ==
                            StoredValueSelection.Before
                            ? sampleRateSetting.beforeValue
                            : sampleRateSetting.afterValue;
                        ValueState selectedOverride = selection ==
                            StoredValueSelection.Before
                            ? sampleRateOverride.beforeValue
                            : sampleRateOverride.afterValue;
                        if (!TryWriteAudioSampleRatePair(
                                resolved.Importer,
                                sampleRateSetting.Scope,
                                platform,
                                selectedSetting,
                                selectedOverride,
                                out error))
                        {
                            error = $"{resolved.Path}: {error}";
                            return false;
                        }

                        handledPropertyIndexes.Add(sampleRateSettingIndex);
                        handledPropertyIndexes.Add(sampleRateOverrideIndex);
                        continue;
                    }

                    ValueState selected =
                        selection == StoredValueSelection.Before
                            ? propertyState.beforeValue
                            : propertyState.afterValue;
                    if (!TryWriteProperty(
                            resolved.Importer,
                            propertyState.Property,
                            propertyState.Scope,
                            platform,
                            selected,
                            out error))
                    {
                        error = $"{resolved.Path}: {error}";
                        return false;
                    }
                }

                EditorUtility.SetDirty(resolved.Importer);
                AssetDatabase.WriteImportSettingsIfDirty(resolved.Path);
                AssetDatabase.ImportAsset(
                    resolved.Path,
                    ImportAssetOptions.ForceUpdate |
                    ImportAssetOptions.ForceSynchronousImport);
                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not import {resolved.Path}: " +
                        exception.Message;
                return false;
            }
        }

        private static bool TryFindAudioSampleRatePair(
            IReadOnlyList<PropertyState> properties,
            int propertyIndex,
            out int sampleRateSettingIndex,
            out int sampleRateOverrideIndex)
        {
            sampleRateSettingIndex = -1;
            sampleRateOverrideIndex = -1;
            if (properties == null || propertyIndex < 0 ||
                propertyIndex >= properties.Count)
            {
                return false;
            }

            PropertyState property = properties[propertyIndex];
            if (property == null ||
                (property.Property != OptimizationModels.ImporterProperty
                     .AudioSampleRateSetting &&
                 property.Property != OptimizationModels.ImporterProperty
                     .AudioSampleRateOverride))
            {
                return false;
            }

            for (int index = 0; index < properties.Count; index++)
            {
                PropertyState candidate = properties[index];
                if (candidate == null || candidate.Scope != property.Scope)
                {
                    continue;
                }

                if (candidate.Property == OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting)
                {
                    sampleRateSettingIndex = index;
                }
                else if (candidate.Property ==
                         OptimizationModels.ImporterProperty
                             .AudioSampleRateOverride)
                {
                    sampleRateOverrideIndex = index;
                }
            }

            return sampleRateSettingIndex >= 0 &&
                   sampleRateOverrideIndex >= 0;
        }

        private static bool TryWriteAudioSampleRatePair(
            AssetImporter importer,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState sampleRateSetting,
            ValueState sampleRateOverride,
            out string error)
        {
            error = string.Empty;
            if (!(importer is AudioImporter audioImporter) ||
                !TryValidatePropertyRequest(
                    importer,
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting,
                    scope,
                    platform,
                    out error) ||
                !TryValidatePropertyRequest(
                    importer,
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride,
                    scope,
                    platform,
                    out error) ||
                !TryValidateValue(
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateSetting,
                    sampleRateSetting,
                    out error) ||
                !TryValidateValue(
                    OptimizationModels.ImporterProperty
                        .AudioSampleRateOverride,
                    sampleRateOverride,
                    out error))
            {
                return false;
            }

            AudioSampleRateSetting setting =
                (AudioSampleRateSetting)sampleRateSetting.integerValue;
            if (!TryValidateAudioSampleRateCombination(
                    setting,
                    (uint)sampleRateOverride.integerValue,
                    out error))
            {
                return false;
            }

            try
            {
                BuildTargetGroup group =
                    (BuildTargetGroup)platform.buildTargetGroup;
                bool isOverride = scope ==
                    OptimizationModels.ImporterSettingScope.PlatformOverride;
                AudioImporterSampleSettings settings;
                if (isOverride)
                {
                    if (!audioImporter.ContainsSampleSettingsOverride(group))
                    {
                        error = "The captured audio platform override no " +
                                "longer exists.";
                        return false;
                    }

                    settings = audioImporter.GetOverrideSampleSettings(group);
                }
                else
                {
                    settings = audioImporter.defaultSampleSettings;
                }

                settings.sampleRateSetting = setting;
                settings.sampleRateOverride =
                    (uint)sampleRateOverride.integerValue;
                if (isOverride)
                {
                    if (!audioImporter.SetOverrideSampleSettings(
                            group,
                            settings))
                    {
                        error = "Unity rejected the audio platform override " +
                                "settings.";
                        return false;
                    }
                }
                else
                {
                    audioImporter.defaultSampleSettings = settings;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not write audio sample-rate settings: " +
                        exception.Message;
                return false;
            }
        }

        internal bool TryVerifyAsset(
            AssetState state,
            PlatformState platform,
            StoredValueSelection selection,
            bool requireCapturedPath,
            string expectedFingerprint,
            out string actualFingerprint,
            out string error)
        {
            actualFingerprint = string.Empty;
            error = string.Empty;
            if (state == null)
            {
                error = "Cannot verify a null importer state.";
                return false;
            }

            if (!TryResolveImporter(
                    state.assetGuid,
                    state.assetPath,
                    requireCapturedPath,
                    state.AssetKind,
                    out ResolvedImporter resolved,
                    out error))
            {
                return false;
            }

            for (int index = 0; index < state.properties.Count; index++)
            {
                PropertyState propertyState = state.properties[index];
                ValueState selected =
                    selection == StoredValueSelection.Before
                        ? propertyState.beforeValue
                        : propertyState.afterValue;
                if (!TryReadProperty(
                        resolved.Importer,
                        propertyState.Property,
                        propertyState.Scope,
                        platform,
                        out OptimizationModels.OptimizationPropertyValue
                            actual,
                        out error))
                {
                    error = $"{resolved.Path}: {error}";
                    return false;
                }

                if (selected == null || !selected.Matches(actual))
                {
                    error = $"Verification failed for {resolved.Path} / " +
                            $"{propertyState.Property} " +
                            $"({propertyState.Scope}).";
                    return false;
                }
            }

            if (!TryGetAssetFingerprint(
                    resolved.Path,
                    out actualFingerprint,
                    out error))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(expectedFingerprint) &&
                !string.Equals(
                    actualFingerprint,
                    expectedFingerprint,
                    StringComparison.Ordinal))
            {
                error = $"Asset fingerprint verification failed for " +
                        $"{resolved.Path}.";
                return false;
            }

            return true;
        }

        internal bool TryWriteRestorePointAtomically(
            string path,
            RestorePointState restorePoint,
            out string error)
        {
            error = string.Empty;
            if (!TryValidateRestorePoint(restorePoint, out error))
            {
                return false;
            }

            string temporaryPath = string.Empty;
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(directory))
                {
                    error = "The restore point path has no directory.";
                    return false;
                }

                Directory.CreateDirectory(directory);
                temporaryPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
                string json = JsonUtility.ToJson(restorePoint, false);
                var encoding = new UTF8Encoding(false);
                using (var stream = new FileStream(
                           temporaryPath,
                           FileMode.CreateNew,
                           FileAccess.Write,
                           FileShare.None))
                using (var writer = new StreamWriter(stream, encoding))
                {
                    writer.Write(json);
                    writer.Flush();
                    stream.Flush(true);
                }

                if (!TryReadRestorePoint(
                        temporaryPath,
                        out RestorePointState loaded,
                        out error))
                {
                    error = "Restore point temp validation failed: " + error;
                    return false;
                }

                if (!string.Equals(
                        json,
                        JsonUtility.ToJson(loaded, false),
                        StringComparison.Ordinal))
                {
                    error = "Restore point temp validation changed its " +
                            "payload.";
                    return false;
                }

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, null);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }

                temporaryPath = string.Empty;
                return true;
            }
            catch (Exception exception)
            {
                error = "Could not atomically write restore point: " +
                        exception.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(temporaryPath))
                {
                    try
                    {
                        if (File.Exists(temporaryPath))
                        {
                            File.Delete(temporaryPath);
                        }
                    }
                    catch (Exception)
                    {
                        // A failed transaction never relies on its temp file.
                    }
                }
            }
        }

        internal bool TryReadRestorePoint(
            string path,
            out RestorePointState restorePoint,
            out string error)
        {
            restorePoint = null;
            error = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    error = "The restore point does not exist.";
                    return false;
                }

                restorePoint = JsonUtility.FromJson<RestorePointState>(
                    File.ReadAllText(path));
                if (!TryValidateRestorePoint(restorePoint, out error))
                {
                    restorePoint = null;
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                error = "Could not read restore point: " + exception.Message;
                restorePoint = null;
                return false;
            }
        }

        internal static void ApplyProfileToDefaults(
            TextureImporter importer,
            OptimizationModels.OptimizationProfile profile)
        {
            if (importer == null)
            {
                throw new ArgumentNullException(nameof(importer));
            }

            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (!profile.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(profile));
            }

            importer.maxTextureSize = profile.MaxTextureSize;
            importer.textureCompression = profile.TextureCompression;
            importer.compressionQuality =
                profile.TextureCompressionQuality;
        }

        internal static void ApplyProfileToDefaults(
            AudioImporter importer,
            OptimizationModels.OptimizationProfile profile)
        {
            if (importer == null)
            {
                throw new ArgumentNullException(nameof(importer));
            }

            if (profile == null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            if (!profile.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(profile));
            }

            AudioImporterSampleSettings settings =
                importer.defaultSampleSettings;
            settings.loadType = profile.AudioLoadType;
            settings.compressionFormat = profile.AudioCompressionFormat;
            settings.quality = profile.AudioQuality;
            settings.sampleRateSetting = profile.AudioSampleRateSetting;
            if (settings.sampleRateSetting ==
                AudioSampleRateSetting.OverrideSampleRate)
            {
                settings.sampleRateOverride =
                    (uint)Math.Max(1, profile.AudioSampleRateOverride);
            }

            importer.defaultSampleSettings = settings;
        }

        private static bool TryReadTextureProperty(
            TextureImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;
            TextureImporterPlatformSettings platformSettings = null;
            if (scope ==
                OptimizationModels.ImporterSettingScope.PlatformOverride)
            {
                platformSettings = importer.GetPlatformTextureSettings(
                    platform.importerPlatformName);
                if (platformSettings == null || !platformSettings.overridden)
                {
                    error = "The captured texture platform override no " +
                            "longer exists.";
                    return false;
                }
            }

            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureReadable:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromBoolean(importer.isReadable);
                    return true;
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger(platformSettings == null
                            ? importer.maxTextureSize
                            : platformSettings.maxTextureSize);
                    return true;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)(platformSettings == null
                            ? importer.textureCompression
                            : platformSettings.textureCompression));
                    return true;
                case OptimizationModels.ImporterProperty
                    .TextureCompressionQuality:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger(platformSettings == null
                            ? importer.compressionQuality
                            : platformSettings.compressionQuality);
                    return true;
                case OptimizationModels.ImporterProperty.TextureFormat:
                    if (platformSettings == null)
                    {
                        error = "Texture format has no shared default " +
                                "importer setting.";
                        return false;
                    }

                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)platformSettings.format);
                    return true;
                default:
                    error = $"Property {property} does not belong to a " +
                            "texture importer.";
                    return false;
            }
        }

        private static bool TryReadAudioProperty(
            AudioImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out OptimizationModels.OptimizationPropertyValue value,
            out string error)
        {
            value = null;
            error = string.Empty;
            AudioImporterSampleSettings settings;
            if (scope ==
                OptimizationModels.ImporterSettingScope.PlatformOverride)
            {
                BuildTargetGroup group =
                    (BuildTargetGroup)platform.buildTargetGroup;
                if (!importer.ContainsSampleSettingsOverride(group))
                {
                    error = "The captured audio platform override no longer " +
                            "exists.";
                    return false;
                }

                settings = importer.GetOverrideSampleSettings(group);
            }
            else
            {
                settings = importer.defaultSampleSettings;
            }

            switch (property)
            {
                case OptimizationModels.ImporterProperty.AudioLoadType:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.loadType);
                    return true;
                case OptimizationModels.ImporterProperty
                    .AudioCompressionFormat:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.compressionFormat);
                    return true;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromFloat(settings.quality);
                    return true;
                case OptimizationModels.ImporterProperty
                    .AudioSampleRateSetting:
                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.sampleRateSetting);
                    return true;
                case OptimizationModels.ImporterProperty
                    .AudioSampleRateOverride:
                    if (settings.sampleRateOverride > int.MaxValue)
                    {
                        error = "Audio sample-rate override exceeds the " +
                                "supported transaction range.";
                        return false;
                    }

                    value = OptimizationModels.OptimizationPropertyValue
                        .FromInteger((int)settings.sampleRateOverride);
                    return true;
                default:
                    error = $"Property {property} does not belong to an " +
                            "audio importer.";
                    return false;
            }
        }

        private static bool TryWriteProperty(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            ValueState value,
            out string error)
        {
            error = string.Empty;
            if (!TryValidateWriteProperty(
                    importer,
                    property,
                    scope,
                    platform,
                    value,
                    out error))
            {
                return false;
            }

            try
            {
                if (importer is TextureImporter textureImporter)
                {
                    if (scope ==
                        OptimizationModels.ImporterSettingScope.Default)
                    {
                        switch (property)
                        {
                            case OptimizationModels.ImporterProperty
                                .TextureReadable:
                                textureImporter.isReadable =
                                    value.booleanValue;
                                return true;
                            case OptimizationModels.ImporterProperty
                                .TextureMaxSize:
                                textureImporter.maxTextureSize =
                                    value.integerValue;
                                return true;
                            case OptimizationModels.ImporterProperty
                                .TextureCompression:
                                textureImporter.textureCompression =
                                    (TextureImporterCompression)
                                    value.integerValue;
                                return true;
                            case OptimizationModels.ImporterProperty
                                .TextureCompressionQuality:
                                textureImporter.compressionQuality =
                                    value.integerValue;
                                return true;
                        }
                    }

                    TextureImporterPlatformSettings settings =
                        textureImporter.GetPlatformTextureSettings(
                            platform.importerPlatformName);
                    if (settings == null || !settings.overridden)
                    {
                        error = "The captured texture platform override no " +
                                "longer exists.";
                        return false;
                    }

                    switch (property)
                    {
                        case OptimizationModels.ImporterProperty
                            .TextureMaxSize:
                            settings.maxTextureSize = value.integerValue;
                            break;
                        case OptimizationModels.ImporterProperty
                            .TextureCompression:
                            settings.textureCompression =
                                (TextureImporterCompression)
                                value.integerValue;
                            break;
                        case OptimizationModels.ImporterProperty
                            .TextureCompressionQuality:
                            settings.compressionQuality = value.integerValue;
                            break;
                        case OptimizationModels.ImporterProperty
                            .TextureFormat:
                            settings.format = (TextureImporterFormat)
                                value.integerValue;
                            break;
                        default:
                            error = $"Property {property} has no texture " +
                                    "platform override.";
                            return false;
                    }

                    textureImporter.SetPlatformTextureSettings(settings);
                    return true;
                }

                if (importer is AudioImporter audioImporter)
                {
                    AudioImporterSampleSettings settings;
                    BuildTargetGroup group =
                        (BuildTargetGroup)platform.buildTargetGroup;
                    bool isOverride = scope ==
                        OptimizationModels.ImporterSettingScope
                            .PlatformOverride;
                    if (isOverride)
                    {
                        if (!audioImporter.ContainsSampleSettingsOverride(
                                group))
                        {
                            error = "The captured audio platform override no " +
                                    "longer exists.";
                            return false;
                        }

                        settings = audioImporter.GetOverrideSampleSettings(
                            group);
                    }
                    else
                    {
                        settings = audioImporter.defaultSampleSettings;
                    }

                    switch (property)
                    {
                        case OptimizationModels.ImporterProperty.AudioLoadType:
                            settings.loadType = (AudioClipLoadType)
                                value.integerValue;
                            break;
                        case OptimizationModels.ImporterProperty
                            .AudioCompressionFormat:
                            settings.compressionFormat =
                                (AudioCompressionFormat)value.integerValue;
                            break;
                        case OptimizationModels.ImporterProperty.AudioQuality:
                            settings.quality = value.floatValue;
                            break;
                        case OptimizationModels.ImporterProperty
                            .AudioSampleRateSetting:
                            settings.sampleRateSetting =
                                (AudioSampleRateSetting)value.integerValue;
                            break;
                        case OptimizationModels.ImporterProperty
                            .AudioSampleRateOverride:
                            settings.sampleRateOverride =
                                (uint)value.integerValue;
                            break;
                        default:
                            error = $"Property {property} does not belong to " +
                                    "an audio importer.";
                            return false;
                    }

                    if (!TryValidateAudioSampleRateCombination(
                            settings.sampleRateSetting,
                            settings.sampleRateOverride,
                            out error))
                    {
                        return false;
                    }

                    if (isOverride)
                    {
                        if (!audioImporter.SetOverrideSampleSettings(
                                group,
                                settings))
                        {
                            error = "Unity rejected the audio platform " +
                                    "override settings.";
                            return false;
                        }
                    }
                    else
                    {
                        audioImporter.defaultSampleSettings = settings;
                    }

                    return true;
                }

                error = "Unsupported importer type.";
                return false;
            }
            catch (Exception exception)
            {
                error = $"Could not write importer property {property}: " +
                        exception.Message;
                return false;
            }
        }

        private static bool TryValidatePropertyRequest(
            AssetImporter importer,
            OptimizationModels.ImporterProperty property,
            OptimizationModels.ImporterSettingScope scope,
            PlatformState platform,
            out string error)
        {
            error = string.Empty;
            if (importer == null)
            {
                error = "Importer is missing.";
                return false;
            }

            if (!Enum.IsDefined(typeof(OptimizationModels.ImporterProperty),
                    property) ||
                property == OptimizationModels.ImporterProperty.None)
            {
                error = $"Unsupported importer property {property}.";
                return false;
            }

            if (!Enum.IsDefined(
                    typeof(OptimizationModels.ImporterSettingScope),
                    scope))
            {
                error = $"Unsupported importer setting scope {scope}.";
                return false;
            }

            if (property == OptimizationModels.ImporterProperty.TextureFormat &&
                scope != OptimizationModels.ImporterSettingScope.PlatformOverride)
            {
                error = "Texture format requires a target platform override.";
                return false;
            }

            if (scope ==
                OptimizationModels.ImporterSettingScope.PlatformOverride)
            {
                if (platform == null ||
                    platform.buildTargetGroup ==
                    (int)BuildTargetGroup.Unknown)
                {
                    error = "The captured platform group is invalid.";
                    return false;
                }

                if (importer is TextureImporter &&
                    string.IsNullOrEmpty(platform.importerPlatformName))
                {
                    error = "The captured texture platform name is empty.";
                    return false;
                }

                if (property ==
                    OptimizationModels.ImporterProperty.TextureReadable)
                {
                    error = "Texture readability has no platform override.";
                    return false;
                }
            }

            bool textureProperty = IsTextureProperty(property);
            if (textureProperty != (importer is TextureImporter))
            {
                error = $"Property {property} does not match importer type " +
                        $"{importer.GetType().Name}.";
                return false;
            }

            return true;
        }

        private static bool TryValidateValue(
            OptimizationModels.ImporterProperty property,
            ValueState value,
            out string error)
        {
            error = string.Empty;
            if (value == null || value.ToModel() == null)
            {
                error = $"Property {property} has no valid value.";
                return false;
            }

            OptimizationModels.PropertyValueKind expectedKind;
            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureReadable:
                    expectedKind =
                        OptimizationModels.PropertyValueKind.Boolean;
                    break;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    expectedKind = OptimizationModels.PropertyValueKind.Float;
                    break;
                default:
                    expectedKind =
                        OptimizationModels.PropertyValueKind.Integer;
                    break;
            }

            if (value.kind != (int)expectedKind)
            {
                error = $"Property {property} has the wrong value kind.";
                return false;
            }

            switch (property)
            {
                case OptimizationModels.ImporterProperty.TextureMaxSize:
                    if (value.integerValue <= 0 ||
                        !Mathf.IsPowerOfTwo(value.integerValue))
                    {
                        error = "Texture max size must be a positive power " +
                                "of two.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty.TextureCompression:
                    if (!Enum.IsDefined(
                            typeof(TextureImporterCompression),
                            value.integerValue))
                    {
                        error = "Texture compression value is invalid.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty
                    .TextureCompressionQuality:
                    if (value.integerValue < 0 || value.integerValue > 100)
                    {
                        error = "Texture compression quality must be 0 to 100.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty.TextureFormat:
                    if (!Enum.IsDefined(
                            typeof(TextureImporterFormat),
                            value.integerValue))
                    {
                        error = "Texture format value is invalid.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty.AudioLoadType:
                    if (!Enum.IsDefined(
                            typeof(AudioClipLoadType),
                            value.integerValue))
                    {
                        error = "Audio load type value is invalid.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty
                    .AudioCompressionFormat:
                    if (!Enum.IsDefined(
                            typeof(AudioCompressionFormat),
                            value.integerValue))
                    {
                        error = "Audio compression format value is invalid.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty
                    .AudioSampleRateSetting:
                    if (!Enum.IsDefined(
                            typeof(AudioSampleRateSetting),
                            value.integerValue))
                    {
                        error = "Audio sample-rate setting is invalid.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty
                    .AudioSampleRateOverride:
                    if (value.integerValue < 0)
                    {
                        error = "Audio sample-rate override cannot be " +
                                "negative.";
                        return false;
                    }

                    break;
                case OptimizationModels.ImporterProperty.AudioQuality:
                    if (float.IsNaN(value.floatValue) ||
                        float.IsInfinity(value.floatValue) ||
                        value.floatValue < 0f || value.floatValue > 1f)
                    {
                        error = "Audio quality must be between zero and one.";
                        return false;
                    }

                    break;
            }

            return true;
        }

        private static bool TryValidateAudioSampleRateCombination(
            AudioSampleRateSetting setting,
            uint sampleRateOverride,
            out string error)
        {
            error = string.Empty;
            if (setting == AudioSampleRateSetting.OverrideSampleRate &&
                sampleRateOverride == 0u)
            {
                error = "Audio sample-rate override must be positive when " +
                        "Override Sample Rate is selected.";
                return false;
            }

            return true;
        }

        private static bool TryValidateRestorePoint(
            RestorePointState restorePoint,
            out string error)
        {
            error = string.Empty;
            if (restorePoint == null)
            {
                error = "Restore point JSON is empty.";
                return false;
            }

            if (restorePoint.schemaVersion != RestorePointSchemaVersion)
            {
                error = $"Restore point schema " +
                        $"{restorePoint.schemaVersion} is unsupported.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(restorePoint.transactionId) ||
                string.IsNullOrWhiteSpace(restorePoint.createdAtUtc) ||
                string.IsNullOrWhiteSpace(restorePoint.configGuid) ||
                string.IsNullOrWhiteSpace(
                    restorePoint.configFingerprint) ||
                restorePoint.platform == null ||
                !Enum.IsDefined(
                    typeof(BuildTarget),
                    restorePoint.platform.buildTarget) ||
                !Enum.IsDefined(
                    typeof(BuildTargetGroup),
                    restorePoint.platform.buildTargetGroup) ||
                restorePoint.platform.buildTargetGroup ==
                    (int)BuildTargetGroup.Unknown ||
                string.IsNullOrWhiteSpace(
                    restorePoint.platform.importerPlatformName) ||
                restorePoint.assets == null ||
                restorePoint.assets.Count == 0)
            {
                error = "Restore point header is incomplete.";
                return false;
            }

            BuildTarget restoreTarget =
                (BuildTarget)restorePoint.platform.buildTarget;
            BuildTargetGroup expectedGroup =
                BuildPipeline.GetBuildTargetGroup(restoreTarget);
            string expectedImporterPlatformName =
                OptimizationPlatformResolver.GetImporterPlatformName(
                    expectedGroup);
            if (expectedGroup !=
                    (BuildTargetGroup)restorePoint.platform.buildTargetGroup ||
                string.IsNullOrEmpty(expectedImporterPlatformName) ||
                !string.Equals(
                    expectedImporterPlatformName,
                    restorePoint.platform.importerPlatformName,
                    StringComparison.Ordinal))
            {
                error = "Restore point platform tuple is inconsistent.";
                return false;
            }

            if (restorePoint.isCommitted &&
                string.IsNullOrWhiteSpace(restorePoint.committedAtUtc))
            {
                error = "A committed restore point has no commit time.";
                return false;
            }

            if (restorePoint.isRestored &&
                string.IsNullOrWhiteSpace(restorePoint.restoredAtUtc))
            {
                error = "A restored restore point has no restore time.";
                return false;
            }

            var guids = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            for (int assetIndex = 0;
                 assetIndex < restorePoint.assets.Count;
                 assetIndex++)
            {
                AssetState asset = restorePoint.assets[assetIndex];
                if (asset == null ||
                    string.IsNullOrWhiteSpace(asset.assetGuid) ||
                    string.IsNullOrWhiteSpace(asset.assetPath) ||
                    string.IsNullOrWhiteSpace(asset.preApplyFingerprint) ||
                    (restorePoint.isCommitted &&
                     string.IsNullOrWhiteSpace(
                         asset.postApplyFingerprint)) ||
                    !guids.Add(asset.assetGuid) ||
                    (asset.AssetKind !=
                         OptimizationModels.AssetKind.Texture &&
                     asset.AssetKind !=
                         OptimizationModels.AssetKind.Audio) ||
                    asset.properties == null ||
                    asset.properties.Count == 0)
                {
                    error = "Restore point contains an invalid asset entry.";
                    return false;
                }

                var propertyKeys = new HashSet<string>(
                    StringComparer.Ordinal);
                for (int propertyIndex = 0;
                     propertyIndex < asset.properties.Count;
                     propertyIndex++)
                {
                    PropertyState property =
                        asset.properties[propertyIndex];
                    string key = property == null
                        ? string.Empty
                        : property.property + "|" + property.scope;
                    if (property == null || !propertyKeys.Add(key) ||
                        !Enum.IsDefined(
                            typeof(OptimizationModels.ImporterProperty),
                            property.property) ||
                        property.Property ==
                        OptimizationModels.ImporterProperty.None ||
                        !Enum.IsDefined(
                            typeof(OptimizationModels.ImporterSettingScope),
                            property.scope) ||
                        !TryValidateValue(
                            property.Property,
                            property.beforeValue,
                            out error) ||
                        !TryValidateValue(
                            property.Property,
                            property.afterValue,
                            out error))
                    {
                        if (string.IsNullOrEmpty(error))
                        {
                            error = "Restore point contains an invalid " +
                                    "property entry.";
                        }

                        return false;
                    }

                    bool textureProperty = IsTextureProperty(
                        property.Property);
                    bool textureAsset = asset.AssetKind ==
                        OptimizationModels.AssetKind.Texture;
                    if (textureProperty != textureAsset ||
                        (property.Property ==
                            OptimizationModels.ImporterProperty
                                .TextureReadable &&
                         property.Scope !=
                            OptimizationModels.ImporterSettingScope.Default))
                    {
                        error = "Restore point property does not match its " +
                                "asset or scope.";
                        return false;
                    }

                    if (property.Scope ==
                            OptimizationModels.ImporterSettingScope
                                .PlatformOverride &&
                        restorePoint.platform.buildTargetGroup ==
                            (int)BuildTargetGroup.Unknown)
                    {
                        error = "Restore point has an invalid platform " +
                                "override target.";
                        return false;
                    }

                    if (textureProperty && property.Scope ==
                            OptimizationModels.ImporterSettingScope
                                .PlatformOverride &&
                        string.IsNullOrEmpty(
                            restorePoint.platform.importerPlatformName))
                    {
                        error = "Restore point has no texture platform name.";
                        return false;
                    }
                }
            }

            return true;
        }

        private static bool ImporterMatchesKind(
            AssetImporter importer,
            OptimizationModels.AssetKind assetKind)
        {
            switch (assetKind)
            {
                case OptimizationModels.AssetKind.Texture:
                    return importer is TextureImporter;
                case OptimizationModels.AssetKind.Audio:
                    return importer is AudioImporter;
                default:
                    return false;
            }
        }

        private static bool IsTextureProperty(
            OptimizationModels.ImporterProperty property)
        {
            return property ==
                       OptimizationModels.ImporterProperty.TextureReadable ||
                   property ==
                       OptimizationModels.ImporterProperty.TextureMaxSize ||
                   property == OptimizationModels.ImporterProperty
                       .TextureCompression ||
                   property == OptimizationModels.ImporterProperty
                       .TextureCompressionQuality ||
                   property == OptimizationModels.ImporterProperty
                       .TextureFormat;
        }
    }
}
