using System;
using System.Linq;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static class UnityAutomationImportPlan
    {
        public const ImportAssetOptions RefreshOptions =
            ImportAssetOptions.ForceUpdate;
        public const ImportAssetOptions SourceImportOptions =
            ImportAssetOptions.ForceUpdate;

        public static string[] GetSourcePaths(
            UnityAutomationProtocol.Request request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            return request.SourceEntries
                .Where(entry =>
                    entry.Exists &&
                    IsImportableAssetPath(entry.Path))
                .Select(entry => entry.Path)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }

        private static bool IsImportableAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path) ||
                path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (path.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return true;
            }

            const string packagesPrefix = "Packages/";
            return path.StartsWith(packagesPrefix, StringComparison.Ordinal) &&
                   path.IndexOf('/', packagesPrefix.Length) >= 0;
        }
    }
}
