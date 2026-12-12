using Game.Bootstrap;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Localization;
using UnityEditor;
using UnityEngine;

namespace Game.Tests
{
    /// <summary>
    /// Guards localization keys that Game runtime code names as string
    /// literals. A renamed or removed table entry would otherwise surface only
    /// as missing text at runtime. Keys built by interpolation are not
    /// literals and stay covered by their owners' tests.
    /// </summary>
    public sealed class LocalizationKeyCoverageTests
    {
        private const string ConfigPath =
            "Assets/Game/Shell/Persistent/Configs/Services/Localization/LocalizationConfig.asset";

        private const string GameRootPath = "Assets/Game";

        private static readonly Regex KeyLiteral =
            new Regex("\"(ui\\.[a-z0-9_.\\-]+)\"", RegexOptions.Compiled);

        [Test]
        public void RuntimeKeyLiterals_WhenScanned_ExistInEveryLocale()
        {
            LocalizationConfig config =
                AssetDatabase.LoadAssetAtPath<LocalizationConfig>(ConfigPath);
            Assert.That(config, Is.Not.Null, $"Missing '{ConfigPath}'.");

            IReadOnlyList<LocalizationTable> tables =
                LocalizationTableMerge.Merge(config.CreateTables(), FindExtensions());
            SortedSet<string> keys = CollectRuntimeKeyLiterals();
            Assert.That(
                keys,
                Is.Not.Empty,
                "No runtime localization key literal was found; the scan no longer matches the source.");

            List<string> missing = new List<string>();
            foreach (LocalizationTable table in tables)
            {
                foreach (string key in keys)
                {
                    if (!table.Entries.ContainsKey(key))
                    {
                        missing.Add($"{table.Locale}: {key}");
                    }
                }
            }

            Assert.That(
                missing,
                Is.Empty,
                "Localization keys used by Game runtime code are missing from LocalizationConfig.");
        }

        private static List<LocalizationConfig> FindExtensions()
        {
            var extensions = new List<LocalizationConfig>();
            foreach (string guid in AssetDatabase.FindAssets("t:LocalizationConfig", new[] { GameRootPath }))
            {
                LocalizationConfig config =
                    AssetDatabase.LoadAssetAtPath<LocalizationConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config.IsExtension)
                {
                    extensions.Add(config);
                }
            }

            return extensions;
        }

        private static SortedSet<string> CollectRuntimeKeyLiterals()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string gameRoot = Path.Combine(projectRoot, GameRootPath);
            SortedSet<string> keys = new SortedSet<string>(StringComparer.Ordinal);

            foreach (string file in Directory.EnumerateFiles(gameRoot, "*.cs", SearchOption.AllDirectories))
            {
                string normalized = file.Replace('\\', '/');
                if (normalized.Contains("/Editor/") || normalized.Contains("/Tests/"))
                {
                    continue;
                }

                foreach (Match match in KeyLiteral.Matches(File.ReadAllText(file)))
                {
                    keys.Add(match.Groups[1].Value);
                }
            }

            return keys;
        }
    }
}
