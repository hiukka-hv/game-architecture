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

        [TestCase("[SceneTiming] sceneOperation action=activate completed=True totalMs=63")]
        [TestCase("[SceneTiming] sceneOperation id=menu completed=True totalMs=63")]
        [TestCase("[SceneTiming] sceneOperation id= action=activate completed=True totalMs=63")]
        [TestCase("[SceneTiming] sceneRoot completed=True totalMs=30")]
        [TestCase("[SceneTiming] addressableScene completed=True loadMs=30")]
        [TestCase("[SplashTiming] step completed=True elapsedMs=30")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot completed=TrueExtra totalMs=30")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot uncompleted=True totalMs=30")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot completed=False completed=True totalMs=30")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot completed=True totalMs=-1")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot completed=True totalMs=2147483648")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot completed=True totalMs=invalid")]
        [TestCase("[SceneTiming] sceneRoot name=MenuRoot completed=True providerMs=invalid totalMs=30")]
        public void TryParse_WhenRequiredTokenIsInvalid_RejectsSample(string line)
        {
            Assert.That(ArchitectureStartupTimingMonitor.TryParse(line, out var sample), Is.False);
            Assert.That(sample, Is.Null);
        }

        [TestCase("Plain", "Plain")]
        [TestCase("", "")]
        [TestCase(null, "")]
        [TestCase("A,B", "\"A,B\"")]
        [TestCase("A\"B", "\"A\"\"B\"")]
        [TestCase("A\nB", "\"A\nB\"")]
        [TestCase("A\rB", "\"A\rB\"")]
        public void EscapeCsv_WhenFieldContainsSpecialCharacters_PreservesValue(string input, string expected)
        {
            Assert.That(ArchitectureStartupTimingMonitor.EscapeCsv(input), Is.EqualTo(expected));
        }

        [Test]
        public void BuildReport_WhenFieldsContainCsvDelimiters_EscapesSampleColumns()
        {
            ArchitectureStartupTimingReport report = new ArchitectureStartupTimingReport();
            report.samples.Add(new ArchitectureStartupTimingSample
            {
                category = "Scene,Root",
                name = "Menu\"Root",
                milliseconds = 30,
                providerMilliseconds = 12
            });

            string text = ArchitectureStartupTimingMonitor.BuildReport(report);
            Assert.That(text, Does.Contain("\"Scene,Root\",\"Menu\"\"Root\",30,12"));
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
