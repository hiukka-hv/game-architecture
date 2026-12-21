using System.Threading.Tasks;
using Game.GameDebug;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests.GameDebug
{
    public sealed class GameDebugShortcutTests
    {
        [Test]
        public void Shortcuts_AddedByAScene_GoAwayWhenItCloses()
        {
            var shortcuts = new GameDebugShortcuts();
            var next = new GameDebugShortcut("Next", _ => Task.CompletedTask);

            using (shortcuts.Add(new[] { next }))
            {
                Assert.That(shortcuts.Current, Is.EqualTo(new[] { next }));
            }

            Assert.That(shortcuts.Current, Is.Empty);
            Assert.That(shortcuts.Version, Is.EqualTo(2));
        }

        [Test]
        public void Bar_ShowsOneButtonPerShortcut_AndHidesThoseThatDoNotApply()
        {
            var shortcuts = new GameDebugShortcuts();
            bool backApplies = false;
            var canvas = new GameObject("Canvas", typeof(RectTransform));
            try
            {
                shortcuts.Add(new[]
                {
                    new GameDebugShortcut("Back", _ => Task.CompletedTask, () => backApplies),
                    new GameDebugShortcut("Next", _ => Task.CompletedTask),
                });
                GameDebugShortcutBar bar = GameDebugShortcutBar.Create(canvas.transform, shortcuts, null);

                Button[] buttons = bar.GetComponentsInChildren<Button>(true);
                Assert.That(bar.ButtonCount, Is.EqualTo(2));
                Assert.That(buttons[0].gameObject.activeSelf, Is.False);
                Assert.That(buttons[1].gameObject.activeSelf, Is.True);

                backApplies = true;
                bar.Refresh();
                Assert.That(buttons[0].gameObject.activeSelf, Is.True);
                var rect = (RectTransform)bar.transform;
                Assert.That(rect.anchorMin, Is.EqualTo(new Vector2(0f, 0.5f)), "on the left edge, half way up");
                Assert.That(rect.sizeDelta.y, Is.GreaterThan(rect.sizeDelta.x), "the buttons are stacked");
            }
            finally
            {
                Object.DestroyImmediate(canvas);
            }
        }

        [Test]
        public void Bar_WhileTheShortcutsOverlayIsHidden_ShowsNoButton()
        {
            var overlays = new DebugOverlaySettings();
            bool saved = overlays.IsShown(DebugOverlay.Shortcuts);
            var shortcuts = new GameDebugShortcuts();
            var canvas = new GameObject("Canvas", typeof(RectTransform));
            try
            {
                shortcuts.Add(new[] { new GameDebugShortcut("Next", _ => Task.CompletedTask) });
                GameDebugShortcutBar bar = GameDebugShortcutBar.Create(canvas.transform, shortcuts, null, overlays);
                Button next = bar.GetComponentInChildren<Button>(true);

                overlays.SetShown(DebugOverlay.Shortcuts, false);
                bar.Refresh();
                Assert.That(next.gameObject.activeSelf, Is.False);

                overlays.SetShown(DebugOverlay.Shortcuts, true);
                bar.Refresh();
                Assert.That(next.gameObject.activeSelf, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                overlays.SetShown(DebugOverlay.Shortcuts, saved);
            }
        }
    }
}
