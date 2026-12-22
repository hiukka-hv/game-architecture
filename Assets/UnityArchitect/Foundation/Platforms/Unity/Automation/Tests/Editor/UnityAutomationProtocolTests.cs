using System;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationProtocolTests
    {
        [Test]
        public void TryValidateRequest_WhenCompileRequestIsCurrent_ReturnsTrue()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CompileOperation,
                null,
                utcNow);

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.True, reason);
        }

        [Test]
        public void TryValidateRequest_WhenRequestExpired_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CompileOperation,
                null,
                utcNow.AddMinutes(-2d),
                5);

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("expired"));
        }

        [Test]
        public void TryValidateRequest_WhenTestModeIsMissing_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.TestOperation,
                null,
                utcNow);

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("Edit Mode"));
        }

        [Test]
        public void TryValidateRequest_WhenRunnerIsMissing_UsesUnityDefault()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.TestOperation,
                UnityAutomationProtocol.EditMode,
                utcNow,
                testNames: new[] { "Example.Tests" });

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.True, reason);
            Assert.That(request.TestRunner, Is.EqualTo(UnityAutomationProtocol.UnityTestRunner));
        }

        [Test]
        public void TryValidateRequest_WhenNUnitRunnerHasFixture_ReturnsTrue()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.TestOperation,
                UnityAutomationProtocol.EditMode,
                utcNow,
                testNames: new[] { "Example.Tests" },
                testRunner: UnityAutomationProtocol.NUnitContractRunner);

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.True, reason);
        }

        [Test]
        public void TryValidateRequest_WhenNUnitRunnerHasNoFixture_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.TestOperation,
                UnityAutomationProtocol.EditMode,
                utcNow,
                testRunner: UnityAutomationProtocol.NUnitContractRunner);

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("exact fixture"));
        }

        [Test]
        public void TryValidateRequest_WhenAssemblyIsDuplicated_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CompileOperation,
                null,
                utcNow,
                requiredAssemblies: new[] { "Tests", "Tests" });

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("Duplicate required assembly"));
        }

        [Test]
        public void TryValidateRequest_WhenSourceHashDoesNotMatch_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CompileOperation,
                null,
                utcNow,
                sourceHash: new string('0', 64));

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("does not match"));
        }

        [Test]
        public void TryValidateRequest_WhenCommandIsNamed_ReturnsTrue()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CommandOperation, null, utcNow, commandName: "prefab.render");

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.True, reason);
            Assert.That(request.CommandArguments, Is.EqualTo("{}"));
        }

        [TestCase(null)]
        [TestCase("Prefab.Render")]
        [TestCase("prefab..render")]
        [TestCase(".render")]
        public void TryValidateRequest_WhenCommandNameIsInvalid_ReturnsFalse(string commandName)
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CommandOperation, null, utcNow, commandName: commandName);

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("command name"));
        }

        [Test]
        public void TryValidateRequest_WhenCompileNamesACommand_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CompileOperation, null, utcNow, commandName: "prefab.render");

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("Only command requests"));
        }

        [Test]
        public void TryValidateRequest_WhenCommandNamesTests_ReturnsFalse()
        {
            DateTime utcNow = DateTime.UtcNow;
            UnityAutomationProtocol.Request request = CreateRequest(
                UnityAutomationProtocol.CommandOperation, null, utcNow, testNames: new[] { "A" },
                commandName: "prefab.render");

            bool passed = UnityAutomationProtocol.TryValidateRequest(request, utcNow, out string reason);

            Assert.That(passed, Is.False);
            Assert.That(reason, Does.Contain("must not name tests"));
        }

        private static UnityAutomationProtocol.Request CreateRequest(
            string operation,
            string testMode,
            DateTime requestedUtc,
            int timeoutSeconds = 60,
            string[] requiredAssemblies = null,
            string sourceHash = null,
            string[] testNames = null,
            string testRunner = null,
            string commandName = null)
        {
            UnityAutomationProtocol.SourceEntry[] entries =
            {
                new UnityAutomationProtocol.SourceEntry("Assets/Example.cs", true, new string('a', 64))
            };

            return new UnityAutomationProtocol.Request(
                "0123456789abcdef0123456789abcdef",
                operation,
                sourceHash ??
                UnityAutomationSourceSnapshot.ComputeAggregateHash(entries),
                entries,
                requiredAssemblies ?? new[] { "Tests" },
                testMode,
                testNames ?? Array.Empty<string>(),
                timeoutSeconds,
                UnityAutomationProtocol.UtcTimestamp(requestedUtc),
                testRunner,
                commandName);
        }
    }
}
