using System;
using Game.Persistent;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;

namespace Game.Editor
{
    public sealed class PlayerAccountConfigurationValidator : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public static string Validate(UnityPlayerAuthenticationConfig config, string sdkClientId, string projectId)
        {
            if (config == null)
            {
                return "Account configuration is missing.";
            }
            if (!Guid.TryParse(projectId, out _))
            {
                return "Link this Unity project in Project Settings > Services.";
            }
            if (string.IsNullOrWhiteSpace(config.EnvironmentName) || config.EnvironmentName.Length > 64 ||
                config.EnvironmentName != config.EnvironmentName.Trim())
            {
                return "Choose an existing environment name from Unity Dashboard > Environments.";
            }
            if (string.IsNullOrWhiteSpace(sdkClientId))
            {
                return "Configure Unity Player Accounts in Services > Authentication, then Refresh providers (Client ID).";
            }
            return string.Empty;
        }

        public void OnPreprocessBuild(BuildReport report) => ValidateAssets(true);

        private static void ValidateAssets(bool isBuild)
        {
            string[] selections = AssetDatabase.FindAssets("t:PlayerCloudConfig", GameShellPaths.GameFolders);
            foreach (string guid in selections)
            {
                PlayerCloudConfig selection =
                    AssetDatabase.LoadAssetAtPath<PlayerCloudConfig>(AssetDatabase.GUIDToAssetPath(guid));
                try
                {
                    selection.Validate();
                    if (selection.SelectedCloud is UnityPlayerProgressCloudConfig unity &&
                        !string.IsNullOrWhiteSpace(UnityPlayerAccountsLoginProvider.GetConfiguredClientId()))
                    {
                        string error = Validate(unity.Authentication,
                            UnityPlayerAccountsLoginProvider.GetConfiguredClientId(), Application.cloudProjectId);
                        if (!string.IsNullOrEmpty(error))
                        {
                            throw new InvalidOperationException(error);
                        }
                    }
                }
                catch (Exception error)
                {
                    throw new BuildFailedException($"Cloud selection '{selection.name}': {error.Message}");
                }
            }
        }
    }
}
