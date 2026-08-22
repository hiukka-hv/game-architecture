using System;
using System.Collections.Generic;
using System.Reflection;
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
                await application.ShutdownAsync();
                application.Dispose();
                UnityEngine.Object.DestroyImmediate(rootObject);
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
            private bool _disposed;

            public int DisposeCount { get; private set; }

            public void Configure(
                string id,
                List<string> calls,
                Exception initializationException = null,
                Exception disposeException = null)
            {
                _id = id;
                _calls = calls;
                _initializationException = initializationException;
                _disposeException = disposeException;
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
            }

            public void Exit()
            {
            }

            public void Dispose()
            {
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
