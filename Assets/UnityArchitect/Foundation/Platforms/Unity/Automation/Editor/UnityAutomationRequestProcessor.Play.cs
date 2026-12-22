using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static partial class UnityAutomationRequestProcessor
    {
        private const string PlayCommandName = "play.run";
        private const double PlayExitMarginSeconds = 20d;

        private static bool _playChecked;

        private static void InitializePlay()
        {
            EditorApplication.update -= UpdatePlay;
            EditorApplication.update += UpdatePlay;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            if (EditorApplication.isPlayingOrWillChangePlaymode && TryReadPendingPlay(out _))
            {
                UnityAutomationPlayLog.Begin();
            }
        }

        private static void StartPlay(UnityAutomationProtocol.ActiveState active, string[] discoveredAssemblies)
        {
            UnityAutomationPlayScript script = ParseScript(active.Request.CommandArguments, out string problem);
            SceneAsset scene = null;
            problem ??= script.Validate() ?? script.ResolveStartScene(out scene);
            if (problem != null)
            {
                CompleteCommand(active, UnityAutomationCommandResult.Fail(problem), discoveredAssemblies);
                return;
            }

            new UnityAutomationPlayProgress
            {
                token = active.Request.Token,
                previousStartScene = AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene),
                deadlineUtc = UnityAutomationProtocol.UtcTimestamp(PlayDeadline(active.Request)),
                script = script
            }.Save();
            EditorSceneManager.playModeStartScene = scene;
            active.MarkPlaying();
            Store.WriteActive(active);
            EditorApplication.isPlaying = true;
        }

        private static void UpdatePlay()
        {
            if (!EditorApplication.isPlaying || _playChecked)
            {
                return;
            }

            _playChecked = true;
            if (TryReadPendingPlay(out UnityAutomationPlayProgress progress) && !progress.started)
            {
                UnityAutomationPlayLog.Begin();
                UnityAutomationPlayDriver.Start(progress);
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode)
            {
                UnityAutomationPlayDriver.Uninstall();
                UnityAutomationPlayLog.End();
                _playChecked = false;
            }
        }

        private static void FinishPlay(UnityAutomationProtocol.ActiveState active, string[] discoveredAssemblies)
        {
            if (!UnityAutomationPlayProgress.TryRead(out UnityAutomationPlayProgress progress) ||
                progress.token != active.Request.Token)
            {
                CompleteCommand(active, UnityAutomationCommandResult.Fail("play.run lost its progress file."),
                    discoveredAssemblies);
                return;
            }

            EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(progress.previousStartScene)
                ? null
                : AssetDatabase.LoadAssetAtPath<SceneAsset>(progress.previousStartScene);
            UnityAutomationPlayProgress.Delete();
            string failure = PlayFailure(progress);
            string json = JsonUtility.ToJson(new PlayOutput(progress));
            string summary = $"Ran {progress.steps.Count} steps in Play Mode with {progress.screenshots.Count} " +
                             $"screenshots, {progress.errors.Count} errors and {progress.warningCount} warnings.";
            CompleteCommand(active,
                failure == null
                    ? UnityAutomationCommandResult.Pass(summary, json)
                    : UnityAutomationCommandResult.Fail(failure + " " + summary, json),
                discoveredAssemblies);
        }

        internal static string PlayFailure(UnityAutomationPlayProgress progress)
        {
            if (!progress.started)
            {
                return "Unity did not enter Play Mode; check the Console for compile errors or an open dialog.";
            }

            if (!progress.finished)
            {
                return $"Play Mode ended after {progress.steps.Count} steps, before the script finished.";
            }

            if (progress.HasFailed)
            {
                return progress.failure;
            }

            return progress.errors.Count > 0 && !progress.script.allowErrors
                ? "Errors were logged in Play Mode; fix them or pass allowErrors."
                : null;
        }

        private static UnityAutomationPlayScript ParseScript(string json, out string problem)
        {
            try
            {
                UnityAutomationPlayScript script = JsonUtility.FromJson<UnityAutomationPlayScript>(json);
                problem = script == null ? "play.run needs a JSON object with steps." : null;
                return script ?? new UnityAutomationPlayScript();
            }
            catch (ArgumentException exception)
            {
                problem = $"play.run arguments are not valid JSON: {exception.Message}";
                return new UnityAutomationPlayScript();
            }
        }

        private static DateTime PlayDeadline(UnityAutomationProtocol.Request request)
        {
            DateTime requested = DateTime.TryParse(request.RequestedUtc, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime parsed)
                ? parsed
                : DateTime.UtcNow;
            double margin = Math.Min(PlayExitMarginSeconds, request.TimeoutSeconds / 4d);
            return requested.AddSeconds(request.TimeoutSeconds - margin);
        }

        private static bool TryReadPendingPlay(out UnityAutomationPlayProgress progress) =>
            UnityAutomationPlayProgress.TryRead(out progress) && !progress.finished;

        [Serializable]
        private sealed class PlayOutput
        {
            public string gameView;
            public List<string> steps;
            public List<string> screenshots;
            public List<UnityAutomationPlayMeasurement> measurements;
            public List<string> errors;
            public int warningCount;

            public PlayOutput(UnityAutomationPlayProgress progress)
            {
                gameView = progress.gameView;
                steps = progress.steps;
                screenshots = progress.screenshots;
                measurements = progress.measurements;
                errors = progress.errors;
                warningCount = progress.warningCount;
            }
        }
    }
}
