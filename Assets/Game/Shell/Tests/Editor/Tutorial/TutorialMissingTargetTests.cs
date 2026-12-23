using System.Reflection;
using System.Text.RegularExpressions;
using Game.Tutorial;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Tutorial;
using UnityArchitect.Systems.Tutorial;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests.Tutorial
{
    public sealed class TutorialMissingTargetTests
    {
        private const string ConfigPath = "Assets/Game/Shell/Persistent/Configs/Services/Tutorial/TutorialConfig.asset";
        private static readonly TutorialSignal Start = new TutorialSignal("start");

        private GameObject _canvas;
        private TutorialOverlay _overlay;
        private TutorialService _tutorials;

        [SetUp]
        public void SetUp()
        {
            _canvas = new GameObject("Canvas", typeof(Canvas));
            TutorialOverlay prefab = AssetDatabase.LoadAssetAtPath<TutorialConfig>(ConfigPath).OverlayPrefab;
            _overlay = Object.Instantiate(prefab, _canvas.transform);
            Call("Awake");
            _tutorials = new TutorialService(new TransientTutorialProgressStore());
            _overlay.Bind(_tutorials);
        }

        [TearDown]
        public void TearDown()
        {
            _overlay.Unbind();
            Object.DestroyImmediate(_canvas);
        }

        [Test]
        public void TargetStep_WhoseTargetNeverShows_LetsTapsThroughAndWarnsOnce()
        {
            Show(TutorialInputPolicy.TargetOnly);
            Call("TrackMissingTarget", 0.5f);
            Assert.That(Blocks(), Is.True, "the target may still show up");

            LogAssert.Expect(LogType.Warning, new Regex("'intro'.*'item'"));
            Call("TrackMissingTarget", 1f);
            Call("TrackMissingTarget", 1f);

            Assert.That(Blocks(), Is.False);
            Assert.That(_tutorials.Allows("other"), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void BlockingStep_KeepsBlockingWithoutItsTarget()
        {
            Show(TutorialInputPolicy.BlockAll);

            Call("TrackMissingTarget", 5f);

            Assert.That(Blocks(), Is.True);
            Assert.That(_tutorials.Allows("other"), Is.False);
        }

        private void Show(TutorialInputPolicy input)
        {
            var step = new TutorialStep("a", "a", "item", null, input, false, 0.0, new TapTargetCondition());
            _tutorials.Register(new TutorialDefinition("intro", new SignalCondition(Start.Name), new[] { step }));
            _tutorials.Raise(Start);
        }

        private bool Blocks() => _overlay.IsRaycastLocationValid(Vector2.zero, null);

        // Edit Mode runs no Awake or Update.
        private void Call(string method, params object[] arguments) =>
            typeof(TutorialOverlay).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_overlay, arguments);
    }
}
