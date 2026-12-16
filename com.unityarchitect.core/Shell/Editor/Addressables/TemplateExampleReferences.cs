using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace Game.Editor
{
    /// <summary>
    /// Finds what a game's feature sets use from a template's examples installed as a package or imported as samples. Examples are not
    /// registered in a game's Addressables (<see cref="AddressablesManifest.Examples"/>), so a game copies the
    /// examples it wants into its own folder instead of pointing at the package's copy. Editor only.
    /// </summary>
    internal static class TemplateExampleReferences
    {
        internal const string ExamplesFolder = "/Examples/";
        internal const string SamplesFolder = "Assets/Samples/";

        /// <summary>"feature set → example asset" for every packaged example a project's feature set depends on.</summary>
        internal static IReadOnlyList<string> Find()
        {
            return GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Where(path => path.StartsWith("Assets/", StringComparison.Ordinal) &&
                    !path.StartsWith(SamplesFolder, StringComparison.Ordinal))
                .SelectMany(path => AssetDatabase.GetDependencies(path, true)
                    .Where(IsPackagedExample)
                    .Select(dependency => $"{path} uses {dependency}"))
                .ToList();
        }

        /// <summary>
        /// An example in a template package, or one imported from the package's samples into
        /// <c>Assets/Samples/&lt;Package&gt;/&lt;Version&gt;/&lt;Sample&gt;</c>: neither is registered in a game's Addressables.
        /// </summary>
        internal static bool IsPackagedExample(string path)
        {
            return path.StartsWith("Packages/", StringComparison.Ordinal) &&
                path.IndexOf(ExamplesFolder, StringComparison.Ordinal) >= 0 ||
                path.StartsWith(SamplesFolder, StringComparison.Ordinal);
        }
    }
}
