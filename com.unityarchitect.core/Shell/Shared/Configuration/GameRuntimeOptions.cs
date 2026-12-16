using System;
using UnityArchitect.Core.Diagnostics;

namespace Game.Configuration
{
    /// <summary>
    /// Application-owned permissions captured once during composition.
    /// Unity's Development Build flag does not determine these permissions.
    /// </summary>
    public sealed class GameRuntimeOptions
    {
        public GameRuntimeOptions(
            GameRuntimeMode mode,
            bool enableDebug,
            bool enableDiagnostics,
            bool showLogsOnScreen = false,
            DebugSeverity minimumOnScreenLogLevel = DebugSeverity.Warning)
        {
            if (!Enum.IsDefined(typeof(GameRuntimeMode), mode))
            {
                throw new ArgumentOutOfRangeException(nameof(mode));
            }

            Mode = mode;
            IsDebugEnabled = mode == GameRuntimeMode.Sandbox && enableDebug;
            IsDiagnosticsEnabled = mode == GameRuntimeMode.Sandbox && enableDiagnostics;
            IsOnScreenLogEnabled = mode == GameRuntimeMode.Sandbox && showLogsOnScreen;
            MinimumOnScreenLogLevel = minimumOnScreenLogLevel;
        }

        public GameRuntimeMode Mode { get; }
        public bool IsDebugEnabled { get; }
        public bool IsDiagnosticsEnabled { get; }
        public bool IsOnScreenLogEnabled { get; }
        public DebugSeverity MinimumOnScreenLogLevel { get; }
    }
}
