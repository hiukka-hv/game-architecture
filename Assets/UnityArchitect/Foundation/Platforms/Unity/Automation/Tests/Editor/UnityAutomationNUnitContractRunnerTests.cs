using System.Collections;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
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

        private sealed class PlainNUnitFixture
        {
            [Test]
            public void Execute_WhenCalled_Completes()
            {
            }
        }

        private sealed class UnityLifecycleFixture
        {
            [UnityTest]
            public IEnumerator Execute_WhenCalled_CompletesOverFrames()
            {
                yield break;
            }
        }
    }
}
