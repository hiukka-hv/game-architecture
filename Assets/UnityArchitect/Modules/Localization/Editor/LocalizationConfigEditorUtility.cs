using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationEditorDocument
    {
        public string DefaultLocale = "en";
        public string FallbackLocale = "en";
        public readonly List<LocalizationEditorLocale> Locales =
            new List<LocalizationEditorLocale>();
        private List<string> _cachedKeys;
        private HashSet<string> _cachedKeySet;

        public int Revision { get; private set; }

        public LocalizationEditorDocument Clone()
        {
            LocalizationEditorDocument clone =
                new LocalizationEditorDocument
                {
                    DefaultLocale = DefaultLocale,
                    FallbackLocale = FallbackLocale
                };

            for (int index = 0; index < Locales.Count; index++)
            {
                clone.Locales.Add(Locales[index].Clone());
            }

            return clone;
        }

        public bool ContentEquals(LocalizationEditorDocument other)
        {
            if (other == null ||
                !string.Equals(
                    DefaultLocale,
                    other.DefaultLocale,
                    StringComparison.Ordinal) ||
                !string.Equals(
                    FallbackLocale,
                    other.FallbackLocale,
                    StringComparison.Ordinal) ||
                Locales.Count != other.Locales.Count)
            {
                return false;
            }

            for (int localeIndex = 0;
                 localeIndex < Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale = Locales[localeIndex];
                LocalizationEditorLocale otherLocale =
                    other.Locales[localeIndex];
                if (!string.Equals(
                        locale.Locale,
                        otherLocale.Locale,
                        StringComparison.Ordinal) ||
                    locale.Entries.Count != otherLocale.Entries.Count)
                {
                    return false;
                }

                for (int entryIndex = 0;
                     entryIndex < locale.Entries.Count;
                     entryIndex++)
                {
                    LocalizationEditorEntry entry =
                        locale.Entries[entryIndex];
                    LocalizationEditorEntry otherEntry =
                        otherLocale.Entries[entryIndex];
                    if (!string.Equals(
                            entry.Key,
                            otherEntry.Key,
                            StringComparison.Ordinal) ||
                        !string.Equals(
                            entry.Value ?? string.Empty,
                            otherEntry.Value ?? string.Empty,
                            StringComparison.Ordinal))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public LocalizationEditorLocale FindLocale(string locale)
        {
            for (int index = 0; index < Locales.Count; index++)
            {
                if (string.Equals(
                        Locales[index].Locale,
                        locale,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return Locales[index];
                }
            }

            return null;
        }

        public string[] GetLocaleNames()
        {
            string[] result = new string[Locales.Count];
            for (int index = 0; index < Locales.Count; index++)
            {
                result[index] = Locales[index].Locale;
            }

            return result;
        }

        public List<string> GetAllKeys()
        {
            if (_cachedKeys != null)
            {
                return _cachedKeys;
            }

            HashSet<string> keys =
                new HashSet<string>(StringComparer.Ordinal);

            for (int localeIndex = 0;
                 localeIndex < Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale = Locales[localeIndex];
                for (int entryIndex = 0;
                     entryIndex < locale.Entries.Count;
                     entryIndex++)
                {
                    keys.Add(locale.Entries[entryIndex].Key);
                }
            }

            List<string> result = new List<string>(keys);
            result.Sort(StringComparer.Ordinal);
            _cachedKeys = result;
            _cachedKeySet = keys;
            return _cachedKeys;
        }

        public bool ContainsKey(string key)
        {
            if (_cachedKeySet == null)
            {
                GetAllKeys();
            }

            return _cachedKeySet.Contains(key ?? string.Empty);
        }

        public void Touch()
        {
            Revision++;
            _cachedKeys = null;
            _cachedKeySet = null;
        }
    }

    internal sealed class LocalizationEditorLocale
    {
        public string Locale;
        public readonly List<LocalizationEditorEntry> Entries =
            new List<LocalizationEditorEntry>();

        public LocalizationEditorLocale Clone()
        {
            LocalizationEditorLocale clone =
                new LocalizationEditorLocale { Locale = Locale };

            for (int index = 0; index < Entries.Count; index++)
            {
                clone.Entries.Add(Entries[index].Clone());
            }

            return clone;
        }

        public LocalizationEditorEntry FindEntry(string key)
        {
            for (int index = 0; index < Entries.Count; index++)
            {
                if (string.Equals(
                        Entries[index].Key,
                        key,
                        StringComparison.Ordinal))
                {
                    return Entries[index];
                }
            }

            return null;
        }
    }

    internal sealed class LocalizationEditorEntry
    {
        public string Key;
        public string Value;

        public LocalizationEditorEntry Clone()
        {
            return new LocalizationEditorEntry
            {
                Key = Key,
                Value = Value
            };
        }
    }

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

            string[] guids = AssetDatabase.FindAssets(
                "t:LocalizationConfig");
            Array.Sort(guids, StringComparer.Ordinal);

            _firstConfig = guids.Length != 1
                ? null
                : AssetDatabase.LoadAssetAtPath<LocalizationConfig>(
                    AssetDatabase.GUIDToAssetPath(guids[0]));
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

            string activeGuid = EditorPrefs.GetString(
                GetActiveConfigPreferenceKey(),
                string.Empty);
            if (EditorPrefs.HasKey(GetActiveConfigPreferenceKey()))
            {
                _activeConfig = string.IsNullOrEmpty(activeGuid) ? null :
                    AssetDatabase.LoadAssetAtPath<LocalizationConfig>(
                        AssetDatabase.GUIDToAssetPath(activeGuid));
                _activeConfigResolved = true;
                return _activeConfig;
            }

            string[] guids = AssetDatabase.FindAssets(
                "t:LocalizationConfig");
            Array.Sort(guids, StringComparer.Ordinal);
            if (guids.Length == 0)
            {
                _activeConfig = null;
                _activeConfigResolved = true;
                return null;
            }

            if (guids.Length != 1)
            {
                _activeConfig = null;
                _activeConfigResolved = true;
                return null;
            }

            LocalizationConfig single =
                AssetDatabase.LoadAssetAtPath<LocalizationConfig>(
                    AssetDatabase.GUIDToAssetPath(guids[0]));
            SetActiveConfig(single);
            return single;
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

        public static string GetFallbackValue(
            LocalizationConfig config,
            string key)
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

        public static List<string> FindKeysByFallbackValue(
            LocalizationConfig config,
            string value)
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
                if (string.Equals(
                        entry.Value,
                        value,
                        StringComparison.Ordinal))
                {
                    result.Add(entry.Key);
                }
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }

        public static void CreateKey(
            LocalizationConfig config,
            string key,
            string fallbackValue)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            string normalizedKey = key?.Trim();
            if (string.IsNullOrEmpty(normalizedKey))
            {
                throw new InvalidOperationException(
                    "Localization key cannot be empty.");
            }

            LocalizationEditorDocument document = ReadDocument(config);
            if (document.ContainsKey(normalizedKey))
            {
                throw new InvalidOperationException(
                    $"Key '{normalizedKey}' already exists.");
            }

            LocalizationEditorLocale fallback =
                document.FindLocale(document.FallbackLocale)
                ?? throw new InvalidOperationException(
                    "Localization fallback locale is not configured.");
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
                throw new ArgumentException(
                    "Localization config asset path cannot be empty.",
                    nameof(assetPath));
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
            Undo.RegisterCreatedObjectUndo(
                config,
                "Create Localization Config");

            LocalizationEditorDocument document =
                new LocalizationEditorDocument();
            document.Locales.Add(
                new LocalizationEditorLocale { Locale = "en" });
            ApplyDocument(
                config,
                document,
                "Initialize Localization Config",
                true);
            Selection.activeObject = config;
            return config;
        }

        public static LocalizationEditorDocument ReadDocument(
            LocalizationConfig config)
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

        public static void ValidateDocument(
            LocalizationEditorDocument document)
        {
            if (document == null)
            {
                throw new ArgumentNullException(nameof(document));
            }

            if (document.Locales.Count == 0)
            {
                throw new InvalidOperationException(
                    "Localization requires at least one locale.");
            }

            HashSet<string> locales =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> allKeys =
                new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> fallbackKeys = null;

            for (int localeIndex = 0;
                 localeIndex < document.Locales.Count;
                 localeIndex++)
            {
                LocalizationEditorLocale locale =
                    document.Locales[localeIndex];
                string localeName = locale.Locale?.Trim();
                if (string.IsNullOrEmpty(localeName) ||
                    !locales.Add(localeName))
                {
                    throw new InvalidOperationException(
                        $"Locale {localeIndex} is empty or duplicated.");
                }

                locale.Locale = localeName;
                HashSet<string> keys =
                    new HashSet<string>(StringComparer.Ordinal);

                for (int entryIndex = 0;
                     entryIndex < locale.Entries.Count;
                     entryIndex++)
                {
                    LocalizationEditorEntry entry =
                        locale.Entries[entryIndex];
                    string key = entry.Key?.Trim();
                    if (string.IsNullOrEmpty(key) || !keys.Add(key))
                    {
                        throw new InvalidOperationException(
                            $"Locale '{localeName}' contains an empty or " +
                            $"duplicate key at entry {entryIndex}.");
                    }

                    entry.Key = key;
                    entry.Value = entry.Value ?? string.Empty;
                    allKeys.Add(key);
                }

                if (string.Equals(
                        localeName,
                        document.FallbackLocale?.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    fallbackKeys = keys;
                }
            }

            document.DefaultLocale = document.DefaultLocale?.Trim();
            document.FallbackLocale = document.FallbackLocale?.Trim();

            if (!locales.Contains(document.DefaultLocale ?? string.Empty))
            {
                throw new InvalidOperationException(
                    $"Default locale '{document.DefaultLocale}' is not " +
                    "registered.");
            }

            if (!locales.Contains(document.FallbackLocale ?? string.Empty))
            {
                throw new InvalidOperationException(
                    $"Fallback locale '{document.FallbackLocale}' is not " +
                    "registered.");
            }

            foreach (string key in allKeys)
            {
                if (fallbackKeys == null || !fallbackKeys.Contains(key))
                {
                    throw new InvalidOperationException(
                        $"Fallback locale '{document.FallbackLocale}' is " +
                        $"missing key '{key}'.");
                }
            }
        }
    }
}
