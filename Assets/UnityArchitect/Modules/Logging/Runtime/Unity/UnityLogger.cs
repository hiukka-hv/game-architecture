using System;
using UnityArchitect.Systems.Logging;
using UnityColorUtility = UnityEngine.ColorUtility;
using UnityDebug = UnityEngine.Debug;

namespace UnityArchitect.Platforms.Unity.Logging
{
    internal sealed class UnityLogger : ILogService
    {
        private readonly LogSnapshot _snapshot;
        private readonly string[] _levelPrefixes;

        public UnityLogger(
            LogConfig config = null)
            : this(
                LogSnapshot.Create(config),
                string.Empty)
        {
        }

        private UnityLogger(
            LogSnapshot snapshot,
            string source)
        {
            _snapshot = snapshot
                ?? throw new ArgumentNullException(nameof(snapshot));
            _levelPrefixes =
                CreateLevelPrefixes(snapshot, source);
        }

        public ILogService ForSource(
            string source)
        {
            return new UnityLogger(
                _snapshot,
                NormalizeSource(source));
        }

        public void Log(
            LogLevel level,
            string message)
        {
            if (!IsEnabled(level))
            {
                return;
            }

            Write(
                level,
                FormatMessage(
                    level,
                    message));
        }

        public void Log(
            LogLevel level,
            string message,
            Exception exception)
        {
            if (!IsEnabled(level))
            {
                return;
            }

            if (exception == null)
            {
                Write(
                    level,
                    FormatMessage(
                        level,
                        message));

                return;
            }

            string formattedMessage =
                FormatExceptionMessage(
                    message,
                    exception);

            Write(
                level,
                FormatMessage(
                    level,
                    formattedMessage));
        }

        public bool IsEnabled(LogLevel level)
        {
            int index = GetLevelIndex(level);
            return _snapshot.EnabledLevels[index];
        }

        private static void Write(
            LogLevel level,
            string formattedMessage)
        {
            if ((int)level >= (int)LogLevel.Error)
            {
                UnityDebug.LogError(formattedMessage);
                return;
            }

            if ((int)level >= (int)LogLevel.Warning)
            {
                UnityDebug.LogWarning(formattedMessage);
                return;
            }

            UnityDebug.Log(formattedMessage);
        }

        private string FormatMessage(
            LogLevel level,
            string message)
        {
            return string.Concat(
                _levelPrefixes[GetLevelIndex(level)],
                message ?? string.Empty);
        }

        private int GetLevelIndex(LogLevel level)
        {
            int index = (int)level;
            if (index < 0 ||
                index >= _levelPrefixes.Length ||
                _levelPrefixes[index] == null)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(level),
                    level,
                    "Unsupported log level.");
            }

            return index;
        }

        private static string[] CreateLevelPrefixes(
            LogSnapshot snapshot,
            string source)
        {
            Array values =
                Enum.GetValues(typeof(LogLevel));
            int capacity = GetSnapshotCapacity(values);
            string[] levelPrefixes = new string[capacity];

            for (int index = 0;
                 index < values.Length;
                 index++)
            {
                LogLevel level =
                    (LogLevel)values.GetValue(index);
                int levelIndex = (int)level;

                levelPrefixes[levelIndex] =
                    CreateLevelPrefix(
                        level,
                        snapshot,
                        source);
            }

            return levelPrefixes;
        }

        private static int GetSnapshotCapacity(Array levels)
        {
            int maximum = -1;
            for (int index = 0;
                 index < levels.Length;
                 index++)
            {
                int value =
                    (int)(LogLevel)levels.GetValue(index);
                if (value < 0)
                {
                    throw new InvalidOperationException(
                        "Log levels must use non-negative enum values.");
                }

                if (value > maximum)
                {
                    maximum = value;
                }
            }

            return maximum + 1;
        }

        private static string CreateLevelPrefix(
            LogLevel level,
            LogSnapshot snapshot,
            string source)
        {
            string prefix =
                CreatePlainPrefix(
                    snapshot.SourceTag,
                    source,
                    snapshot.LevelTags[(int)level]);

#if UNITY_EDITOR
            if (snapshot.EnableEditorColors)
            {
                string color =
                    UnityColorUtility.ToHtmlStringRGB(
                        snapshot.EditorColors[(int)level]);

                return string.Concat(
                    "<color=#",
                    color,
                    ">",
                    prefix,
                    "</color> ");
            }
#endif

            return string.Concat(
                prefix,
                " ");
        }

        private static string CreatePlainPrefix(
            string applicationSource,
            string scopedSource,
            string levelTag)
        {
            string prefix = string.Empty;

            if (!string.IsNullOrEmpty(applicationSource))
            {
                prefix = string.Concat(
                    prefix,
                    "[",
                    applicationSource,
                    "]");
            }

            if (!string.IsNullOrEmpty(scopedSource))
            {
                prefix = string.Concat(
                    prefix,
                    "[",
                    scopedSource,
                    "]");
            }

            return string.Concat(
                prefix,
                "[",
                levelTag,
                "]");
        }

        private static string NormalizeSource(string source)
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                return string.Empty;
            }

            return source
                .Trim()
                .Replace("[", string.Empty)
                .Replace("]", string.Empty)
                .Trim();
        }

        private static string FormatExceptionMessage(
            string message,
            Exception exception)
        {
            if (string.IsNullOrEmpty(message))
            {
                return exception.ToString();
            }

            return string.Concat(
                message,
                Environment.NewLine,
                exception);
        }

        private sealed class LogSnapshot
        {
            public bool[] EnabledLevels { get; }
            public string SourceTag { get; }
            public string[] LevelTags { get; }
            public UnityEngine.Color[] EditorColors { get; }
            public bool EnableEditorColors { get; }

            private LogSnapshot(
                bool[] enabledLevels,
                string sourceTag,
                string[] levelTags,
                UnityEngine.Color[] editorColors,
                bool enableEditorColors)
            {
                EnabledLevels = enabledLevels;
                SourceTag = sourceTag;
                LevelTags = levelTags;
                EditorColors = editorColors;
                EnableEditorColors = enableEditorColors;
            }

            public static LogSnapshot Create(LogConfig config)
            {
                Array values =
                    Enum.GetValues(typeof(LogLevel));
                int capacity = GetSnapshotCapacity(values);
                bool[] enabledLevels = new bool[capacity];
                string[] levelTags = new string[capacity];
                UnityEngine.Color[] editorColors =
                    new UnityEngine.Color[capacity];

                for (int index = 0;
                     index < values.Length;
                     index++)
                {
                    LogLevel level =
                        (LogLevel)values.GetValue(index);
                    int levelIndex = (int)level;

                    enabledLevels[levelIndex] =
                        config == null || config.IsEnabled(level);
                    levelTags[levelIndex] =
                        config?.GetLevelTag(level)
                        ?? level.ToString().ToUpperInvariant();
                    editorColors[levelIndex] =
                        config?.GetEditorColor(level)
                        ?? UnityEngine.Color.white;
                }

                return new LogSnapshot(
                    enabledLevels,
                    config?.SourceTag ?? "UA",
                    levelTags,
                    editorColors,
                    config != null && config.EnableEditorColors);
            }
        }
    }
}
