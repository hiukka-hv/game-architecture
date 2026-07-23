using System;
using UnityArchitect.Systems.Logging;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Logging
{
    [CreateAssetMenu(
        fileName = "LogConfig",
        menuName = "Unity Architect/Logging/Log Config")]
    public sealed class LogConfig : ScriptableObject
    {
        [SerializeField]
        private bool enableAllLogs = true;

        [Header("Levels")]
        [SerializeField]
        private bool enableTrace = true;

        [SerializeField]
        private bool enableDebug = true;

        [SerializeField]
        private bool enableInformation = true;

        [SerializeField]
        private bool enableWarning = true;

        [SerializeField]
        private bool enableError = true;

        [SerializeField]
        private bool enableCritical = true;

        public bool EnableAllLogs => enableAllLogs;

        public bool IsEnabled(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Trace:
                    return enableAllLogs && enableTrace;
                case LogLevel.Debug:
                    return enableAllLogs && enableDebug;
                case LogLevel.Information:
                    return enableAllLogs && enableInformation;
                case LogLevel.Warning:
                    return enableAllLogs && enableWarning;
                case LogLevel.Error:
                    return enableAllLogs && enableError;
                case LogLevel.Critical:
                    return enableAllLogs && enableCritical;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(level),
                        level,
                        "Unsupported log level.");
            }
        }
    }
}
