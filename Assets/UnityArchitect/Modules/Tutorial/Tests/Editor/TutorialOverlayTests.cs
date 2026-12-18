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
    }
}
