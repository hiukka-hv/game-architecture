using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceTaskDraftSettings
    {
        private static string Prefix => "UnityAIWorkspace." + WorkspaceProjectIdentity.ProjectId +
            ".TaskDraft." + WorkspaceAgentSettings.ProviderId + ".";
        internal static string Model
        {
            get => EditorPrefs.GetString(Prefix + "Model", "");
            set => EditorPrefs.SetString(Prefix + "Model", value ?? "");
        }
        internal static string Effort
        {
            get => EditorPrefs.GetString(Prefix + "Effort", "");
            set => EditorPrefs.SetString(Prefix + "Effort", value ?? "");
        }
        internal static bool CustomModel
        {
            get => EditorPrefs.GetBool(Prefix + "CustomModel", false);
            set => EditorPrefs.SetBool(Prefix + "CustomModel", value);
        }
        internal static bool CustomEffort
        {
            get => EditorPrefs.GetBool(Prefix + "CustomEffort", false);
            set => EditorPrefs.SetBool(Prefix + "CustomEffort", value);
        }

        internal static string PreferredModuleId
        {
            get => EditorPrefs.GetString(Prefix + "PreferredModuleId", "");
            set => EditorPrefs.SetString(Prefix + "PreferredModuleId", value ?? "");
        }
        internal static string Workflow
        {
            get => EditorPrefs.GetString(Prefix + "Workflow", "auto");
            set => EditorPrefs.SetString(Prefix + "Workflow", value ?? "auto");
        }
        internal static string EffectiveModel => CustomModel ? Model :
            WorkspaceAgentSettings.DefaultModel;
        internal static string EffectiveEffort => CustomEffort ? Effort :
            WorkspaceAgentSettings.DefaultEffort;

    }
}
