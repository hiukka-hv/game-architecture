using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.Presentation;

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

        private static readonly MethodInfo EnterMethod =
            typeof(UnityUINavigationScopeLifecycleBridge).GetMethod(
                "EnterScope",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo ExitMethod =
            typeof(UnityUINavigationScopeLifecycleBridge).GetMethod(
                "ExitScope",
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

        [Test]
        public void Lifecycle_WhenScopeOwnsLegacyEntry_DrivesItOnlyOnce()
        {
            List<string> calls = new List<string>();
            GameObject root = new GameObject("UINavigationScopeTest");
            UnityUINavigationScopeLifecycleBridge bridge =
                root.AddComponent<
                    UnityUINavigationScopeLifecycleBridge>();
            root.AddComponent<UnityUIScope>();
            StubParticipant legacy =
                root.AddComponent<StubParticipant>();
            GameObject child = new GameObject("UI Participant");
            child.transform.SetParent(root.transform);
            StubUiParticipant uiParticipant =
                child.AddComponent<StubUiParticipant>();
            legacy.Configure("legacy", calls);
            uiParticipant.Configure("ui", calls);

            try
            {
                ParticipantsField.SetValue(
                    bridge,
                    new MonoBehaviour[] { legacy, uiParticipant });

                InvokeInitialize(bridge, new EmptyServiceProvider());
                InvokeNoArgument(EnterMethod, bridge);
                InvokeNoArgument(ExitMethod, bridge);
                bridge.Dispose();
                bridge.Dispose();

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:legacy",
                            "initialize:ui",
                            "enter:legacy",
                            "enter:ui",
                            "exit:ui",
                            "exit:legacy",
                            "dispose:ui",
                            "dispose:legacy"
                        }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Initialize_WhenScopeParticipantFails_CleansLegacyParticipant()
        {
            List<string> calls = new List<string>();
            GameObject root = new GameObject("UINavigationScopeFailureTest");
            UnityUINavigationScopeLifecycleBridge bridge =
                root.AddComponent<
                    UnityUINavigationScopeLifecycleBridge>();
            root.AddComponent<UnityUIScope>();
            StubParticipant legacy =
                root.AddComponent<StubParticipant>();
            GameObject child = new GameObject("Failing UI Participant");
            child.transform.SetParent(root.transform);
            StubUiParticipant failing =
                child.AddComponent<StubUiParticipant>();
            legacy.Configure("legacy", calls);
            failing.Configure("ui", calls);
            failing.ThrowDuringInitialize = true;
            ParticipantsField.SetValue(
                bridge,
                new MonoBehaviour[] { legacy });

            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => InvokeInitialize(
                        bridge,
                        new EmptyServiceProvider()));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:legacy",
                            "initialize:ui",
                            "dispose:ui",
                            "dispose:legacy"
                        }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Enter_WhenScopeParticipantFails_RollsBackLegacyParticipant()
        {
            List<string> calls = new List<string>();
            GameObject root = new GameObject("UINavigationScopeEnterTest");
            UnityUINavigationScopeLifecycleBridge bridge =
                root.AddComponent<
                    UnityUINavigationScopeLifecycleBridge>();
            root.AddComponent<UnityUIScope>();
            StubParticipant legacy =
                root.AddComponent<StubParticipant>();
            GameObject child = new GameObject("Failing UI Participant");
            child.transform.SetParent(root.transform);
            StubUiParticipant failing =
                child.AddComponent<StubUiParticipant>();
            legacy.Configure("legacy", calls);
            failing.Configure("ui", calls);
            failing.ThrowDuringEnter = true;
            ParticipantsField.SetValue(
                bridge,
                new MonoBehaviour[] { legacy });

            try
            {
                InvokeInitialize(bridge, new EmptyServiceProvider());
                calls.Clear();

                Assert.Throws<InvalidOperationException>(
                    () => InvokeNoArgument(EnterMethod, bridge));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:legacy",
                            "enter:ui",
                            "exit:ui",
                            "exit:legacy"
                        }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Enter_WhenLegacyParticipantFails_RollsBackAttemptedParticipantsInReverseOrder()
        {
            List<string> calls = new List<string>();
            InvalidOperationException enterFailure =
                new InvalidOperationException("enter failed");
            InvalidOperationException failingRollbackFailure =
                new InvalidOperationException("failing rollback failed");
            InvalidOperationException firstRollbackFailure =
                new InvalidOperationException("first rollback failed");
            GameObject root = new GameObject("UINavigationLegacyEnterTest");
            UnityUINavigationScopeLifecycleBridge bridge =
                root.AddComponent<
                    UnityUINavigationScopeLifecycleBridge>();
            StubParticipant first =
                root.AddComponent<StubParticipant>();
            StubParticipant middle =
                root.AddComponent<StubParticipant>();
            StubParticipant failing =
                root.AddComponent<StubParticipant>();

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
            ParticipantsField.SetValue(
                bridge,
                new MonoBehaviour[] { first, middle, failing });

            try
            {
                InvokeInitialize(bridge, new EmptyServiceProvider());
                calls.Clear();
                AggregateException caught = null;

                try
                {
                    InvokeNoArgument(EnterMethod, bridge);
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

                InvokeNoArgument(ExitMethod, bridge);

                Assert.That(first.ExitCount, Is.EqualTo(1));
                Assert.That(middle.ExitCount, Is.EqualTo(1));
                Assert.That(failing.ExitCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Enter_AfterLegacyParticipantFailure_AllowsRetryAndExactOnceExit()
        {
            List<string> calls = new List<string>();
            InvalidOperationException enterFailure =
                new InvalidOperationException("enter failed");
            GameObject root = new GameObject("UINavigationLegacyRetryTest");
            UnityUINavigationScopeLifecycleBridge bridge =
                root.AddComponent<
                    UnityUINavigationScopeLifecycleBridge>();
            StubParticipant first =
                root.AddComponent<StubParticipant>();
            StubParticipant failing =
                root.AddComponent<StubParticipant>();

            first.Configure("first", calls);
            failing.Configure(
                "failing",
                calls,
                enterException: enterFailure);
            ParticipantsField.SetValue(
                bridge,
                new MonoBehaviour[] { first, failing });

            try
            {
                InvokeInitialize(bridge, new EmptyServiceProvider());
                calls.Clear();

                InvalidOperationException caught = Assert.Throws<
                    InvalidOperationException>(
                    () => InvokeNoArgument(EnterMethod, bridge));

                Assert.That(caught, Is.SameAs(enterFailure));

                failing.Configure("failing", calls);

                InvokeNoArgument(EnterMethod, bridge);
                InvokeNoArgument(ExitMethod, bridge);
                InvokeNoArgument(ExitMethod, bridge);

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
                UnityEngine.Object.DestroyImmediate(root);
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

        private static void InvokeNoArgument(
            MethodInfo method,
            object target)
        {
            Assert.That(method, Is.Not.Null);

            try
            {
                method.Invoke(target, null);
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
            private Exception _enterException;
            private Exception _exitException;
            private bool _disposed;

            public int DisposeCount { get; private set; }

            public int EnterCount { get; private set; }

            public int ExitCount { get; private set; }

            public void Configure(
                string id,
                List<string> calls,
                Exception initializationException = null,
                Exception disposeException = null,
                Exception enterException = null,
                Exception exitException = null)
            {
                _id = id;
                _calls = calls;
                _initializationException = initializationException;
                _disposeException = disposeException;
                _enterException = enterException;
                _exitException = exitException;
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

        private sealed class StubUiParticipant :
            MonoBehaviour,
            IUiScopeParticipant
        {
            private List<string> _calls;
            private string _id;
            private bool _disposed;

            public int Order => 100;

            public bool ThrowDuringEnter { get; set; }

            public bool ThrowDuringInitialize { get; set; }

            public void Configure(string id, List<string> calls)
            {
                _id = id;
                _calls = calls;
            }

            public void Initialize(IServiceProvider serviceProvider)
            {
                _calls.Add($"initialize:{_id}");

                if (ThrowDuringInitialize)
                {
                    throw new InvalidOperationException(
                        "UI initialization failed.");
                }
            }

            public void Enter()
            {
                _calls.Add($"enter:{_id}");

                if (ThrowDuringEnter)
                {
                    throw new InvalidOperationException("UI enter failed.");
                }
            }

            public void Exit()
            {
                _calls.Add($"exit:{_id}");
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _calls.Add($"dispose:{_id}");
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
