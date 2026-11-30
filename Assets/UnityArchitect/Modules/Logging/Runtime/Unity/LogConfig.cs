using System;
using UnityArchitect.Systems.Logging;
using UnityEngine;
using UnityEngine.Serialization;

namespace UnityArchitect.Platforms.Unity.Logging
{
    [CreateAssetMenu(
        fileName = "LogConfig",
        menuName = "Unity Architect/Logging/Log Config")]
    public sealed class LogConfig : ScriptableObject
    {
        [Serializable]
        private sealed class LogLevelEntry
        {
            [SerializeField]
            private LogLevel level;

            [SerializeField]
            private bool enabled;

            [SerializeField]
            private string tag;

            [SerializeField]
            private Color editorColor = Color.white;

            public LogLevel Level => level;

            public bool Enabled => enabled;

            public string Tag => tag;

            public Color EditorColor => editorColor;

            public LogLevelEntry(
                LogLevel level,
                bool enabled)
            {
                this.level = level;
                this.enabled = enabled;
                tag = CreateDefaultLevelTag(level);
                editorColor = Color.white;
            }
        }

        [FormerlySerializedAs("enableAllLogs")]
        [SerializeField]
        private bool loggingEnabled = true;

        [Header("Output Format")]
        [SerializeField]
        private string sourceTag = "UA";

        [SerializeField]
        private bool enableEditorColors = true;

        [SerializeField]
        private LogLevelEntry[] levels =
            Array.Empty<LogLevelEntry>();

        [Header("Release Builds")]
        [SerializeField]
        [Tooltip("Non-development players drop levels below this one, whatever the switches above say. " +
                 "The Editor and development builds use the switches only.")]
        private LogLevel releaseMinimumLevel = LogLevel.Information;

        public bool LoggingEnabled => loggingEnabled;

        // Kept for source compatibility with projects that used the old name.
        public bool EnableAllLogs => loggingEnabled;

        /// <summary>
        /// Gets the application-wide tag that precedes optional consumer
        /// sources in Unity output.
        /// </summary>
        public string SourceTag =>
            SanitizeTag(sourceTag);

        public bool EnableEditorColors => enableEditorColors;

        public LogLevel ReleaseMinimumLevel => releaseMinimumLevel;

        public bool IsEnabled(LogLevel level)
        {
            return IsEnabled(level, Debug.isDebugBuild);
        }

        /// <summary>Whether a level is emitted by a development (or Editor) player versus a release player.</summary>
        public bool IsEnabled(LogLevel level, bool isDevelopmentPlayer)
        {
            EnsureDefined(level);

            LogLevelEntry entry =
                FindEntry(level);

            return loggingEnabled &&
                   entry != null &&
                   entry.Enabled &&
                   (isDevelopmentPlayer || (int)level >= (int)releaseMinimumLevel);
        }

        public bool HasEnabledLevelBelow(
            LogLevel minimumLevel)
        {
            EnsureDefined(minimumLevel);

            if (!loggingEnabled || levels == null)
            {
                return false;
            }

            int minimumValue = (int)minimumLevel;
            for (int index = 0;
                 index < levels.Length;
                 index++)
            {
                LogLevelEntry entry = levels[index];
                if (entry != null &&
                    entry.Enabled &&
                    (int)entry.Level < minimumValue)
                {
                    return true;
                }
            }

            return false;
        }

        public string GetLevelTag(LogLevel level)
        {
            EnsureDefined(level);

            LogLevelEntry entry =
                FindEntry(level);
            string tag =
                SanitizeTag(entry?.Tag);

            return string.IsNullOrEmpty(tag)
                ? CreateDefaultLevelTag(level)
                : tag;
        }

        public Color GetEditorColor(LogLevel level)
        {
            EnsureDefined(level);

            return FindEntry(level)?.EditorColor
                   ?? Color.white;
        }

        /// <summary>
        /// Gets the unscoped application and level prefix used by authoring
        /// previews. Runtime consumer sources are added by <see cref="ILogService"/>.
        /// </summary>
        public string GetPlainPrefix(LogLevel level)
        {
            string levelTag =
                GetLevelTag(level);
            string normalizedSourceTag =
                SourceTag;

            if (string.IsNullOrEmpty(normalizedSourceTag))
            {
                return string.Concat(
                    "[",
                    levelTag,
                    "]");
            }

            return string.Concat(
                "[",
                normalizedSourceTag,
                "][",
                levelTag,
                "]");
        }

        internal static string CreateDefaultPlainPrefix(
            LogLevel level)
        {
            EnsureDefined(level);

            return string.Concat(
                "[UA][",
                CreateDefaultLevelTag(level),
                "]");
        }

        private void Reset()
        {
            SynchronizeLevels();
        }

        private void OnValidate()
        {
            SynchronizeLevels();
        }

        private void SynchronizeLevels()
        {
            Array definedLevels =
                Enum.GetValues(typeof(LogLevel));
            bool isInitialConfiguration =
                levels == null || levels.Length == 0;
            LogLevelEntry[] synchronized =
                new LogLevelEntry[definedLevels.Length];
            bool changed =
                levels == null ||
                levels.Length != synchronized.Length;

            for (int index = 0;
                 index < definedLevels.Length;
                 index++)
            {
                LogLevel level =
                    (LogLevel)definedLevels.GetValue(index);
                LogLevelEntry entry =
                    FindEntry(level);

                if (entry == null)
                {
                    entry =
                        new LogLevelEntry(
                            level,
                            isInitialConfiguration);
                    changed = true;
                }

                synchronized[index] = entry;

                if (!changed &&
                    !ReferenceEquals(levels[index], entry))
                {
                    changed = true;
                }
            }

            if (changed)
            {
                levels = synchronized;
            }
        }

        private LogLevelEntry FindEntry(LogLevel level)
        {
            if (levels == null)
            {
                return null;
            }

            for (int index = 0;
                 index < levels.Length;
                 index++)
            {
                LogLevelEntry entry = levels[index];
                if (entry != null && entry.Level == level)
                {
                    return entry;
                }
            }

            return null;
        }

        private static string CreateDefaultLevelTag(
            LogLevel level)
        {
            EnsureDefined(level);
            return level
                .ToString()
                .ToUpperInvariant();
        }

        private static string SanitizeTag(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            return value
                .Trim()
                .Replace("[", string.Empty)
                .Replace("]", string.Empty)
                .Trim();
        }

        private static void EnsureDefined(LogLevel level)
        {
            if (!Enum.IsDefined(typeof(LogLevel), level))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(level),
                    level,
                    "Unsupported log level.");
            }
        }
    }
}
