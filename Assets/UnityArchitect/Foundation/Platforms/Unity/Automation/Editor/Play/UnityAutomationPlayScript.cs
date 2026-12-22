using System;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    [Serializable]
    internal sealed class UnityAutomationPlayScript
    {
        private const float MaximumWaitSeconds = 120f;
        private static readonly Regex FileName = new Regex("^[A-Za-z0-9_-]+$");

        public string startScene;
        public bool allowErrors;
        public UnityAutomationPlayStep[] steps;

        public string Validate()
        {
            if (steps == null || steps.Length == 0)
            {
                return "Give at least one step.";
            }

            for (int index = 0; index < steps.Length; index++)
            {
                string problem = ValidateStep(steps[index]);
                if (problem != null)
                {
                    return $"Step {index + 1}: {problem}";
                }
            }

            return ResolveStartScene(out _);
        }

        public string ResolveStartScene(out SceneAsset scene)
        {
            string path = string.IsNullOrEmpty(startScene)
                ? EditorBuildSettings.scenes.FirstOrDefault(entry => entry.enabled)?.path
                : startScene;
            scene = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            return scene != null ? null
                : string.IsNullOrEmpty(startScene) ? "No enabled scene in Build Settings; give startScene."
                : $"No scene at '{startScene}'.";
        }

        private static string ValidateStep(UnityAutomationPlayStep step)
        {
            switch (step?.action)
            {
                case UnityAutomationPlayStep.WaitFor:
                case UnityAutomationPlayStep.Click:
                    return string.IsNullOrEmpty(step.target) ? $"{step.action} needs a target." : ValidSeconds(step);
                case UnityAutomationPlayStep.Wait:
                    return step.seconds > 0f ? ValidSeconds(step) : "wait needs seconds above 0.";
                case UnityAutomationPlayStep.Screenshot:
                    return !string.IsNullOrEmpty(step.name) && FileName.IsMatch(step.name)
                        ? null
                        : "screenshot needs a name of letters, digits, '-' or '_'.";
                case UnityAutomationPlayStep.Measure:
                    return step.seconds <= 0f ? "measure needs seconds above 0."
                        : string.IsNullOrEmpty(step.name) || !FileName.IsMatch(step.name)
                            ? "measure needs a name of letters, digits, '-' or '_'."
                            : ValidSeconds(step);
                default:
                    return $"unknown action '{step?.action}'; use waitFor, wait, click, screenshot or measure.";
            }
        }

        private static string ValidSeconds(UnityAutomationPlayStep step) =>
            step.seconds >= 0f && step.seconds <= MaximumWaitSeconds
                ? null
                : $"seconds must be between 0 and {MaximumWaitSeconds}.";
    }
}
