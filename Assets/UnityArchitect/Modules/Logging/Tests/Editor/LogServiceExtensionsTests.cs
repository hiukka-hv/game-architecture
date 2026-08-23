using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging.Tests
{
    [TestFixture]
    public sealed class LogServiceExtensionsTests
    {
        [Test]
        public void For_WhenTypeProvided_UsesTypeNameAsSource()
        {
            RecordingLogService logging = new RecordingLogService();

            ILogService scoped =
                logging.For<LogServiceExtensionsTests>();

            Assert.That(scoped, Is.SameAs(logging));
            Assert.That(
                logging.LastSource,
                Is.EqualTo(nameof(LogServiceExtensionsTests)));
        }

        [Test]
        public void LevelMethods_WhenCalled_ForwardExpectedLevels()
        {
            RecordingLogService logging = new RecordingLogService();

            logging.Trace("trace");
            logging.Debug("debug");
            logging.Information("information");
            logging.Warning("warning");
            logging.Error("error");
            logging.Critical("critical");

            Assert.That(
                logging.Levels,
                Is.EqualTo(
                    new[]
                    {
                        LogLevel.Trace,
                        LogLevel.Debug,
                        LogLevel.Information,
                        LogLevel.Warning,
                        LogLevel.Error,
                        LogLevel.Critical
                    }));
        }

        [TestCase(LogLevel.Warning)]
        [TestCase(LogLevel.Error)]
        [TestCase(LogLevel.Critical)]
        public void ExceptionMethods_WhenCalled_ForwardException(
            LogLevel level)
        {
            RecordingLogService logging = new RecordingLogService();
            InvalidOperationException exception =
                new InvalidOperationException("failure");

            if (level == LogLevel.Warning)
            {
                logging.Warning("message", exception);
            }
            else if (level == LogLevel.Error)
            {
                logging.Error("message", exception);
            }
            else
            {
                logging.Critical("message", exception);
            }

            Assert.That(logging.LastException, Is.SameAs(exception));
            Assert.That(logging.Levels, Is.EqualTo(new[] { level }));
        }

        [Test]
        public void Information_WhenServiceIsNull_ThrowsArgumentNullException()
        {
            ILogService logging = null;

            Assert.Throws<ArgumentNullException>(
                () => logging.Information("message"));
        }

        private sealed class RecordingLogService : ILogService
        {
            public List<LogLevel> Levels { get; } =
                new List<LogLevel>();

            public string LastSource { get; private set; }
            public Exception LastException { get; private set; }

            public ILogService ForSource(string source)
            {
                LastSource = source;
                return this;
            }

            public bool IsEnabled(LogLevel level)
            {
                return true;
            }

            public void Log(
                LogLevel level,
                string message)
            {
                Levels.Add(level);
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                Levels.Add(level);
                LastException = exception;
            }
        }
    }
}
