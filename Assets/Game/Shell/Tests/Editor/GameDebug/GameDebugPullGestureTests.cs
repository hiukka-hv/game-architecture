using System.Collections.Generic;
using System.Threading.Tasks;
using Game.GameDebug;
using NUnit.Framework;
using UnityArchitect.Core.Diagnostics;

namespace Game.Tests.GameDebug
{
    public sealed class GameDebugPullGestureTests
    {
        [Test]
        public void Closed_StartsOnlyAtTheTopEdge_AndFollowsTheFinger()
        {
            var gesture = new GameDebugPullGesture();

            Assert.That(gesture.TryBegin(0.5f, false, 0f), Is.False);
            Assert.That(gesture.TryBegin(0.02f, false, 0f), Is.True);
            gesture.Move(0.22f, 1f);

            Assert.That(gesture.Progress, Is.EqualTo(0.2f).Within(0.001f));
            Assert.That(gesture.End(), Is.False, "a slow, short pull snaps back");
        }

        [Test]
        public void Closed_OpensPastTheThresholdOrOnAFlick()
        {
            var slow = new GameDebugPullGesture();
            slow.TryBegin(0f, false, 0f);
            slow.Move(0.4f, 2f);
            Assert.That(slow.End(), Is.True);

            var flick = new GameDebugPullGesture();
            flick.TryBegin(0f, false, 0f);
            flick.Move(0.1f, 0.05f);
            Assert.That(flick.End(), Is.True);
        }

        [Test]
        public void Open_OnlyADragUpOnTheHandleCloses()
        {
            var gesture = new GameDebugPullGesture();

            Assert.That(gesture.TryBegin(0.97f, true, 0f), Is.False, "a scroll that starts at the bottom keeps it open");
            Assert.That(gesture.TryBegin(0.6f, true, 0f, onHandle: true), Is.True);
            gesture.Move(0.1f, 0.1f);

            Assert.That(gesture.Progress, Is.LessThan(1f));
            Assert.That(gesture.End(), Is.False);
        }

        [Test]
        public void SceneSections_AreHandedOverAndTakenBack()
        {
            var sections = new GameDebugSceneSections();
            var level = new Section();

            using (sections.Add(new IGameDebugSection[] { level, null }))
            {
                Assert.That(sections.Current, Is.EqualTo(new List<IGameDebugSection> { level }));
            }

            Assert.That(sections.Current, Is.Empty);
        }

        private sealed class Section : IGameDebugSection
        {
            public int Order => 0;

            public DebugPage CreatePage() =>
                new DebugPageBuilder("level", "Level").Button("Win", _ => Task.CompletedTask).Build();
        }
    }
}
