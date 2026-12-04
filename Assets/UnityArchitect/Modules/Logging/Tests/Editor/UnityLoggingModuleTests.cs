using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Async;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Logging.Tests
{
    [TestFixture]
    public sealed class UnityLoggingModuleTests
    {
        private Action<Exception> _previousReporter;

        [SetUp]
        public void CaptureReporter()
        {
            _previousReporter = SafeEventInvoker.DefaultErrorReporter;
        }

        [TearDown]
        public void RestoreReporter()
        {
            SafeEventInvoker.DefaultErrorReporter = _previousReporter;
        }

        [Test]
        public void Build_OutsidePlayMode_LeavesTheGlobalReporterUntouched()
        {
            SafeEventInvoker.DefaultErrorReporter = null;

            using (BuildApplication())
            {
                Assert.That(SafeEventInvoker.DefaultErrorReporter, Is.Null);
            }
        }

        [Test]
        public void ObserverReporter_WhenAttached_ReportsThroughTheLogService()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging = application.Services.GetRequiredService<ILogService>();
                UnityLoggingModule.ReportObserverFailuresTo(logging.ForSource("Events"));

                LogAssert.Expect(
                    LogType.Error,
                    new Regex(
                        @"\[UA\]\[Events\]\[ERROR\] An event observer failed\.\s+" +
                        @"System\.InvalidOperationException: observer"));

                RaiseFailingEvent();
            }
        }

        [Test]
        public void ObserverReporter_WhenErrorLevelIsDisabled_StillReportsTheFailure()
        {
            LogConfig config = ScriptableObject.CreateInstance<LogConfig>();

            try
            {
                LogConfigTests.SynchronizeLevels(config);
                SerializedObject serialized = new SerializedObject(config);
                LogConfigTests.FindLevel(serialized, LogLevel.Error).FindPropertyRelative("enabled").boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                using (IApplication application = BuildApplication(config))
                {
                    UnityLoggingModule.ReportObserverFailuresTo(application.Services.GetRequiredService<ILogService>());
                    LogAssert.Expect(LogType.Exception, "InvalidOperationException: observer");

                    RaiseFailingEvent();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Build_WhenModuleHasNoConfig_RegistersEnabledService()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging =
                    application.Services
                        .GetRequiredService<ILogService>();

                Assert.That(logging, Is.Not.Null);
                Assert.That(logging.IsEnabled(LogLevel.Trace), Is.True);
            }
        }

        [Test]
        public void LevelMethods_WhenCalled_RouteToNativeUnitySeverity()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging =
                    application.Services
                        .GetRequiredService<ILogService>();

                LogAssert.Expect(LogType.Log, "[UA][INFORMATION] information");
                LogAssert.Expect(LogType.Warning, "[UA][WARNING] warning");
                LogAssert.Expect(LogType.Error, "[UA][ERROR] error");

                logging.Information("information");
                logging.Warning("warning");
                logging.Error("error");
            }
        }

        [Test]
        public void ForSource_WhenSourceChanges_UsesLatestSanitizedSource()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging =
                    application.Services
                        .GetRequiredService<ILogService>();
                ILogService scoped =
                    logging
                        .ForSource("First")
                        .ForSource(" [Settings] ");

                LogAssert.Expect(LogType.Warning, "[UA][Settings][WARNING] warning");

                scoped.Warning("warning");
            }
        }

        [Test]
        public void ForSource_WhenSourceIsEmpty_ReturnsToUnscopedOutput()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging =
                    application.Services
                        .GetRequiredService<ILogService>()
                        .ForSource("Temporary")
                        .ForSource("[]");

                LogAssert.Expect(LogType.Error, "[UA][ERROR] error");

                logging.Error("error");
            }
        }

        [Test]
        public void Error_WhenExceptionProvided_IncludesFullException()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging =
                    application.Services
                        .GetRequiredService<ILogService>();
                InvalidOperationException exception =
                    new InvalidOperationException("failure");

                LogAssert.Expect(
                    LogType.Error,
                    new Regex(
                        @"\[UA\]\[ERROR\] operation failed\s+" +
                        @"System\.InvalidOperationException: failure"));

                logging.Error("operation failed", exception);
            }
        }

        [Test]
        public void Log_WhenLevelIsDisabled_DoesNotWriteToUnity()
        {
            LogConfig config =
                ScriptableObject.CreateInstance<LogConfig>();

            try
            {
                LogConfigTests.SynchronizeLevels(config);
                SerializedObject serialized =
                    new SerializedObject(config);
                LogConfigTests
                    .FindLevel(serialized, LogLevel.Warning)
                    .FindPropertyRelative("enabled")
                    .boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                using (IApplication application =
                       BuildApplication(config))
                {
                    ILogService logging =
                        application.Services
                            .GetRequiredService<ILogService>();

                    logging.Warning("disabled warning");
                    LogAssert.NoUnexpectedReceived();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Log_WhenConfigChangesAfterBuild_PreservesStartupSnapshot()
        {
            LogConfig config =
                ScriptableObject.CreateInstance<LogConfig>();

            try
            {
                LogConfigTests.SynchronizeLevels(config);
                SerializedObject serialized =
                    new SerializedObject(config);
                serialized
                    .FindProperty("enableEditorColors")
                    .boolValue = false;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                using (IApplication application =
                       BuildApplication(config))
                {
                    serialized.Update();
                    LogConfigTests
                        .FindLevel(serialized, LogLevel.Warning)
                        .FindPropertyRelative("enabled")
                        .boolValue = false;
                    serialized.ApplyModifiedPropertiesWithoutUndo();

                    ILogService logging =
                        application.Services
                            .GetRequiredService<ILogService>();

                    LogAssert.Expect(LogType.Warning, "[UA][WARNING] startup snapshot");

                    logging.Warning("startup snapshot");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Log_WhenLevelIsUndefined_ThrowsArgumentOutOfRangeException()
        {
            using (IApplication application = BuildApplication())
            {
                ILogService logging =
                    application.Services
                        .GetRequiredService<ILogService>();

                Assert.Throws<ArgumentOutOfRangeException>(() => logging.Log( (LogLevel)int.MaxValue, "invalid"));
            }
        }

        private static void RaiseFailingEvent()
        {
            Action<int> handlers = _ => throw new InvalidOperationException("observer");
            SafeEventInvoker.InvokeSafely(handlers, 0);
        }

        private static IApplication BuildApplication(LogConfig config = null)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(config == null ? new UnityLoggingModule() : new UnityLoggingModule(config));
            return builder.Build();
        }
    }
}
