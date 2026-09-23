using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnitySceneRootTests
    {
        private static readonly FieldInfo LifecycleParticipantsField =
            typeof(UnitySceneRoot).GetField(
                "lifecycleParticipants",
                BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public async Task InitializeAsync_WhenParticipantFails_CleansAttemptedParticipantsInReverseOrder()
        {
            List<string> calls = new List<string>();
            InvalidOperationException initializationFailure =
                new InvalidOperationException("initialization failed");
            InvalidOperationException failingCleanupFailure =
                new InvalidOperationException("failing cleanup failed");
            InvalidOperationException firstCleanupFailure =
                new InvalidOperationException("first cleanup failed");
            GameObject rootObject = new GameObject("SceneRootTest");
            UnitySceneRoot root = rootObject.AddComponent<UnitySceneRoot>();
            StubParticipant first = rootObject.AddComponent<StubParticipant>();
            StubParticipant middle = rootObject.AddComponent<StubParticipant>();
            StubParticipant failing = rootObject.AddComponent<StubParticipant>();

            first.Configure("first", calls, null, firstCleanupFailure);
            middle.Configure("middle", calls);
            failing.Configure(
                "failing",
                calls,
                initializationFailure,
                failingCleanupFailure);

            Assert.That(LifecycleParticipantsField, Is.Not.Null);
            LifecycleParticipantsField.SetValue(
                root,
                new MonoBehaviour[] { first, middle, failing });

            IApplication application = BuildApplication();

            try
            {
                AggregateException caught = null;

                try
                {
                    await root.InitializeAsync(application.Services);
                }
                catch (AggregateException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(
                    caught.InnerExceptions,
                    Is.EqualTo(
                        new Exception[]
                        {
                            initializationFailure,
                            failingCleanupFailure,
                            firstCleanupFailure
                        }));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:first",
                            "initialize:middle",
                            "initialize:failing",
                            "dispose:failing",
                            "dispose:middle",
                            "dispose:first"
                        }));
                Assert.That(first.DisposeCount, Is.EqualTo(1));
                Assert.That(middle.DisposeCount, Is.EqualTo(1));
                Assert.That(failing.DisposeCount, Is.EqualTo(1));
            }
            finally
            {
                await root.ShutdownAsync();
                Assert.That(first.DisposeAttemptCount, Is.EqualTo(1));
                Assert.That(middle.DisposeAttemptCount, Is.EqualTo(1));
                Assert.That(failing.DisposeAttemptCount, Is.EqualTo(1));
                await application.ShutdownAsync();
                application.Dispose();
                UnityEngine.Object.DestroyImmediate(rootObject);
            }
        }

        [Test]
        public async Task EnterAsync_WhenParticipantFails_RollsBackAttemptedParticipantsInReverseOrder()
        {
            List<string> calls = new List<string>();
            InvalidOperationException enterFailure =
                new InvalidOperationException("enter failed");
            InvalidOperationException failingRollbackFailure =
                new InvalidOperationException("failing rollback failed");
            InvalidOperationException firstRollbackFailure =
                new InvalidOperationException("first rollback failed");
            GameObject rootObject = new GameObject("SceneRootEnterTest");
            UnitySceneRoot root = rootObject.AddComponent<UnitySceneRoot>();
            StubParticipant first = rootObject.AddComponent<StubParticipant>();
            StubParticipant middle = rootObject.AddComponent<StubParticipant>();
            StubParticipant failing = rootObject.AddComponent<StubParticipant>();

            first.Configure(
                "first",
                calls,
                exitException: firstRollbackFailure);
            middle.Configure("middle", calls);
            failing.Configure(
                "failing",
                calls,
                enterException: enterFailure,
                exitException: failingRollbackFailure);

            LifecycleParticipantsField.SetValue(
                root,
                new MonoBehaviour[] { first, middle, failing });

            IApplication application = BuildApplication();

            try
            {
                await root.InitializeAsync(application.Services);
                calls.Clear();
                AggregateException caught = null;

                try
                {
                    await root.EnterAsync();
                }
                catch (AggregateException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(
                    caught.InnerExceptions,
                    Is.EqualTo(
                        new Exception[]
                        {
                            enterFailure,
                            failingRollbackFailure,
                            firstRollbackFailure
                        }));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:first",
                            "enter:middle",
                            "enter:failing",
                            "exit:failing",
                            "exit:middle",
                            "exit:first"
                        }));

                await root.ExitAsync();

                Assert.That(first.ExitCount, Is.EqualTo(1));
                Assert.That(middle.ExitCount, Is.EqualTo(1));
                Assert.That(failing.ExitCount, Is.EqualTo(1));
                Assert.That(root.IsEntered, Is.False);
            }
            finally
            {
                await root.ShutdownAsync();
                await application.ShutdownAsync();
                application.Dispose();
                UnityEngine.Object.DestroyImmediate(rootObject);
            }
        }

        [Test]
        public async Task EnterAsync_AfterFailedAttempt_AllowsRetryAndExactOnceExit()
        {
            List<string> calls = new List<string>();
            InvalidOperationException enterFailure =
                new InvalidOperationException("enter failed");
            GameObject rootObject = new GameObject("SceneRootEnterRetryTest");
            UnitySceneRoot root = rootObject.AddComponent<UnitySceneRoot>();
            StubParticipant first = rootObject.AddComponent<StubParticipant>();
            StubParticipant failing = rootObject.AddComponent<StubParticipant>();

            first.Configure("first", calls);
            failing.Configure(
                "failing",
                calls,
                enterException: enterFailure);
            LifecycleParticipantsField.SetValue(
                root,
                new MonoBehaviour[] { first, failing });

            IApplication application = BuildApplication();

            try
            {
                await root.InitializeAsync(application.Services);
                calls.Clear();

                InvalidOperationException caught = null;

                try
                {
                    await root.EnterAsync();
                }
                catch (InvalidOperationException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.SameAs(enterFailure));

                failing.Configure("failing", calls);

                await root.EnterAsync();
                await root.ExitAsync();
                await root.ExitAsync();

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:first",
                            "enter:failing",
                            "exit:failing",
                            "exit:first",
                            "enter:first",
                            "enter:failing",
                            "exit:failing",
                            "exit:first"
                        }));
                Assert.That(first.EnterCount, Is.EqualTo(2));
                Assert.That(failing.EnterCount, Is.EqualTo(2));
                Assert.That(first.ExitCount, Is.EqualTo(2));
                Assert.That(failing.ExitCount, Is.EqualTo(2));
            }
            finally
            {
                await root.ShutdownAsync();
                await application.ShutdownAsync();
                application.Dispose();
                UnityEngine.Object.DestroyImmediate(rootObject);
            }
        }

        [Test]
        public async Task EnterAsync_WhenCancellationOccurs_RollsBackAttemptedParticipant()
        {
            List<string> calls = new List<string>();
            GameObject rootObject = new GameObject("SceneRootEnterCancelTest");
            UnitySceneRoot root = rootObject.AddComponent<UnitySceneRoot>();
            StubParticipant first = rootObject.AddComponent<StubParticipant>();
            StubParticipant second = rootObject.AddComponent<StubParticipant>();

            using (CancellationTokenSource cancellationSource =
                   new CancellationTokenSource())
            {
                first.Configure(
                    "first",
                    calls,
                    enterAction: cancellationSource.Cancel);
                second.Configure("second", calls);
                LifecycleParticipantsField.SetValue(
                    root,
                    new MonoBehaviour[] { first, second });

                IApplication application = BuildApplication();

                try
                {
                    await root.InitializeAsync(application.Services);
                    calls.Clear();

                    OperationCanceledException caught = null;

                    try
                    {
                        await root.EnterAsync(cancellationSource.Token);
                    }
                    catch (OperationCanceledException exception)
                    {
                        caught = exception;
                    }

                    Assert.That(caught, Is.Not.Null);
                    Assert.That(
                        calls,
                        Is.EqualTo(
                            new[]
                            {
                                "enter:first",
                                "exit:first"
                            }));
                    Assert.That(first.EnterCount, Is.EqualTo(1));
                    Assert.That(first.ExitCount, Is.EqualTo(1));
                    Assert.That(second.EnterCount, Is.Zero);
                    Assert.That(second.ExitCount, Is.Zero);
                }
                finally
                {
                    await root.ShutdownAsync();
                    await application.ShutdownAsync();
                    application.Dispose();
                    UnityEngine.Object.DestroyImmediate(rootObject);
                }
            }
        }

        private static IApplication BuildApplication()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SceneModule(new SceneRegistry()));
            builder.Modules.Add(new UnitySceneModule());
            return builder.Build();
        }

        private sealed class StubParticipant :
            MonoBehaviour,
            IScopeLifecycleParticipant
        {
            private string _id;
            private List<string> _calls;
            private Exception _initializationException;
            private Exception _disposeException;
            private Exception _enterException;
            private Exception _exitException;
            private Action _enterAction;
            private bool _disposed;

            public int DisposeCount { get; private set; }

            public int DisposeAttemptCount { get; private set; }

            public int EnterCount { get; private set; }

            public int ExitCount { get; private set; }

            public void Configure(
                string id,
                List<string> calls,
                Exception initializationException = null,
                Exception disposeException = null,
                Exception enterException = null,
                Exception exitException = null,
                Action enterAction = null)
            {
                _id = id;
                _calls = calls;
                _initializationException = initializationException;
                _disposeException = disposeException;
                _enterException = enterException;
                _exitException = exitException;
                _enterAction = enterAction;
            }

            public void Initialize(IServiceProvider serviceProvider)
            {
                _calls.Add($"initialize:{_id}");

                if (_initializationException != null)
                {
                    throw _initializationException;
                }
            }

            public void Enter()
            {
                EnterCount++;
                _calls.Add($"enter:{_id}");
                _enterAction?.Invoke();

                if (_enterException != null)
                {
                    throw _enterException;
                }
            }

            public void Exit()
            {
                ExitCount++;
                _calls.Add($"exit:{_id}");

                if (_exitException != null)
                {
                    throw _exitException;
                }
            }

            public void Dispose()
            {
                DisposeAttemptCount++;
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                DisposeCount++;
                _calls.Add($"dispose:{_id}");

                if (_disposeException != null)
                {
                    throw _disposeException;
                }
            }
        }
    }
}
