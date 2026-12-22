using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal sealed class UnityAutomationPlayDriver
    {
        private const float DefaultWaitForSeconds = 30f;
        private const float ScreenshotWaitSeconds = 5f;

        private static UnityAutomationPlayDriver _current;

        private readonly UnityAutomationPlayProgress _progress;
        private readonly IEnumerator _run;

        private UnityAutomationPlayDriver(UnityAutomationPlayProgress progress)
        {
            _progress = progress;
            _run = Run();
        }

        public static void Start(UnityAutomationPlayProgress progress)
        {
            if (_current != null || progress.started)
            {
                return;
            }

            _current = new UnityAutomationPlayDriver(progress);
            progress.started = true;
            progress.Save();
            SetInPlayerLoop(true);
        }

        public static void Uninstall()
        {
            _current = null;
            SetInPlayerLoop(false);
        }

        private static void Tick()
        {
            UnityAutomationPlayDriver driver = _current;
            if (driver != null && !driver._run.MoveNext())
            {
                _current = null;
            }
        }

        private IEnumerator Run()
        {
            UnityAutomationPlayStep[] steps = _progress.script.steps;
            for (int index = 0; index < steps.Length && !_progress.HasFailed; index++)
            {
                UnityAutomationPlayStep step = steps[index];
                IEnumerator work = Execute(step);
                while (work.MoveNext())
                {
                    if (_progress.IsPastDeadline())
                    {
                        _progress.failure = $"Step {index + 1} ({step.action}) ran past the request's time limit.";
                        break;
                    }

                    yield return null;
                }

                (work as IDisposable)?.Dispose();
                string outcome = _progress.HasFailed ? _progress.failure : "done";
                string subject = !string.IsNullOrEmpty(step.target) ? step.target
                    : !string.IsNullOrEmpty(step.name) ? step.name
                    : $"{step.seconds:0.#} s";
                _progress.steps.Add($"{index + 1} {step.action} {subject}: {outcome}");
                if (_progress.HasFailed && !_progress.failure.StartsWith("Step"))
                {
                    _progress.failure = $"Step {index + 1} ({step.action}): {_progress.failure}";
                }

                UnityAutomationPlayLog.DrainInto(_progress);
                _progress.Save();
            }

            _progress.gameView = $"{Screen.width}x{Screen.height}";
            _progress.finished = true;
            UnityAutomationPlayLog.DrainInto(_progress);
            _progress.Save();
            EditorApplication.isPlaying = false;
        }

        private IEnumerator Execute(UnityAutomationPlayStep step)
        {
            switch (step.action)
            {
                case UnityAutomationPlayStep.Wait:
                    return WaitSeconds(step.seconds);
                case UnityAutomationPlayStep.WaitFor:
                    return WaitFor(step.target, step.seconds > 0f ? step.seconds : DefaultWaitForSeconds);
                case UnityAutomationPlayStep.Click:
                    return Click(step.target, step.seconds > 0f ? step.seconds : DefaultWaitForSeconds);
                case UnityAutomationPlayStep.Measure:
                    return Measure(step.name, step.seconds);
                default:
                    return Screenshot(step.name);
            }
        }

        private IEnumerator Measure(string name, float seconds)
        {
            using (var meter = new UnityAutomationPlayMeter())
            {
                yield return null;
                float end = Time.realtimeSinceStartup + seconds;
                while (Time.realtimeSinceStartup < end)
                {
                    meter.Sample();
                    yield return null;
                }

                _progress.measurements.Add(meter.Finish(name));
            }
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }

        private IEnumerator WaitFor(string target, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            string problem;
            while (UnityAutomationPlayTargets.Find(target, out problem) == null)
            {
                if (Time.realtimeSinceStartup > end)
                {
                    _progress.failure = $"{problem} after {seconds:0.#} s";
                    yield break;
                }

                yield return null;
            }
        }

        private IEnumerator Click(string target, float seconds)
        {
            IEnumerator wait = WaitFor(target, seconds);
            while (wait.MoveNext())
            {
                yield return null;
            }

            if (_progress.HasFailed)
            {
                yield break;
            }

            yield return null;
            GameObject found = UnityAutomationPlayTargets.Find(target, out string problem);
            _progress.failure = found == null ? problem : UnityAutomationPlayTargets.Click(found);
        }

        private IEnumerator Screenshot(string name)
        {
            Directory.CreateDirectory(UnityAutomationPlayProgress.ScreenshotFolder);
            string path = $"{UnityAutomationPlayProgress.ScreenshotFolder}/{name}.png";
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            ScreenCapture.CaptureScreenshot(path);
            float end = Time.realtimeSinceStartup + ScreenshotWaitSeconds;
            while (!File.Exists(path))
            {
                if (Time.realtimeSinceStartup > end)
                {
                    _progress.failure = "Unity wrote no screenshot; keep the Game view open";
                    yield break;
                }

                yield return null;
            }

            _progress.screenshots.Add(path);
        }

        private static void SetInPlayerLoop(bool present)
        {
            PlayerLoopSystem root = PlayerLoop.GetCurrentPlayerLoop();
            for (int index = 0; index < root.subSystemList.Length; index++)
            {
                if (root.subSystemList[index].type != typeof(Update))
                {
                    continue;
                }

                PlayerLoopSystem update = root.subSystemList[index];
                var systems = update.subSystemList.Where(system => system.type != typeof(UnityAutomationPlayDriver))
                    .ToList();
                if (present)
                {
                    systems.Add(new PlayerLoopSystem
                    {
                        type = typeof(UnityAutomationPlayDriver), updateDelegate = Tick
                    });
                }

                update.subSystemList = systems.ToArray();
                root.subSystemList[index] = update;
                PlayerLoop.SetPlayerLoop(root);
                return;
            }
        }
    }
}
