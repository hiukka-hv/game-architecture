using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Bootstrap;
using UnityEditor.PackageManager.UI;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Game.Editor
{
    internal sealed class GameContentSample
    {
        public GameContentSample(string name, string folder, bool isExample)
        {
            Name = name;
            Folder = folder;
            IsExample = isExample;
        }

        public string Name { get; }

        public string Folder { get; }

        public bool IsExample { get; }
    }

    internal static class GameContentSamples
    {
        private const string PackagePrefix = "com.unityarchitect.";

        internal static bool IsBasePackage(string packageName) =>
            packageName != null && packageName.StartsWith(PackagePrefix, StringComparison.Ordinal);

        internal static List<Sample> FindImportable()
        {
            return PackageInfo.GetAllRegisteredPackages().Where(package => IsBasePackage(package.name))
                .OrderBy(package => package.name, StringComparer.Ordinal)
                .SelectMany(package => Sample.FindByPackage(package.name, package.version))
                .ToList();
        }

        internal static List<GameContentSample> Find()
        {
            return FindImportable().Select(sample =>
                new GameContentSample(sample.displayName, sample.resolvedPath, IsExample(sample.resolvedPath))).ToList();
        }

        internal static string ExampleTitle(string example, int exampleCount) =>
            exampleCount == 1 ? "Sample Game" : $"Sample Game ({example})";

        internal static string TitleOf(GameContentSample sample, IReadOnlyList<GameContentSample> samples)
        {
            return sample.IsExample
                ? ExampleTitle(sample.Name, samples.Count(other => other.IsExample))
                : sample.Name;
        }

        internal static bool IsExample(string folder)
        {
            // The sample is not imported yet, so its feature set can only be read as text.
            string layer = $"layer: {(int)GameFeatureLayer.Example}";
            return Directory.Exists(folder) && Directory
                .EnumerateDirectories(folder, GameFeatureSet.Folder, SearchOption.AllDirectories)
                .SelectMany(features => Directory.EnumerateFiles(features, "*.asset"))
                .Any(file => File.ReadLines(file).Any(line => line.Trim() == layer));
        }
    }
}
