using System;

namespace UnityAIWorkspace.Core.Capabilities
{
    public enum WorkspaceToolRisk
    {
        ReadOnly = 0,
        WorkspaceData = 1,
        ProjectMutation = 2,
        RuntimeExecution = 3,
        ExternalSideEffect = 4
    }

    public static class WorkspaceCapabilityIds
    {
        public const string UnityEditorInspect = "unity.editor.inspect";
        public const string ProjectMemoryPropose = "workspace.memory.propose";
        public const string UnityAssetSearch = "unity.asset.search";
        public const string UnitySourceRead = "unity.source.read";
        public const string UnityAssetDependencies = "unity.asset.dependencies";
        public const string SkillReferenceRead = "workspace.skill.reference.read";
        public const string UnitySourceSearch = "unity.source.search";
        public const string UnitySerializedAssetRead = "unity.asset.serialized.read";
        public const string UnityBuildSettingsRead = "unity.build.settings.read";
        public const string UnityPrefabInspect = "unity.prefab.inspect";
        public const string ProjectTextChangePropose = "workspace.file.propose";
    }

    public sealed class WorkspaceToolCapability
    {
        public string ToolId { get; }
        public string CapabilityId { get; }
        public WorkspaceToolRisk Risk { get; }

        public WorkspaceToolCapability(string toolId, string capabilityId, WorkspaceToolRisk risk)
        {
            if (string.IsNullOrWhiteSpace(toolId))
                throw new ArgumentException("Tool ID is required.", nameof(toolId));
            if (string.IsNullOrWhiteSpace(capabilityId))
                throw new ArgumentException("Capability ID is required.", nameof(capabilityId));
            if (!Enum.IsDefined(typeof(WorkspaceToolRisk), risk))
                throw new ArgumentOutOfRangeException(nameof(risk));
            ToolId = toolId;
            CapabilityId = capabilityId;
            Risk = risk;
        }
    }
}
