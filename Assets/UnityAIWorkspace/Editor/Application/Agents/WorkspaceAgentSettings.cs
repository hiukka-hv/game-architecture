using System;
using UnityEditor;

namespace UnityAIWorkspace.Editor
{
    internal static class WorkspaceAgentSettings
    {
        private static string Key => "UnityAIWorkspace." + WorkspaceProjectIdentity.ProjectId + ".Agent.";
        private static string Read(string name) => EditorPrefs.GetString(Key + name, "");
        private static void Write(string name, string value) => EditorPrefs.SetString(Key + name, value ?? "");
        public static string ProviderId
        {
            get
            {
                var saved = Read("ProviderId");
                return string.IsNullOrWhiteSpace(saved) ? "codex" : saved;
            }
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                    throw new ArgumentException("Provider ID is required.", nameof(value));
                Write("ProviderId", value);
            }
        }
        internal static string UiAgentChoice
        {
            get => ProviderId;
            set
            {
                if (!WorkspaceAgentProviderHost.Contains(value))
                    throw new ArgumentException("Agent is not registered: " + value);
                ProviderId = value;
            }
        }

        private static string ProviderSettingKey(string name) =>
            "Provider." + ProviderId + "." + name;
        public static string DefaultModel
        {
            get => Read(ProviderSettingKey("Model"));
            set => Write(ProviderSettingKey("Model"), value);
        }
        public static string DefaultEffort
        {
            get => Read(ProviderSettingKey("Effort"));
            set => Write(ProviderSettingKey("Effort"), value);
        }
    }
}
