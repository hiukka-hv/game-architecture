using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Product content is loaded through Addressables, never through <c>Resources</c>: everything under a
    /// <c>Resources</c> folder ships in every build and is indexed at startup, whether or not it is used. The only
    /// exception is the feature set catalog, which the shell must read synchronously before Addressables starts.
    /// </summary>
    public sealed class ContentLoadingRulesTests
    {
        private const string GameRoot = "Assets/Game";
        private const string AllowedFolder = "GameFeatures";
        private const string AllowedLoader = "Runtime/Bootstrap/FeatureSets/GameFeatureContent.cs";

        [Test]
        public void ResourcesFolders_UnderGame_HoldOnlyFeatureSets()
        {
            string root = Path.Combine(ProjectRoot(), GameRoot);
            var offenders = new List<string>();
            foreach (string folder in Directory.EnumerateDirectories(root, "Resources", SearchOption.AllDirectories))
            {
                foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                             .Where(path => !path.EndsWith(".meta", StringComparison.Ordinal)))
                {
                    string relative = Path.GetRelativePath(folder, file).Replace('\\', '/');
                    if (!relative.StartsWith(AllowedFolder + "/", StringComparison.Ordinal))
                    {
                        offenders.Add(Path.GetRelativePath(ProjectRoot(), file).Replace('\\', '/'));
                    }
                }
            }

            Assert.That(offenders, Is.Empty,
                "Move this content out of Resources and load it through Addressables (see Documentation/Templates.md).");
        }

        [Test]
        public void GameRuntimeCode_DoesNotCallResourcesLoad()
        {
            string root = Path.Combine(ProjectRoot(), GameRoot);
            var offenders = new List<string>();
            foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string normalized = file.Replace('\\', '/');
                if (normalized.Contains("/Tests/") || normalized.Contains("/Editor/") ||
                    normalized.EndsWith(AllowedLoader, StringComparison.Ordinal))
                {
                    continue;
                }

                if (File.ReadAllText(file).Contains("Resources.Load"))
                {
                    offenders.Add(Path.GetRelativePath(ProjectRoot(), file).Replace('\\', '/'));
                }
            }

            Assert.That(offenders, Is.Empty,
                "Load content through IResourceService or IUnityResourceService instead of Resources.Load.");
        }

        private static string ProjectRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
    }
}
