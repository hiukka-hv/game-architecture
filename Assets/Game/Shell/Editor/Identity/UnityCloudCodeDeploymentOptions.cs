using System;
using System.IO;
using Game.Persistent;

namespace Game.Editor
{
    internal sealed class UnityCloudCodeDeploymentOptions
    {
        internal const string ProjectPath = "Tools/UnityArchitect.PlayerProgressQa/Module/PlayerProgressQa.csproj";
        internal const string EndpointName = "Lookup";
        internal const int DefaultTimeoutSeconds = 300;
        internal const int MaximumArchiveBytes = 10 * 1024 * 1024;
        internal const int MaximumProcessOutputCharacters = 1024 * 1024;

        internal UnityCloudCodeDeploymentOptions(string dotnetPath, string cliPath, string projectId,
            string environment, string module, string function, int timeoutSeconds)
        {
            UnityCloudCodeProgressLookupConfig.ValidateRoute(module, function);
            if (!Guid.TryParse(projectId, out Guid _) || string.IsNullOrWhiteSpace(environment) ||
                environment != environment.Trim() || environment.Length > 64 ||
                environment.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0 || timeoutSeconds <= 0 ||
                timeoutSeconds > 3600 || function != EndpointName)
            {
                throw new ArgumentException("Choose a linked project, valid environment, Lookup endpoint and timeout.");
            }
            DotnetPath = RequireExecutable(dotnetPath);
            CliPath = RequireExecutable(cliPath);
            ProjectId = projectId;
            Environment = environment;
            Module = module;
            Function = function;
            Timeout = TimeSpan.FromSeconds(timeoutSeconds);
        }

        internal string DotnetPath { get; }
        internal string CliPath { get; }
        internal string ProjectId { get; }
        internal string Environment { get; }
        internal string Module { get; }
        internal string Function { get; }
        internal TimeSpan Timeout { get; }

        private static string RequireExecutable(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || !File.Exists(path))
            {
                throw new ArgumentException("Choose an existing absolute executable path for .NET and UGS CLI.");
            }
            return Path.GetFullPath(path);
        }
    }
}
