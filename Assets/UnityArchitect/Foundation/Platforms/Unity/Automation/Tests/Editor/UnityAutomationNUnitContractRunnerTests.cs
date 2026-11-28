using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    [Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class UnityAutomationNUnitContractRunnerTests
    {
        [Test]
        public void TryValidateFixtureType_WhenFixtureUsesPlainNUnit_ReturnsTrue()
        {
            bool passed =
                UnityAutomationNUnitContractRunner.TryValidateFixtureType(
                    typeof(PlainNUnitFixture),
                    out string reason);

            Assert.That(passed, Is.True, reason);
        }

        [Test]
        public void TryValidateFixtureType_WhenFixtureUsesUnityTest_ReturnsFalse()
        {
            bool passed =
                UnityAutomationNUnitContractRunner.TryValidateFixtureType(
                    typeof(UnityLifecycleFixture),
                    out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("Unity test attribute"));
        }

        [TestCase(typeof(UnmarkedFixture))]
        [TestCase(typeof(UnmarkedAsyncFixture))]
        [TestCase(typeof(InheritedDeclarationFixture))]
        [TestCase(typeof(WrongDeclarationFixture))]
        [TestCase(typeof(DuplicateDeclarationFixture))]
        [TestCase(typeof(MethodDeclarationFixture))]
        public void TryValidateFixtureType_WhenDirectDeclarationIsInvalid_ReturnsFalse(
            System.Type fixtureType)
        {
            bool passed = UnityAutomationNUnitContractRunner.TryValidateFixtureType(
                fixtureType,
                out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("exactly one direct"));
            Assert.That(reason, Does.Contain("--runner unity-test-runner"));
        }

        [Test]
        public void TryValidateFixtureType_WhenDeclaredFixtureUsesCoroutine_ReturnsFalse()
        {
            bool passed = UnityAutomationNUnitContractRunner.TryValidateFixtureType(
                typeof(DeclaredCoroutineFixture),
                out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("IEnumerator"));
        }

        [Test]
        public void IsWithinFixture_WhenPrefixIsOnlyPartial_ReturnsFalse()
        {
            Assert.That(
                UnityAutomationNUnitContractRunner.IsWithinFixture(
                    "Example.TestsExtra.Member",
                    "Example.Tests"),
                Is.False);
            Assert.That(
                UnityAutomationNUnitContractRunner.IsWithinFixture(
                    "Example.Tests.Member",
                    "Example.Tests"),
                Is.True);
        }

        [Property("UnityArchitect.NUnitContract", "ContextFree")]
        private sealed class PlainNUnitFixture
        {
            [Test]
            public void Execute_WhenCalled_Completes()
            {
            }
        }

        [Property("UnityArchitect.NUnitContract", "ContextFree")]
        private sealed class UnityLifecycleFixture
        {
            [UnityTest]
            public IEnumerator Execute_WhenCalled_CompletesOverFrames()
            {
                yield break;
            }
        }

        private sealed class UnmarkedFixture
        {
            [Test]
            public void Execute_WhenCalled_Completes()
            {
            }
        }

        private sealed class UnmarkedAsyncFixture
        {
            [Test]
            public Task ExecuteAsync_WhenCalled_Completes()
            {
                return Task.CompletedTask;
            }
        }

        [Property("UnityArchitect.NUnitContract", "ContextFree")]
        private abstract class DeclaredBaseFixture
        {
        }

        private sealed class InheritedDeclarationFixture : DeclaredBaseFixture
        {
        }

        [Property("UnityArchitect.NUnitContract", "UnityContext")]
        private sealed class WrongDeclarationFixture
        {
        }

        [Property("UnityArchitect.NUnitContract", "ContextFree")]
        [Property("UnityArchitect.NUnitContract", "ContextFree")]
        private sealed class DuplicateDeclarationFixture
        {
        }

        private sealed class MethodDeclarationFixture
        {
            [Test]
            [Property("UnityArchitect.NUnitContract", "ContextFree")]
            public void Execute_WhenCalled_Completes()
            {
            }
        }

        // Deliberately invalid input for TryValidateFixtureType. Explicit keeps
        // Unity Test Runner from running it as a real (failing) test.
        [Explicit("Sample input for contract-runner validation, not a test.")]
        [Property("UnityArchitect.NUnitContract", "ContextFree")]
        private sealed class DeclaredCoroutineFixture
        {
            [Test]
            public IEnumerator Execute_WhenCalled_CompletesOverFrames()
            {
                yield break;
            }
        }
    }
}
