using Game.Gameplay;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    public sealed class LevelScreenFrameTests
    {
        private static readonly Rect Design = new Rect(-2.8125f, -5f, 5.625f, 10f);

        [Test]
        public void Fit_OnTheDesignScreen_ShowsExactlyTheFrame()
        {
            Vector2 fit = LevelScreenFrame.Fit(Design, new Vector2Int(1080, 1920), new Rect(0, 0, 1080, 1920));

            Assert.That(fit.x, Is.EqualTo(5f).Within(0.0001f));
            Assert.That(fit.y, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void Fit_OnALongPhone_KeepsTheWidthAndCentresTheFrame()
        {
            Vector2 fit = LevelScreenFrame.Fit(Design, new Vector2Int(1179, 2556), new Rect(0, 0, 1179, 2556));

            Assert.That(fit.x * 2f * 1179f / 2556f, Is.EqualTo(5.625f).Within(0.0001f));
            Assert.That(fit.y, Is.EqualTo(0f).Within(0.0001f));
        }

        [Test]
        public void Fit_OnATablet_KeepsTheHeight()
        {
            Vector2 fit = LevelScreenFrame.Fit(Design, new Vector2Int(1536, 2048), new Rect(0, 0, 1536, 2048));

            Assert.That(fit.x, Is.EqualTo(5f).Within(0.0001f));
        }

        [Test]
        public void Fit_WithANotch_KeepsTheFrameBelowTheSafeTop()
        {
            var screen = new Vector2Int(1080, 1920);
            Vector2 fit = LevelScreenFrame.Fit(Design, screen, new Rect(0, 0, 1080, 1800));
            float safeTop = fit.y + fit.x - 120f / 1920f * fit.x * 2f;

            Assert.That(safeTop, Is.GreaterThanOrEqualTo(Design.yMax - 0.0001f));
            Assert.That(fit.y - fit.x, Is.LessThanOrEqualTo(Design.yMin + 0.0001f));
        }
    }
}
