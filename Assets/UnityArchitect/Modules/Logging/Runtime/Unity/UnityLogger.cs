using System;
using UnityArchitect.Systems.Logging;
using UnityColorUtility = UnityEngine.ColorUtility;
using UnityDebug = UnityEngine.Debug;

namespace UnityArchitect.Platforms.Unity.Logging
{
    internal sealed class UnityLogger : ILogger
    {
        private readonly bool[] _enabledLevels;
        private readonly string[] _levelPrefixes;

        public UnityLogger(
            LogConfig config = null)
        {
            CreateSnapshot(
                config,
                out _enabledLevels,
                out _levelPrefixes);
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
            return _enabledLevels[index];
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

        private static void CreateSnapshot(
            LogConfig config,
            out bool[] enabledLevels,
            out string[] levelPrefixes)
        {
            Array values =
                Enum.GetValues(typeof(LogLevel));
            int capacity = GetSnapshotCapacity(values);

            enabledLevels = new bool[capacity];
            levelPrefixes = new string[capacity];

            for (int index = 0;
                 index < values.Length;
                 index++)
            {
                LogLevel level =
                    (LogLevel)values.GetValue(index);
                int levelIndex = (int)level;

                enabledLevels[levelIndex] =
                    config == null || config.IsEnabled(level);
                levelPrefixes[levelIndex] =
                    CreateLevelPrefix(
                        level,
                        config);
            }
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
            LogConfig config)
        {
            string prefix =
                config?.GetPlainPrefix(level)
                ?? LogConfig.CreateDefaultPlainPrefix(level);

#if UNITY_EDITOR
            if (config != null &&
                config.EnableEditorColors)
            {
                string color =
                    UnityColorUtility.ToHtmlStringRGB(
                        config.GetEditorColor(level));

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
    }
}
