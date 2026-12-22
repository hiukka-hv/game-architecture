using System.Collections.Generic;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static class UnityAutomationPlayLog
    {
        private static readonly List<string> Errors = new List<string>();
        private static int _warnings;
        private static bool _listening;

        public static void Begin()
        {
            if (_listening)
            {
                return;
            }

            _listening = true;
            Application.logMessageReceived += Receive;
        }

        public static void End()
        {
            Application.logMessageReceived -= Receive;
            _listening = false;
        }

        public static void DrainInto(UnityAutomationPlayProgress progress)
        {
            foreach (string error in Errors)
            {
                progress.AddError(error);
            }

            progress.warningCount += _warnings;
            Errors.Clear();
            _warnings = 0;
        }

        private static void Receive(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Warning)
            {
                _warnings++;
                return;
            }

            if (type == LogType.Log)
            {
                return;
            }

            string firstFrame = stackTrace?.Split('\n')[0].Trim();
            Errors.Add(string.IsNullOrEmpty(firstFrame) ? $"{type}: {message}" : $"{type}: {message} ({firstFrame})");
        }
    }
}
