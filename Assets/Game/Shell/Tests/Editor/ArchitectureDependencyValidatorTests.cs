using Game.Editor;
using NUnit.Framework;

namespace Game.Tests
{
    public sealed class ArchitectureDependencyValidatorTests
    {
        [TestCase("UnityArchitect.Core", "UnityArchitect.Systems.Save", false)]
        [TestCase("UnityArchitect.Systems.Save", "UnityArchitect.Platforms.Unity.Save", false)]
        [TestCase("UnityArchitect.Platforms.Unity.Scene", "UnityArchitect.GameFlow", false)]
        [TestCase("UnityArchitect.Core", "UnityEngine.CoreModule", false)]
        [TestCase("UnityArchitect.Systems.Save", "UnityEngine.CoreModule", false)]
        [TestCase("UnityArchitect.Game", "UnityArchitect.Game.Editor", false)]
        public void Runtime_WhenBoundaryIsViolated_ReturnsIssue(string source, string reference, bool editorOnly)
        {
            Assert.That(ArchitectureProjectAnalyzer.GetAssemblyBoundaryIssue(source, reference, editorOnly),
                Is.Not.Null);
        }

        [TestCase("UnityArchitect.Systems.Save", "UnityArchitect.Core", false)]
        [TestCase("UnityArchitect.GameFlow", "UnityArchitect.Platforms.Unity.Scene", false)]
        [TestCase("UnityArchitect.Game", "UnityArchitect.GameFlow", false)]
        [TestCase("UnityArchitect.Game.Editor", "UnityArchitect.Platforms.Unity.Scene.Editor", true)]
        public void ValidDependency_ReturnsNoIssue(string source, string reference, bool editorOnly)
        {
            Assert.That(ArchitectureProjectAnalyzer.GetAssemblyBoundaryIssue(source, reference, editorOnly),
                Is.Null);
        }
    }
}
