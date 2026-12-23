using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Systems.Tutorial;

namespace UnityArchitect.Platforms.Unity.Tutorial.Tests
{
    public sealed class TutorialServiceTests
    {
        private static readonly TutorialSignal LevelOne = new TutorialSignal("level.start", "1");

        private readonly List<string> _shown = new List<string>();
        private TransientTutorialProgressStore _store;
        private TutorialService _service;

        [SetUp]
        public void SetUp()
        {
            _shown.Clear();
            _store = new TransientTutorialProgressStore();
            _service = new TutorialService(_store);
            _service.StepShown += step => _shown.Add(step.TextKey);
        }

        [Test]
        public void Signal_StartsTheTutorialAndTapsWalkItsSteps()
        {
            _service.Register(Tutorial("intro", LevelOne, Tap("a", "item"), Anywhere("b")));
            string completed = null;
            _service.TutorialCompleted += id => completed = id;

            _service.Raise(new TutorialSignal("level.start", "2"));
            Assert.That(_service.CurrentStep, Is.Null, "Another level does not start it.");

            _service.Raise(LevelOne);
            _service.Raise(new TutorialSignal(TutorialSignal.TapAnywhereName));
            Assert.That(_service.CurrentStep.TextKey, Is.EqualTo("a"), "A tap elsewhere does not finish a target step.");

            _service.Raise(new TutorialSignal(TutorialSignal.TapTargetName, "item"));
            _service.Raise(new TutorialSignal(TutorialSignal.TapAnywhereName));

            Assert.That(_shown, Is.EqualTo(new[] { "a", "b" }));
            Assert.That(completed, Is.EqualTo("intro"));
            Assert.That(_store.IsCompleted("intro"), Is.True);
        }

        [Test]
        public void CompletedTutorial_DoesNotStartAgain()
        {
            _service.Register(Tutorial("intro", LevelOne, Anywhere("a")));
            _service.Raise(LevelOne);
            _service.Raise(new TutorialSignal(TutorialSignal.TapAnywhereName));

            _service.Raise(LevelOne);

            Assert.That(_service.CurrentStep, Is.Null);
            Assert.That(_shown, Is.EqualTo(new[] { "a" }));
        }

        [Test]
        public void Stop_DropsTheTutorialWithoutSavingIt()
        {
            _service.Register(Tutorial("intro", LevelOne, Anywhere("a")));
            _service.Raise(LevelOne);

            _service.Stop();
            _service.Raise(LevelOne);

            Assert.That(_store.IsCompleted("intro"), Is.False);
            Assert.That(_shown, Is.EqualTo(new[] { "a", "a" }));
        }

        [Test]
        public void SecondTutorial_WaitsForTheFirst()
        {
            _service.Register(Tutorial("first", LevelOne, Anywhere("a")));
            _service.Register(Tutorial("tray", new SignalCondition("item.to-tray"), Anywhere("t")));
            _service.Raise(LevelOne);

            _service.Raise(new TutorialSignal("item.to-tray"));
            Assert.That(_service.CurrentStep.TextKey, Is.EqualTo("a"));

            _service.Raise(new TutorialSignal(TutorialSignal.TapAnywhereName));

            Assert.That(_service.CurrentTutorialId, Is.EqualTo("tray"));
            Assert.That(_shown, Is.EqualTo(new[] { "a", "t" }));
        }

        [Test]
        public void Delay_ShowsTheStepLaterAndTimedStepsFinishByTime()
        {
            var delayed = new TutorialStep("0", "a", null, null, TutorialInputPolicy.None, false, 0.5,
                new DelayCondition { seconds = 1.0 });
            _service.Register(Tutorial("timed", LevelOne, delayed));
            _service.Raise(LevelOne);

            Assert.That(_service.CurrentStep, Is.Null);
            _service.Tick(0.5);
            Assert.That(_service.CurrentStep.TextKey, Is.EqualTo("a"));
            _service.Tick(1.0);
            Assert.That(_service.CurrentStep, Is.Null);
            Assert.That(_store.IsCompleted("timed"), Is.True);
        }

        [Test]
        public void Gate_HoldsTheStepUntilItLetsItShow()
        {
            var gate = new Gate();
            _service.AddStepGate(gate);
            _service.Register(Tutorial("intro", LevelOne, Anywhere("a")));

            _service.Raise(LevelOne);
            Assert.That(_service.CurrentStep, Is.Null);
            Assert.That(_service.CurrentTutorialId, Is.EqualTo("intro"));

            gate.Open = true;
            _service.Tick(0.1);
            Assert.That(_service.CurrentStep.TextKey, Is.EqualTo("a"));
        }

        [Test]
        public void Allows_FollowsTheInputPolicy()
        {
            Assert.That(_service.Allows("anything"), Is.True, "No step lets everything through.");
            _service.Register(Tutorial("intro", LevelOne, Tap("a", "item"), Anywhere("b")));
            _service.Raise(LevelOne);

            Assert.That(_service.Allows("item"), Is.True);
            Assert.That(_service.Allows("other"), Is.False);

            _service.Raise(new TutorialSignal(TutorialSignal.TapTargetName, "item"));
            Assert.That(_service.Allows("item"), Is.False, "A blocking step lets nothing through.");
        }

        [Test]
        public void Allows_WhileTheTargetIsMissing_LetsATargetStepThroughOnly()
        {
            _service.Register(Tutorial("intro", LevelOne, Tap("a", "item"), Anywhere("b"), Tap("c", "tray")));
            _service.Raise(LevelOne);

            _service.SetTargetMissing(true);
            Assert.That(_service.Allows("other"), Is.True);
            _service.SetTargetMissing(false);
            Assert.That(_service.Allows("other"), Is.False, "The target is back.");

            _service.SetTargetMissing(true);
            _service.Raise(new TutorialSignal(TutorialSignal.TapTargetName, "item"));
            _service.SetTargetMissing(true);
            Assert.That(_service.Allows("other"), Is.False, "A blocking step stays blocking.");

            _service.Raise(new TutorialSignal(TutorialSignal.TapAnywhereName));
            Assert.That(_service.Allows("other"), Is.False, "Each step starts with its target expected.");
        }

        [Test]
        public void Skip_SavesTheTutorialAsDone()
        {
            _service.Register(Tutorial("intro", LevelOne, Anywhere("a"), Anywhere("b")));
            _service.Raise(LevelOne);

            _service.Skip();

            Assert.That(_service.CurrentStep, Is.Null);
            Assert.That(_store.IsCompleted("intro"), Is.True);
        }

        private sealed class Gate : ITutorialStepGate
        {
            public bool Open;

            public bool CanShow(TutorialDefinition tutorial, TutorialStep step) => Open;
        }

        private static TutorialDefinition Tutorial(string id, TutorialSignal start, params TutorialStep[] steps) =>
            new TutorialDefinition(id, new SignalCondition(start.Name, start.Argument), steps);

        private static TutorialDefinition Tutorial(string id, ITutorialCondition start, params TutorialStep[] steps) =>
            new TutorialDefinition(id, start, steps);

        private static TutorialStep Tap(string text, string target) =>
            new TutorialStep(text, text, target, null, TutorialInputPolicy.TargetOnly, false, 0.0,
                new TapTargetCondition());

        private static TutorialStep Anywhere(string text) =>
            new TutorialStep(text, text, null, null, TutorialInputPolicy.BlockAll, true, 0.0,
                new TapAnywhereCondition());
    }
}
