using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Game.Editor
{
    /// <summary>
    /// Finds what a game's feature sets use from a template's examples installed as a package. Examples are not
    /// registered in a game's Addressables (<see cref="AddressablesManifest.Examples"/>), so a game copies the
    /// examples it wants into its own folder instead of pointing at the package's copy. Editor only.
    /// </summary>
    internal static class TemplateExampleReferences
    {
        internal const string ExamplesFolder = "/Examples/";

        /// <summary>"feature set → example asset" for every packaged example a project's feature set depends on.</summary>
        internal static IReadOnlyList<string> Find()
        {
            return GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal))
                .SelectMany(path => AssetDatabase.GetDependencies(path, true)
                    .Where(IsPackagedExample)
                    .Select(dependency => $"{path} uses {dependency}"))
                .ToList();
        }

        internal static bool IsPackagedExample(string path)
        {
            return path.StartsWith("Packages/", StringComparison.Ordinal) &&
                path.IndexOf(ExamplesFolder, StringComparison.Ordinal) >= 0;
        }
    }
}
