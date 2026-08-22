using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnityUINavigationScopeLifecycleBridgeTests
    {
        private static readonly FieldInfo ParticipantsField =
            typeof(UnityUINavigationScopeLifecycleBridge).GetField(
                "participants",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo InitializeMethod =
            typeof(UnityUINavigationScopeLifecycleBridge).GetMethod(
                "Initialize",
                BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public void Initialize_WhenParticipantFails_CleansAttemptedParticipantsInReverseOrder()
        {
            List<string> calls = new List<string>();
            InvalidOperationException initializationFailure =
                new InvalidOperationException("initialization failed");
            InvalidOperationException failingCleanupFailure =
                new InvalidOperationException("failing cleanup failed");
            InvalidOperationException firstCleanupFailure =
                new InvalidOperationException("first cleanup failed");
            GameObject bridgeObject = new GameObject("UINavigationBridgeTest");
            UnityUINavigationScopeLifecycleBridge bridge =
                bridgeObject.AddComponent<
                    UnityUINavigationScopeLifecycleBridge>();
            StubParticipant first =
                bridgeObject.AddComponent<StubParticipant>();
            StubParticipant middle =
                bridgeObject.AddComponent<StubParticipant>();
            StubParticipant failing =
                bridgeObject.AddComponent<StubParticipant>();

            first.Configure("first", calls, null, firstCleanupFailure);
            middle.Configure("middle", calls);
            failing.Configure(
                "failing",
                calls,
                initializationFailure,
                failingCleanupFailure);

            try
            {
                Assert.That(ParticipantsField, Is.Not.Null);
                Assert.That(InitializeMethod, Is.Not.Null);
                ParticipantsField.SetValue(
                    bridge,
                    new MonoBehaviour[] { first, middle, failing });

                AggregateException caught = null;

                try
                {
                    InvokeInitialize(
                        bridge,
                        new EmptyServiceProvider());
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
                UnityEngine.Object.DestroyImmediate(bridgeObject);
            }
        }

        private static void InvokeInitialize(
            UnityUINavigationScopeLifecycleBridge bridge,
            IServiceProvider serviceProvider)
        {
            try
            {
                InitializeMethod.Invoke(
                    bridge,
                    new object[] { serviceProvider });
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(
                    exception.InnerException).Throw();
            }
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

        private sealed class EmptyServiceProvider :
            IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }
    }
}
