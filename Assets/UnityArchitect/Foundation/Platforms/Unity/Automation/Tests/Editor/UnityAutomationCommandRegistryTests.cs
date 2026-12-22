using System;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Automation.Editor.Tests
{
    public sealed class UnityAutomationCommandRegistryTests
    {
        [Test]
        public void Names_AcceptsEveryCommandOfTheProject()
        {
            Assert.That(UnityAutomationCommandRegistry.Names(), Has.Member("asset.create").And.Member("asset.set")
                .And.Member("asset.move"));
        }

        [Test]
        public void Collect_WhenNamesAreUnique_MapsEachName()
        {
            var commands = UnityAutomationCommandRegistry.Collect(new[] { typeof(FirstCommand), typeof(OtherCommand) });

            Assert.That(commands["test.first"], Is.EqualTo(typeof(FirstCommand)));
            Assert.That(commands["test.other"], Is.EqualTo(typeof(OtherCommand)));
        }

        [Test]
        public void Collect_WhenTwoCommandsShareAName_Throws()
        {
            var error = Assert.Throws<InvalidOperationException>(
                () => UnityAutomationCommandRegistry.Collect(new[] { typeof(FirstCommand), typeof(SameNameCommand) }));

            Assert.That(error.Message, Does.Contain("share the name 'test.first'"));
        }

        [Test]
        public void Collect_WhenNameIsInvalid_Throws()
        {
            var error = Assert.Throws<InvalidOperationException>(
                () => UnityAutomationCommandRegistry.Collect(new[] { typeof(BadNameCommand) }));

            Assert.That(error.Message, Does.Contain("invalid name"));
        }

        [Test]
        public void Collect_SkipsAbstractCommands()
        {
            var commands = UnityAutomationCommandRegistry.Collect(new[] { typeof(AbstractCommand) });

            Assert.That(commands, Is.Empty);
        }

        [Test]
        public void CommandResult_RequiresAMessageAndDefaultsOutput()
        {
            UnityAutomationCommandResult result = UnityAutomationCommandResult.Pass("done");

            Assert.That(result.Passed, Is.True);
            Assert.That(result.OutputJson, Is.EqualTo("{}"));
            Assert.Throws<ArgumentException>(() => UnityAutomationCommandResult.Fail(" "));
        }

        private static UnityAutomationCommandResult Ok => UnityAutomationCommandResult.Pass("ok");

        private sealed class FirstCommand : IUnityAutomationCommand
        {
            public string Name => "test.first";

            public UnityAutomationCommandResult Execute(string argumentsJson) => Ok;
        }

        private sealed class OtherCommand : IUnityAutomationCommand
        {
            public string Name => "test.other";

            public UnityAutomationCommandResult Execute(string argumentsJson) => Ok;
        }

        private sealed class SameNameCommand : IUnityAutomationCommand
        {
            public string Name => "test.first";

            public UnityAutomationCommandResult Execute(string argumentsJson) => Ok;
        }

        private sealed class BadNameCommand : IUnityAutomationCommand
        {
            public string Name => "Test Command";

            public UnityAutomationCommandResult Execute(string argumentsJson) => Ok;
        }

        private abstract class AbstractCommand : IUnityAutomationCommand
        {
            public string Name => "test.abstract";

            public abstract UnityAutomationCommandResult Execute(string argumentsJson);
        }
    }
}
