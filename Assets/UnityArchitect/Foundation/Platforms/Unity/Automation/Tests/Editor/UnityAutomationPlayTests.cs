using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationPlayTests
    {
        private static int _clicks;

        [TestCase("{\"steps\":[]}", "Give at least one step.")]
        [TestCase("{\"steps\":[{\"action\":\"click\"}]}", "Step 1: click needs a target.")]
        [TestCase("{\"steps\":[{\"action\":\"wait\"}]}", "Step 1: wait needs seconds above 0.")]
        [TestCase("{\"steps\":[{\"action\":\"screenshot\",\"name\":\"a b\"}]}", "Step 1: screenshot needs a name")]
        [TestCase("{\"steps\":[{\"action\":\"measure\",\"name\":\"Menu\"}]}", "Step 1: measure needs seconds")]
        [TestCase("{\"steps\":[{\"action\":\"measure\",\"seconds\":2}]}", "Step 1: measure needs a name")]
        [TestCase("{\"steps\":[{\"action\":\"jump\"}]}", "Step 1: unknown action 'jump'")]
        [TestCase("{\"startScene\":\"Assets/None.unity\",\"steps\":[{\"action\":\"wait\",\"seconds\":1}]}",
            "No scene at 'Assets/None.unity'.")]
        public void Script_NamesTheStepThatIsWrong(string json, string expected)
        {
            Assert.That(JsonUtility.FromJson<UnityAutomationPlayScript>(json).Validate(), Does.StartWith(expected));
        }

        [TestCase("Canvas/Menu/PlayButton", "PlayButton", true)]
        [TestCase("Canvas/Menu/PlayButton", "Menu/PlayButton", true)]
        [TestCase("Canvas/Menu/PlayButton", "Canvas/Menu/PlayButton", true)]
        [TestCase("Canvas/Menu/BigPlayButton", "PlayButton", false)]
        public void Targets_MatchTheEndOfAPath(string path, string target, bool expected)
        {
            Assert.That(UnityAutomationPlayTargets.Matches(path, target), Is.EqualTo(expected));
        }

        [Test]
        public void Measurement_SummarizesTheFrames()
        {
            var frames = new[] { 10f, 30f, 20f, 40f, 50f, 60f, 70f, 80f, 90f, 100f };
            Assert.That(UnityAutomationPlayMeasurement.Average(frames), Is.EqualTo(55f).Within(0.001f));
            Assert.That(UnityAutomationPlayMeasurement.Percentile(frames, 95f), Is.EqualTo(100f));
            Assert.That(UnityAutomationPlayMeasurement.Percentile(frames, 50f), Is.EqualTo(50f));
            Assert.That(UnityAutomationPlayMeasurement.Max(frames), Is.EqualTo(100f));
            Assert.That(UnityAutomationPlayMeasurement.Average(new float[0]), Is.EqualTo(-1f));
        }

        [Test]
        public void Meter_CountsEverySampledFrame()
        {
            using (var meter = new UnityAutomationPlayMeter())
            {
                meter.Sample();
                meter.Sample();
                UnityAutomationPlayMeasurement measurement = meter.Finish("Idle");
                Assert.That(measurement.name, Is.EqualTo("Idle"));
                Assert.That(measurement.frames, Is.EqualTo(2));
                Assert.That(measurement.frameMsAverage, Is.GreaterThanOrEqualTo(0f));
            }
        }

        [Test]
        public void Failure_TellsWhereTheRunStopped()
        {
            var progress = new UnityAutomationPlayProgress { script = new UnityAutomationPlayScript() };
            Assert.That(UnityAutomationRequestProcessor.PlayFailure(progress), Does.Contain("did not enter Play Mode"));

            progress.started = true;
            Assert.That(UnityAutomationRequestProcessor.PlayFailure(progress), Does.Contain("before the script"));

            progress = JsonUtility.FromJson<UnityAutomationPlayProgress>(JsonUtility.ToJson(progress));
            Assert.That(progress.HasFailed, Is.False, "a saved progress keeps no failure");

            progress.finished = true;
            progress.errors.Add("Exception: boom");
            Assert.That(UnityAutomationRequestProcessor.PlayFailure(progress), Does.Contain("allowErrors"));

            progress.script.allowErrors = true;
            Assert.That(UnityAutomationRequestProcessor.PlayFailure(progress), Is.Null);
        }

        [UnityTest]
        public IEnumerator Click_PressesAButtonAndRefusesOneThatIsCovered()
        {
            yield return new EnterPlayMode();
            new GameObject("EventSystem", typeof(EventSystem));
            var canvas = new GameObject("TestCanvas", typeof(Canvas), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            Button button = AddImage(canvas.transform, "PlayButton").gameObject.AddComponent<Button>();
            _clicks = 0;
            button.onClick.AddListener(CountClick);
            yield return null;

            GameObject found = UnityAutomationPlayTargets.Find("TestCanvas/PlayButton", out string problem);
            string pressed = UnityAutomationPlayTargets.Click(found);
            AddImage(canvas.transform, "Cover");
            yield return null;
            string covered = UnityAutomationPlayTargets.Click(found);

            Assert.That(problem, Is.Null);
            Assert.That(pressed, Is.Null);
            Assert.That(_clicks, Is.EqualTo(1));
            Assert.That(covered, Does.Contain("TestCanvas/Cover").And.Contain("covers"));
            yield return new ExitPlayMode();
        }

        private static void CountClick() => _clicks++;

        private static Image AddImage(Transform parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(Image));
            child.transform.SetParent(parent, false);
            ((RectTransform)child.transform).sizeDelta = new Vector2(200f, 200f);
            return child.GetComponent<Image>();
        }
    }
}
