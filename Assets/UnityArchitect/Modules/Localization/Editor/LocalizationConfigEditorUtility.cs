using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{

    internal static class LocalizationConfigEditorUtility
    {
        private const string ActiveConfigPreferencePrefix =
            "UnityArchitect.Localization.ActiveConfig.";
        private static bool _firstConfigResolved;
        private static bool _activeConfigResolved;
        private static bool _activeConfigResolveScheduled;
        private static LocalizationConfig _firstConfig;
        private static LocalizationConfig _activeConfig;

        static LocalizationConfigEditorUtility()
        {
            EditorApplication.projectChanged += InvalidateConfigCache;
        }

        public static LocalizationConfig FindFirstConfig()
        {
            if (_firstConfigResolved)
            {
                return _firstConfig;
            }

            List<LocalizationConfig> configs = FindConfigs(false);
            _firstConfig = configs.Count != 1 ? null : configs[0];
            _firstConfigResolved = true;
            return _firstConfig;
        }

        public static LocalizationConfig GetActiveConfig()
        {
            CancelScheduledActiveConfigResolution();
            if (_activeConfigResolved)
            {
                return _activeConfig;
            }

            string activeGuid = EditorPrefs.GetString(GetActiveConfigPreferenceKey(), string.Empty);
            if (EditorPrefs.HasKey(GetActiveConfigPreferenceKey()))
            {
                _activeConfig = string.IsNullOrEmpty(activeGuid) ? null :
                    AssetDatabase.LoadAssetAtPath<LocalizationConfig>(AssetDatabase.GUIDToAssetPath(activeGuid));
                _activeConfigResolved = true;
                return _activeConfig;
            }

            List<LocalizationConfig> configs = FindConfigs(false);
            if (configs.Count != 1)
            {
                _activeConfig = null;
                _activeConfigResolved = true;
                return null;
            }

            SetActiveConfig(configs[0]);
            return configs[0];
        }

        /// <summary>The project's main configs, or the ones that extend them, in GUID order.</summary>
        public static List<LocalizationConfig> FindConfigs(bool extensions)
        {
            string[] guids = AssetDatabase.FindAssets("t:LocalizationConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            var result = new List<LocalizationConfig>(guids.Length);
            foreach (string guid in guids)
            {
                LocalizationConfig config =
                    AssetDatabase.LoadAssetAtPath<LocalizationConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null && config.IsExtension == extensions)
                {
                    result.Add(config);
                }
            }

            return result;
        }

        public static bool TryGetActiveConfig(out LocalizationConfig config)
        {
            if (_activeConfigResolved)
            {
                config = _activeConfig;
                return true;
            }

            config = null;
            if (!_activeConfigResolveScheduled)
            {
                _activeConfigResolveScheduled = true;
                EditorApplication.delayCall += ResolveActiveConfig;
            }

            return false;
        }

        private static void ResolveActiveConfig()
        {
            EditorApplication.delayCall -= ResolveActiveConfig;
            _activeConfigResolveScheduled = false;
            GetActiveConfig();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        public static void SetActiveConfig(LocalizationConfig config)
        {
            CancelScheduledActiveConfigResolution();
            string key = GetActiveConfigPreferenceKey();
            if (config == null)
            {
                EditorPrefs.SetString(key, string.Empty);
                _activeConfig = null;
                _activeConfigResolved = true;
                return;
            }

            string path = AssetDatabase.GetAssetPath(config);
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (!string.IsNullOrEmpty(guid))
            {
                EditorPrefs.SetString(key, guid);
                _activeConfig = config;
                _activeConfigResolved = true;
                return;
            }

            _activeConfig = null;
            _activeConfigResolved = false;
        }

        private static void InvalidateConfigCache()
        {
            _firstConfigResolved = false;
            _activeConfigResolved = false;
            CancelScheduledActiveConfigResolution();
            _firstConfig = null;
            _activeConfig = null;
        }

        private static void CancelScheduledActiveConfigResolution()
        {
            if (!_activeConfigResolveScheduled)
            {
                return;
            }

            _activeConfigResolveScheduled = false;
            EditorApplication.delayCall -= ResolveActiveConfig;
        }

        public static List<string> GetKeys(LocalizationConfig config)
        {
            return config == null
                ? new List<string>()
                : ReadDocument(config).GetAllKeys();
        }

        /// <summary>Keys a field may name: the config's own and, for a main config, those of its extensions.</summary>
        public static List<string> GetSelectableKeys(LocalizationConfig config)
        {
            List<string> keys = GetKeys(config);
            if (config == null || config.IsExtension)
            {
                return keys;
            }

            var known = new HashSet<string>(keys, StringComparer.Ordinal);
            foreach (LocalizationConfig extension in FindConfigs(true))
            {
                foreach (string key in GetKeys(extension))
                {
                    if (known.Add(key))
                    {
                        keys.Add(key);
                    }
                }
            }

            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        public static string GetFallbackValue(LocalizationConfig config, string key)
        {
            if (config == null || string.IsNullOrWhiteSpace(key))
            {
                return string.Empty;
            }

            LocalizationEditorDocument document = ReadDocument(config);
            return document.FindLocale(document.FallbackLocale)
                       ?.FindEntry(key.Trim())
                       ?.Value ?? string.Empty;
        }

        public static List<string> FindKeysByFallbackValue(LocalizationConfig config, string value)
        {
            List<string> result = new List<string>();
            if (config == null || string.IsNullOrEmpty(value))
            {
                return result;
            }

            LocalizationEditorDocument document = ReadDocument(config);
            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale);
            if (fallback == null)
            {
                return result;
            }

            for (int index = 0; index < fallback.Entries.Count; index++)
            {
                LocalizationEditorEntry entry = fallback.Entries[index];
                if (string.Equals(entry.Value, value, StringComparison.Ordinal))
                {
                    result.Add(entry.Key);
                }
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }

        public static void CreateKey(LocalizationConfig config, string key, string fallbackValue)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            string normalizedKey = key?.Trim();
            if (string.IsNullOrEmpty(normalizedKey))
            {
                throw new InvalidOperationException("Localization key cannot be empty.");
            }

            LocalizationEditorDocument document = ReadDocument(config);
            if (document.ContainsKey(normalizedKey))
            {
                throw new InvalidOperationException(
                    $"Key '{normalizedKey}' already exists.");
            }

            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException("Localization fallback locale is not configured.");
            fallback.Entries.Add(
                new LocalizationEditorEntry
                {
                    Key = normalizedKey,
                    Value = fallbackValue ?? string.Empty
                });
            ApplyDocument(
                config,
                document,
                $"Create Localization Key '{normalizedKey}'",
                true);
        }

        private static string GetActiveConfigPreferenceKey()
        {
            return ActiveConfigPreferencePrefix +
                   Hash128.Compute(Application.dataPath).ToString();
        }

        public static LocalizationConfig CreateConfig(string assetPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath))
            {
                throw new ArgumentException("Localization config asset path cannot be empty.", nameof(assetPath));
            }

            string directory = Path.GetDirectoryName(assetPath);
            if (!string.IsNullOrEmpty(directory) &&
                !AssetDatabase.IsValidFolder(directory.Replace('\\', '/')))
            {
                throw new InvalidOperationException(
                    $"Asset folder '{directory}' does not exist.");
            }

            LocalizationConfig config =
                ScriptableObject.CreateInstance<LocalizationConfig>();
            AssetDatabase.CreateAsset(config, assetPath);
            Undo.RegisterCreatedObjectUndo(config, "Create Localization Config");

            LocalizationEditorDocument document =
                new LocalizationEditorDocument();
            document.Locales.Add(
                new LocalizationEditorLocale { Locale = "en" });
            ApplyDocument(config, document, "Initialize Localization Config", true);
            Selection.activeObject = config;
            return config;
        }

        public static LocalizationEditorDocument ReadDocument(LocalizationConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            using (SerializedObject serialized = new SerializedObject(config))
            {
                SerializedProperty defaultLocale =
                    serialized.FindProperty("defaultLocale");
                SerializedProperty fallbackLocale =
                    serialized.FindProperty("fallbackLocale");
                SerializedProperty tables = serialized.FindProperty("tables");

                LocalizationEditorDocument document =
                    new LocalizationEditorDocument
                    {
                        DefaultLocale = defaultLocale.stringValue,
                        FallbackLocale = fallbackLocale.stringValue
                    };

                for (int tableIndex = 0;
                     tableIndex < tables.arraySize;
                     tableIndex++)
                {
                    SerializedProperty table =
                        tables.GetArrayElementAtIndex(tableIndex);
                    SerializedProperty entries =
                        table.FindPropertyRelative("entries");
                    LocalizationEditorLocale locale =
                        new LocalizationEditorLocale
                        {
                            Locale = table
                                .FindPropertyRelative("locale")
                                .stringValue,
                            DisplayName = table
                                .FindPropertyRelative("displayName")
                                .stringValue
                        };

                    for (int entryIndex = 0;
                         entryIndex < entries.arraySize;
                         entryIndex++)
                    {
                        SerializedProperty entry =
                            entries.GetArrayElementAtIndex(entryIndex);
                        locale.Entries.Add(
                            new LocalizationEditorEntry
                            {
                                Key = entry
                                    .FindPropertyRelative("key")
                                    .stringValue,
                                Value = entry
                                    .FindPropertyRelative("value")
                                    .stringValue
                            });
                    }

                    document.Locales.Add(locale);
                }

                return document;
            }
        }

        public static void ApplyDocument(
            LocalizationConfig config,
            LocalizationEditorDocument document,
            string undoName,
            bool saveAssets = false)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            ValidateDocument(document);
            Undo.RecordObject(config, undoName);

            using (SerializedObject serialized = new SerializedObject(config))
            {
                serialized.FindProperty("defaultLocale").stringValue =
                    document.DefaultLocale;
                serialized.FindProperty("fallbackLocale").stringValue =
                    document.FallbackLocale;

                SerializedProperty tables = serialized.FindProperty("tables");
                tables.arraySize = document.Locales.Count;

                for (int localeIndex = 0;
                     localeIndex < document.Locales.Count;
                     localeIndex++)
                {
                    LocalizationEditorLocale locale =
                        document.Locales[localeIndex];
                    SerializedProperty table =
                        tables.GetArrayElementAtIndex(localeIndex);
                    table.FindPropertyRelative("locale").stringValue =
                        locale.Locale;
                    table.FindPropertyRelative("displayName").stringValue =
                        locale.DisplayName ?? string.Empty;

                    SerializedProperty entries =
                        table.FindPropertyRelative("entries");
                    entries.arraySize = locale.Entries.Count;

                    for (int entryIndex = 0;
                         entryIndex < locale.Entries.Count;
                         entryIndex++)
                    {
                        LocalizationEditorEntry source =
                            locale.Entries[entryIndex];
                        SerializedProperty entry =
                            entries.GetArrayElementAtIndex(entryIndex);
                        entry.FindPropertyRelative("key").stringValue =
                            source.Key;
                        entry.FindPropertyRelative("value").stringValue =
                            source.Value ?? string.Empty;
                    }
                }

                serialized.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(config);
            LocalizationKeyCatalogCache.Invalidate(config);

            if (saveAssets)
            {
                AssetDatabase.SaveAssetIfDirty(config);
            }
        }

        public static void ValidateDocument(LocalizationEditorDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            if (document.Locales.Count == 0)
            {
                throw new InvalidOperationException("Localization requires at least one locale.");
            }

            var locales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allKeys = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> fallbackKeys = null;

            for (int localeIndex = 0; localeIndex < document.Locales.Count; localeIndex++)
            {
                LocalizationEditorLocale locale = document.Locales[localeIndex];
                HashSet<string> keys = NormalizeLocale(locale, localeIndex, locales, allKeys);

                if (string.Equals(locale.Locale, document.FallbackLocale?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    fallbackKeys = keys;
                }
            }

            document.DefaultLocale = document.DefaultLocale?.Trim();
            document.FallbackLocale = document.FallbackLocale?.Trim();
            RequireRegistered(locales, document.DefaultLocale, "Default");
            RequireRegistered(locales, document.FallbackLocale, "Fallback");
            RequireFallbackCoverage(allKeys, fallbackKeys, document.FallbackLocale);
        }

        /// <summary>Trims the locale and its keys in place and returns the keys it defines.</summary>
        private static HashSet<string> NormalizeLocale(
            LocalizationEditorLocale locale,
            int localeIndex,
            HashSet<string> locales,
            HashSet<string> allKeys)
        {
            string localeName = locale.Locale?.Trim();

            if (string.IsNullOrEmpty(localeName) || !locales.Add(localeName))
            {
                throw new InvalidOperationException($"Locale {localeIndex} is empty or duplicated.");
            }

            locale.Locale = localeName;
            var keys = new HashSet<string>(StringComparer.Ordinal);

            for (int entryIndex = 0; entryIndex < locale.Entries.Count; entryIndex++)
            {
                LocalizationEditorEntry entry = locale.Entries[entryIndex];
                string key = entry.Key?.Trim();

                if (string.IsNullOrEmpty(key) || !keys.Add(key))
                {
                    throw new InvalidOperationException(
                        $"Locale '{localeName}' contains an empty or duplicate key at entry {entryIndex}.");
                }

                entry.Key = key;
                entry.Value = entry.Value ?? string.Empty;
                allKeys.Add(key);
            }

            return keys;
        }

        private static void RequireRegistered(HashSet<string> locales, string locale, string role)
        {
            if (!locales.Contains(locale ?? string.Empty))
            {
                throw new InvalidOperationException($"{role} locale '{locale}' is not registered.");
            }
        }

        private static void RequireFallbackCoverage(
            HashSet<string> allKeys,
            HashSet<string> fallbackKeys,
            string fallbackLocale)
        {
            foreach (string key in allKeys)
            {
                if (fallbackKeys == null || !fallbackKeys.Contains(key))
                {
                    throw new InvalidOperationException($"Fallback locale '{fallbackLocale}' is missing key '{key}'.");
                }
            }
        }
    }
}
