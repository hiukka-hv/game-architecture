using System;
using System.Collections.Generic;
using System.Linq;
using Game.Bootstrap;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// The configs a project runs with, for Editor windows: a feature set's replacement (a game's over a
    /// template's) or the shell's own. A config in a read-only package is copied into the game before it is edited.
    /// </summary>
    internal static class GameConfigsInUse
    {
        /// <summary>The config of type <typeparamref name="T"/> the project runs with, or null when none.</summary>
        internal static T Find<T>() where T : ScriptableObject
        {
            return Resolve(LoadFeatureSets(), FindShellConfig<T>());
        }

        internal static T Resolve<T>(IReadOnlyList<GameFeatureSet> featureSets, T shellConfig)
            where T : ScriptableObject
        {
            return GameFeatureContent.Combine(featureSets).ConfigOverrides.Resolve(shellConfig);
        }

        /// <summary>True when Unity keeps the asset read-only: it is in a registry, Git or tarball package.</summary>
        internal static bool IsReadOnly(UnityEngine.Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            PackageSource? source = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path)?.source;
            return source.HasValue && source.Value != PackageSource.Embedded && source.Value != PackageSource.Local;
        }

        /// <summary>
        /// Copies <paramref name="source"/> into the game's Configs folder and adds the copy to the game's feature set,
        /// so the game runs with it and can edit it.
        /// </summary>
        internal static T CreateGameCopy<T>(T source) where T : ScriptableObject
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            string featureSetPath = FindGameFeatureSetPath(GameFeatureProjectBuildValidator.FindFeatureSetPaths(),
                path => AssetDatabase.LoadAssetAtPath<GameFeatureSet>(path)?.Layer);
            string copyPath = AssetDatabase.GenerateUniqueAssetPath(CopyPathFor(featureSetPath, source.name));
            EnsureFolder(copyPath.Substring(0, copyPath.LastIndexOf('/')));
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source), copyPath))
            {
                throw new InvalidOperationException($"Unity could not copy '{source.name}' to '{copyPath}'.");
            }

            var copy = AssetDatabase.LoadAssetAtPath<T>(copyPath);
            var featureSet = AssetDatabase.LoadAssetAtPath<GameFeatureSet>(featureSetPath);
            using (var serialized = new SerializedObject(featureSet))
            {
                SerializedProperty configs = serialized.FindProperty("configs");
                configs.InsertArrayElementAtIndex(configs.arraySize);
                configs.GetArrayElementAtIndex(configs.arraySize - 1).objectReferenceValue = copy;
                serialized.ApplyModifiedProperties();
            }

            AssetDatabase.SaveAssets();
            return copy;
        }

        /// <summary>
        /// The game's feature set a copied config joins: the first, by name, of layer Game under Assets/Game.
        /// </summary>
        internal static string FindGameFeatureSetPath(
            IEnumerable<string> featureSetPaths, Func<string, GameFeatureLayer?> layerOf)
        {
            string path = featureSetPaths
                .Where(candidate => GameFeatureProjects.ProjectOf(candidate) != null &&
                                    layerOf(candidate) == GameFeatureLayer.Game)
                .OrderBy(candidate => candidate, StringComparer.Ordinal)
                .FirstOrDefault();
            return path ?? throw new InvalidOperationException(
                "The game has no feature set of layer Game under Assets/Game/<Game>/Resources/GameFeatures. " +
                "Create one first; its configs replace the shell's and the template's.");
        }

        /// <summary>
        /// Where a game's copy goes: <c>Assets/Game/&lt;Game&gt;/Configs/&lt;Game&gt;&lt;Name&gt;.asset</c>.
        /// </summary>
        internal static string CopyPathFor(string featureSetPath, string configName)
        {
            string project = GameFeatureProjects.ProjectOf(featureSetPath) ??
                throw new ArgumentException("The feature set is not in a game folder.", nameof(featureSetPath));
            string name = configName.StartsWith(project, StringComparison.Ordinal) ? configName : project + configName;
            return $"Assets/Game/{project}/Configs/{name}.asset";
        }

        private static GameFeatureSet[] LoadFeatureSets()
        {
            return GameFeatureProjectBuildValidator.FindFeatureSetPaths()
                .Select(AssetDatabase.LoadAssetAtPath<GameFeatureSet>)
                .Where(featureSet => featureSet != null)
                .ToArray();
        }

        private static T FindShellConfig<T>() where T : ScriptableObject
        {
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { GameShellPaths.Root });
            return guids.Length == 1
                ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0]))
                : null;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            int split = folder.LastIndexOf('/');
            EnsureFolder(folder.Substring(0, split));
            AssetDatabase.CreateFolder(folder.Substring(0, split), folder.Substring(split + 1));
        }
    }
}
