using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Diagnostics.Tests
{
    public sealed class DebugOverlaySettingsTests
    {
        private readonly Dictionary<DebugOverlay, int?> _saved = new Dictionary<DebugOverlay, int?>();

        [SetUp]
        public void SaveTesterChoices()
        {
            foreach (DebugOverlay overlay in Enum.GetValues(typeof(DebugOverlay)))
            {
                string key = DebugOverlaySettings.KeyOf(overlay);
                _saved[overlay] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : (int?)null;
                PlayerPrefs.DeleteKey(key);
            }
        }

        [TearDown]
        public void RestoreTesterChoices()
        {
            foreach (KeyValuePair<DebugOverlay, int?> pair in _saved)
            {
                string key = DebugOverlaySettings.KeyOf(pair.Key);
                if (pair.Value.HasValue)
                {
                    PlayerPrefs.SetInt(key, pair.Value.Value);
                }
                else
                {
                    PlayerPrefs.DeleteKey(key);
                }
            }

            PlayerPrefs.Save();
        }

        [Test]
        public void New_WithNothingStored_ShowsEveryOverlay()
        {
            var settings = new DebugOverlaySettings();

            foreach (DebugOverlay overlay in Enum.GetValues(typeof(DebugOverlay)))
            {
                Assert.That(settings.IsShown(overlay), Is.True, overlay.ToString());
            }
        }

        [Test]
        public void SetShown_HidingAnOverlay_RaisesChangedOnceAndIsKeptForTheNextLaunch()
        {
            var settings = new DebugOverlaySettings();
            var changed = new List<DebugOverlay>();
            settings.Changed += changed.Add;

            settings.SetShown(DebugOverlay.Fps, false);
            settings.SetShown(DebugOverlay.Fps, false);

            Assert.That(changed, Is.EqualTo(new[] { DebugOverlay.Fps }));
            var nextLaunch = new DebugOverlaySettings();
            Assert.That(nextLaunch.IsShown(DebugOverlay.Fps), Is.False);
            Assert.That(nextLaunch.IsShown(DebugOverlay.Logs), Is.True);
        }

        [Test]
        public void GameUi_HiddenByATestBuild_StillShowsInABuildWithoutDebug()
        {
            new DebugOverlaySettings().SetShown(DebugOverlay.GameUi, false);

            Assert.That(new DebugOverlaySettings(isDebugEnabled: true).IsShown(DebugOverlay.GameUi), Is.False);
            Assert.That(new DebugOverlaySettings(isDebugEnabled: false).IsShown(DebugOverlay.GameUi), Is.True);
        }
    }
}
