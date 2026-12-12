using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Scene;

namespace Game.Editor
{
    [Serializable]
    internal sealed class ArchitectureAssetReference
    {
        [SerializeField]
        private string name;

        [SerializeField]
        private string type;

        [SerializeField]
        private string assetPath;

        [SerializeField]
        private string guid;

        public string AssetPath => assetPath;

        public ArchitectureAssetReference(UnityEngine.Object asset)
        {
            if (asset == null)
            {
                return;
            }

            name = asset.name;
            type = asset.GetType().FullName;
            assetPath = AssetDatabase.GetAssetPath(asset);
            guid = string.IsNullOrEmpty(assetPath)
                ? string.Empty
                : AssetDatabase.AssetPathToGUID(assetPath);
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            builder.Append(name);
            builder.Append('|');
            builder.Append(type);
            builder.Append('|');
            builder.Append(assetPath);
            builder.Append('|');
            builder.Append(guid);
        }
    }

    [Serializable]
    internal sealed class ArchitectureSceneInfo
    {
        [SerializeField]
        private int index;

        [SerializeField]
        private string id;

        [SerializeField]
        private string address;

        [SerializeField]
        private bool persistent;

        [SerializeField]
        private ArchitectureAssetReference config;

        [SerializeField]
        private bool addressableResolved;

        [SerializeField]
        private ArchitectureAssetReference sceneAsset;

        [SerializeField]
        private string addressableGroup;

        [SerializeField]
        private string resolutionError;

        [SerializeField]
        private string detectedServiceScope;

        [SerializeField]
        private string[] sceneInstallerTypes;

        [SerializeField]
        private string[] referencedScriptTypes;

        [SerializeField]
        private string compositionEvidence;

        public ArchitectureSceneInfo(
            int index,
            GameScene scene,
            bool addressableResolved,
            SceneAsset resolvedScene,
            string addressableGroup,
            string resolutionError,
            string detectedServiceScope,
            string[] sceneInstallerTypes,
            string[] referencedScriptTypes)
        {
            this.index = index;
            id = scene == null ? string.Empty : scene.Id;
            address = scene == null ? string.Empty : scene.Address;
            persistent = scene != null && scene.Persistent;
            config = new ArchitectureAssetReference(scene);
            this.addressableResolved = addressableResolved;
            sceneAsset = new ArchitectureAssetReference(resolvedScene);
            this.addressableGroup = addressableGroup ?? string.Empty;
            this.resolutionError = resolutionError ?? string.Empty;
            this.detectedServiceScope =
                detectedServiceScope ?? "Unknown";
            this.sceneInstallerTypes =
                sceneInstallerTypes ?? Array.Empty<string>();
            this.referencedScriptTypes =
                referencedScriptTypes ?? Array.Empty<string>();
            compositionEvidence =
                "AssetDatabase.GetDependencies; no scene was opened.";
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            builder.Append(index);
            builder.Append('|');
            builder.Append(id);
            builder.Append('|');
            builder.Append(address);
            builder.Append('|');
            builder.Append(persistent);
            builder.Append('|');
            config.AppendFingerprint(builder);
            builder.Append('|');
            builder.Append(addressableResolved);
            builder.Append('|');
            sceneAsset.AppendFingerprint(builder);
            builder.Append('|');
            builder.Append(addressableGroup);
            builder.Append('|');
            builder.Append(resolutionError);
            builder.Append('|');
            builder.Append(detectedServiceScope);

            AppendValues(builder, sceneInstallerTypes);
            AppendValues(builder, referencedScriptTypes);
            builder.Append('|');
            builder.Append(compositionEvidence);
            builder.AppendLine();
        }

        private static void AppendValues(
            System.Text.StringBuilder builder,
            IReadOnlyList<string> values)
        {
            for (int index = 0; index < values.Count; index++)
            {
                builder.Append('|');
                builder.Append(values[index]);
            }
        }
    }

    [Serializable]
    internal sealed class ArchitectureSceneCatalogInfo
    {
        [SerializeField]
        private ArchitectureAssetReference catalog;

        [SerializeField]
        private ArchitectureSceneInfo[] scenes;

        public ArchitectureSceneCatalogInfo(
            SceneCatalog source,
            ArchitectureSceneInfo[] scenes)
        {
            catalog = new ArchitectureAssetReference(source);
            this.scenes = scenes ?? Array.Empty<ArchitectureSceneInfo>();
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            catalog.AppendFingerprint(builder);
            builder.AppendLine();

            for (int index = 0; index < scenes.Length; index++)
            {
                scenes[index].AppendFingerprint(builder);
            }
        }
    }

    [Serializable]
    internal sealed class ArchitectureSerializedParameter
    {
        [SerializeField]
        private string path;

        [SerializeField]
        private string kind;

        [SerializeField]
        private string value;

        [SerializeField]
        private ArchitectureAssetReference assetReference;

        public ArchitectureSerializedParameter(
            string path,
            string kind,
            string value,
            UnityEngine.Object referencedAsset = null)
        {
            this.path = path;
            this.kind = kind;
            this.value = value;
            assetReference = referencedAsset == null
                ? null
                : new ArchitectureAssetReference(referencedAsset);
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            builder.Append('|');
            builder.Append(path);
            builder.Append('=');
            builder.Append(kind);
            builder.Append(':');
            builder.Append(value);

            if (assetReference != null)
            {
                builder.Append(':');
                assetReference.AppendFingerprint(builder);
            }
        }
    }

    [Serializable]
    internal sealed class ArchitectureGameFlowStepInfo
    {
        [SerializeField]
        private int index;

        [SerializeField]
        private ArchitectureAssetReference asset;

        [SerializeField]
        private string failureMode;

        [SerializeField]
        private int maxRetryCount;

        [SerializeField]
        private float retryDelaySeconds;

        [SerializeField]
        private float timeoutSeconds;

        [SerializeField]
        private float progressWeight;

        [SerializeField]
        private string[] referencedSceneIds;

        [SerializeField]
        private ArchitectureSerializedParameter[] parameters;

        public float ProgressWeight => progressWeight;

        public ArchitectureGameFlowStepInfo(
            int index,
            GameFlowStep step,
            string failureMode,
            int maxRetryCount,
            float retryDelaySeconds,
            float timeoutSeconds,
            float progressWeight,
            string[] referencedSceneIds,
            ArchitectureSerializedParameter[] parameters)
        {
            this.index = index;
            asset = new ArchitectureAssetReference(step);
            this.failureMode = failureMode;
            this.maxRetryCount = maxRetryCount;
            this.retryDelaySeconds = retryDelaySeconds;
            this.timeoutSeconds = timeoutSeconds;
            this.progressWeight = progressWeight;
            this.referencedSceneIds =
                referencedSceneIds ?? Array.Empty<string>();
            this.parameters =
                parameters ?? Array.Empty<ArchitectureSerializedParameter>();
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            builder.Append(index);
            builder.Append('|');
            asset.AppendFingerprint(builder);
            builder.Append('|');
            builder.Append(failureMode);
            builder.Append('|');
            builder.Append(maxRetryCount);
            builder.Append('|');
            builder.Append(retryDelaySeconds);
            builder.Append('|');
            builder.Append(timeoutSeconds);
            builder.Append('|');
            builder.Append(progressWeight);

            for (int sceneIndex = 0;
                 sceneIndex < referencedSceneIds.Length;
                 sceneIndex++)
            {
                builder.Append('|');
                builder.Append(referencedSceneIds[sceneIndex]);
            }

            for (int parameterIndex = 0;
                 parameterIndex < parameters.Length;
                 parameterIndex++)
            {
                parameters[parameterIndex].AppendFingerprint(builder);
            }

            builder.AppendLine();
        }
    }

    [Serializable]
    internal sealed class ArchitectureGameFlowPhaseInfo
    {
        [SerializeField]
        private int index;

        [SerializeField]
        private string name;

        [SerializeField]
        private string executionMode;

        [SerializeField]
        private ArchitectureAssetReference condition;

        [SerializeField]
        private ArchitectureAssetReference executionScope;

        [SerializeField]
        private float totalProgressWeight;

        [SerializeField]
        private ArchitectureGameFlowStepInfo[] steps;

        public float TotalProgressWeight => totalProgressWeight;

        public ArchitectureGameFlowPhaseInfo(
            int index,
            GameFlowPhase phase,
            ArchitectureGameFlowStepInfo[] steps)
        {
            this.index = index;
            name = phase.Name;
            executionMode = phase.ExecutionMode.ToString();
            condition = phase.Condition == null
                ? null
                : new ArchitectureAssetReference(phase.Condition);
            executionScope = phase.Scope == null
                ? null
                : new ArchitectureAssetReference(phase.Scope);
            this.steps =
                steps ?? Array.Empty<ArchitectureGameFlowStepInfo>();

            for (int stepIndex = 0;
                 stepIndex < this.steps.Length;
                 stepIndex++)
            {
                totalProgressWeight +=
                    this.steps[stepIndex].ProgressWeight;
            }
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            builder.Append(index);
            builder.Append('|');
            builder.Append(name);
            builder.Append('|');
            builder.Append(executionMode);
            builder.Append('|');
            condition?.AppendFingerprint(builder);
            builder.Append('|');
            executionScope?.AppendFingerprint(builder);
            builder.Append('|');
            builder.Append(totalProgressWeight);
            builder.AppendLine();

            for (int stepIndex = 0; stepIndex < steps.Length; stepIndex++)
            {
                steps[stepIndex].AppendFingerprint(builder);
            }
        }
    }

    [Serializable]
    internal sealed class ArchitectureGameFlowPipelineInfo
    {
        [SerializeField]
        private ArchitectureAssetReference pipeline;

        [SerializeField]
        private float totalProgressWeight;

        [SerializeField]
        private ArchitectureGameFlowPhaseInfo[] phases;

        public ArchitectureGameFlowPipelineInfo(
            GameFlowPipelineConfig source,
            ArchitectureGameFlowPhaseInfo[] phases)
        {
            pipeline = new ArchitectureAssetReference(source);
            this.phases =
                phases ?? Array.Empty<ArchitectureGameFlowPhaseInfo>();

            for (int index = 0; index < this.phases.Length; index++)
            {
                totalProgressWeight +=
                    this.phases[index].TotalProgressWeight;
            }
        }

        public void AppendFingerprint(System.Text.StringBuilder builder)
        {
            pipeline.AppendFingerprint(builder);
            builder.Append('|');
            builder.Append(totalProgressWeight);
            builder.AppendLine();

            for (int index = 0; index < phases.Length; index++)
            {
                phases[index].AppendFingerprint(builder);
            }
        }
    }

}
