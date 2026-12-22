using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    [Serializable]
    internal sealed class UnityAutomationPlayProgress
    {
        public const int MaximumErrors = 50;
        public static readonly string FilePath = UnityAutomationProtocol.RootDirectory + "/play-progress.json";
        public static readonly string ScreenshotFolder = UnityAutomationProtocol.RootDirectory + "/Play";

        public string token;
        public string previousStartScene;
        public string deadlineUtc;
        public UnityAutomationPlayScript script;
        public bool started;
        public bool finished;
        public string failure;
        public string gameView;
        public int warningCount;
        public List<string> steps = new List<string>();
        public List<string> screenshots = new List<string>();
        public List<string> errors = new List<string>();
        public List<UnityAutomationPlayMeasurement> measurements = new List<UnityAutomationPlayMeasurement>();

        public static bool TryRead(out UnityAutomationPlayProgress progress)
        {
            progress = File.Exists(FilePath)
                ? JsonUtility.FromJson<UnityAutomationPlayProgress>(File.ReadAllText(FilePath))
                : null;
            return progress != null;
        }

        public static void Delete()
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }

        public bool HasFailed => !string.IsNullOrEmpty(failure);

        public void Save() => UnityAutomationFileStore.WriteTextAtomic(FilePath, JsonUtility.ToJson(this, true));

        public bool IsPastDeadline() =>
            DateTime.TryParse(deadlineUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime deadline) &&
            DateTime.UtcNow > deadline;

        public void AddError(string error)
        {
            if (errors.Count < MaximumErrors)
            {
                errors.Add(error);
            }
        }
    }
}
