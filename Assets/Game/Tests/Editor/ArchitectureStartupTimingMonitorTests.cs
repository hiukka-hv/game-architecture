using Game.Editor;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class ArchitectureStartupTimingMonitorTests
    {
        [TestCase("[SceneTiming] addressableScene id=splash stage=complete completed=True loadMs=2411 totalMs=2411", "Scene Load", "splash", 2411)]
        [TestCase("[SceneTiming] sceneRoot name=PersistentSceneRoot completed=True providerMs=102 totalMs=112", "Scene Root", "PersistentSceneRoot", 112)]
        [TestCase("[SceneTiming] sceneOperation id=menu action=activate completed=True totalMs=63", "Scene Operation", "menu/activate", 63)]
        [TestCase("[SplashTiming] step route=load completed=True elapsedMs=2341", "Splash", "load", 2341)]
        public void TryParse_WhenTimingLog_ExtractsDuration(
            string line, string category, string name, int elapsed)
        {
            bool parsed = ArchitectureStartupTimingMonitor.TryParse(line, out var sample);
            Assert.That(parsed, Is.True);
            Assert.That(sample.category, Is.EqualTo(category));
            Assert.That(sample.name, Is.EqualTo(name));
            Assert.That(sample.milliseconds, Is.EqualTo(elapsed));
        }

        [Test]
        public void TryParse_WhenUnsuccessfulOrUnexpected_IgnoresLog()
        {
            Assert.That(ArchitectureStartupTimingMonitor.TryParse(
                "[SceneTiming] sceneRoot name=MenuRoot completed=False totalMs=30", out _), Is.False);
            Assert.That(ArchitectureStartupTimingMonitor.TryParse(
                "Other message completed=True totalMs=30", out _), Is.False);
        }

        [Test]
        public void TryParse_WhenProviderTimePresent_ReadsValue()
        {
            Assert.That(ArchitectureStartupTimingMonitor.TryParse(
                "[SceneTiming] sceneRoot name=PersistentSceneRoot stage=complete completed=True providerMs=120 presentersMs=0 totalMs=128",
                out var sample), Is.True);
            Assert.That(sample.providerMilliseconds, Is.EqualTo(120));
        }
    }
}
