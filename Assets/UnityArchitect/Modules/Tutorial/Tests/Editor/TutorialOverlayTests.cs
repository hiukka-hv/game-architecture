using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Tutorial.Tests
{
    public sealed class TutorialOverlayTests
    {
        private static readonly Vector2 Bubble = new Vector2(10f, 20f);
        private static readonly Vector2 Offset = new Vector2(130f, -190f);

        [Test]
        public void Mascot_WithoutATarget_KeepsItsOffset()
        {
            Assert.That(TutorialOverlay.MascotPosition(Bubble, Offset, false, false), Is.EqualTo(new Vector2(140f, -170f)));
        }

        [Test]
        public void Mascot_WithATargetBelowTheBubble_SitsAboveTheBubble()
        {
            Assert.That(TutorialOverlay.MascotPosition(Bubble, Offset, true, true), Is.EqualTo(new Vector2(140f, 210f)));
        }

        [Test]
        public void Mascot_WithATargetAboveTheBubble_SitsBelowTheBubble()
        {
            Assert.That(TutorialOverlay.MascotPosition(Bubble, new Vector2(130f, 190f), true, false),
                Is.EqualTo(new Vector2(140f, -170f)));
        }

        [Test]
        public void MascotBesideTail_KeepsItsOffsetOnTheTailSide()
        {
            Assert.That(TutorialOverlay.MascotBesideTail(Bubble, Offset, false), Is.EqualTo(new Vector2(140f, -170f)));
        }

        [Test]
        public void MascotBesideTail_WithTheBubbleFlipped_MirrorsTheVerticalPart()
        {
            Assert.That(TutorialOverlay.MascotBesideTail(Bubble, Offset, true), Is.EqualTo(new Vector2(140f, 210f)));
        }

        [TestCase(-150f, -50f, Description = "under the target")]
        [TestCase(-900f, -220f, Description = "stops before the round corner")]
        [TestCase(900f, 220f)]
        public void TailOffset_FollowsTheTargetInsideTheBubble(float targetX, float expected)
        {
            Assert.That(TutorialOverlay.TailOffset(targetX, -100f, 600f, 80f), Is.EqualTo(expected));
        }

        [TestCase(0f, 335f, Description = "clear where it is")]
        [TestCase(240f, -95f, Description = "off the screen on the right: goes left")]
        public void ClearSide_KeepsTheMascotOnScreen(float bubbleX, float expected)
        {
            var area = new Rect(-540f, -960f, 1080f, 1920f);
            Vector2 position = TutorialOverlay.ClearSide(new Vector2(bubbleX + 335f, 0f), bubbleX,
                new Vector2(200f, 200f), area, new Rect(bubbleX, -200f, 60f, 60f), new Rect(bubbleX, -400f, 90f, 90f));
            Assert.That(position.x, Is.EqualTo(expected));
        }

        [Test]
        public void ClearSide_LeavesTheTailUncovered()
        {
            var area = new Rect(-540f, -960f, 1080f, 1920f);
            Vector2 position = TutorialOverlay.ClearSide(new Vector2(300f, 0f), 0f, new Vector2(200f, 200f), area,
                new Rect(190f, -40f, 60f, 60f), new Rect(190f, -300f, 90f, 90f));
            Assert.That(position.x, Is.EqualTo(-300f));
        }
    }
}
