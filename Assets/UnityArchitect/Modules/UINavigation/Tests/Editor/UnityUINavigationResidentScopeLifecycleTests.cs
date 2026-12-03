using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnityUINavigationResidentScopeLifecycleTests
    {
        private static readonly FieldInfo RouteField =
            typeof(UnityUINavigationScreen).GetField(
                "route",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly ConstructorInfo ProviderConstructor =
            typeof(UnityUINavigationTargetProvider)
                .GetConstructors(
                    BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic)
                .Single(constructor =>
                    constructor.GetParameters().Length == 9);

        [Test]
        public void InitialLease_EntersAndExitsResidentScope()
        {
            List<string> calls = new List<string>();
            ScreenFixture home = CreateScreen("screens/home", calls);
            ProviderHandle provider = null;
            LeaseHandle lease = null;

            try
            {
                provider = CreateProvider(
                    "screens/home",
                    home.Screen);
                Assert.That(
                    calls,
                    Is.EqualTo(new[] { "initialize:screens/home" }));

                lease = provider.AcquireInitial("screens/home");
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:screens/home",
                            "enter:screens/home"
                        }));

                lease.Dispose();
                lease = null;
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:screens/home",
                            "enter:screens/home",
                            "exit:screens/home"
                        }));

                provider.Dispose();
                provider = null;
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:screens/home",
                            "enter:screens/home",
                            "exit:screens/home",
                            "dispose:screens/home"
                        }));
            }
            finally
            {
                lease?.Dispose();
                provider?.Dispose();
                UnityEngine.Object.DestroyImmediate(home.Root);
            }
        }

        [Test]
        public void DuplicateLeases_ExitOnlyAfterLastResidentOwnerReleases()
        {
            List<string> calls = new List<string>();
            ScreenFixture home = CreateScreen("screens/home", calls);
            ScreenFixture settings =
                CreateScreen("screens/settings", calls);
            ProviderHandle provider = null;
            LeaseHandle first = null;
            LeaseHandle second = null;

            try
            {
                provider = CreateProvider(
                    "screens/home",
                    home.Screen,
                    settings.Screen);
                calls.Clear();

                first = provider.AcquireAsync("screens/settings");
                second = provider.AcquireAsync("screens/settings");

                Assert.That(
                    calls,
                    Is.EqualTo(new[] { "enter:screens/settings" }));

                first.Dispose();
                first = null;
                Assert.That(
                    calls,
                    Is.EqualTo(new[] { "enter:screens/settings" }));

                second.Dispose();
                second = null;
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:screens/settings",
                            "exit:screens/settings"
                        }));
            }
            finally
            {
                first?.Dispose();
                second?.Dispose();
                provider?.Dispose();
                UnityEngine.Object.DestroyImmediate(settings.Root);
                UnityEngine.Object.DestroyImmediate(home.Root);
            }
        }

        [Test]
        public void Acquire_WhenEnterFails_RollsBackAndCanRetry()
        {
            List<string> calls = new List<string>();
            ScreenFixture home = CreateScreen("screens/home", calls);
            ProviderHandle provider = null;
            LeaseHandle lease = null;
            home.Participant.ThrowDuringEnter = true;

            try
            {
                provider = CreateProvider(
                    "screens/home",
                    home.Screen);
                calls.Clear();

                Assert.Throws<InvalidOperationException>(
                    () => provider.AcquireInitial("screens/home"));
                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:screens/home",
                            "exit:screens/home"
                        }));

                home.Participant.ThrowDuringEnter = false;
                lease = provider.AcquireInitial("screens/home");
                lease.Dispose();
                lease = null;

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "enter:screens/home",
                            "exit:screens/home",
                            "enter:screens/home",
                            "exit:screens/home"
                        }));
            }
            finally
            {
                lease?.Dispose();
                provider?.Dispose();
                UnityEngine.Object.DestroyImmediate(home.Root);
            }
        }

        [Test]
        public void Construction_WhenSecondScopeFails_RollsBackInReverse()
        {
            List<string> calls = new List<string>();
            ScreenFixture first = CreateScreen("screens/first", calls);
            ScreenFixture second = CreateScreen("screens/second", calls);
            second.Participant.ThrowDuringInitialize = true;

            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => CreateProvider(
                        "screens/first",
                        first.Screen,
                        second.Screen));

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:screens/first",
                            "initialize:screens/second",
                            "dispose:screens/second",
                            "dispose:screens/first"
                        }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(second.Root);
                UnityEngine.Object.DestroyImmediate(first.Root);
            }
        }

        [Test]
        public void ResidentWithoutBridge_RemainsSupported()
        {
            ScreenFixture legacy =
                CreateScreen("screens/legacy", null, false);
            ProviderHandle provider = null;
            LeaseHandle lease = null;

            try
            {
                provider = CreateProvider(
                    "screens/legacy",
                    legacy.Screen);
                lease = provider.AcquireInitial("screens/legacy");

                Assert.That(lease.Target, Is.SameAs(legacy.Screen));

                lease.Dispose();
                lease = null;
                provider.Dispose();
                provider = null;
            }
            finally
            {
                lease?.Dispose();
                provider?.Dispose();
                UnityEngine.Object.DestroyImmediate(legacy.Root);
            }
        }

        [Test]
        public void ProviderDispose_ReleasesResidentScopesInReverseOrder()
        {
            List<string> calls = new List<string>();
            ScreenFixture first = CreateScreen("screens/first", calls);
            ScreenFixture second = CreateScreen("screens/second", calls);
            ProviderHandle provider = null;
            LeaseHandle firstLease = null;
            LeaseHandle secondLease = null;

            try
            {
                provider = CreateProvider(
                    "screens/first",
                    first.Screen,
                    second.Screen);
                firstLease = provider.AcquireInitial("screens/first");
                secondLease = provider.AcquireAsync("screens/second");
                calls.Clear();

                provider.Dispose();
                provider = null;

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "exit:screens/second",
                            "dispose:screens/second",
                            "exit:screens/first",
                            "dispose:screens/first"
                        }));

                firstLease.Dispose();
                secondLease.Dispose();
                firstLease = null;
                secondLease = null;
                Assert.That(calls.Count, Is.EqualTo(4));
            }
            finally
            {
                firstLease?.Dispose();
                secondLease?.Dispose();
                provider?.Dispose();
                UnityEngine.Object.DestroyImmediate(second.Root);
                UnityEngine.Object.DestroyImmediate(first.Root);
            }
        }

        private static ScreenFixture CreateScreen(
            string route,
            List<string> calls,
            bool includeBridge = true)
        {
            GameObject root = new GameObject(route);
            root.AddComponent<CanvasGroup>();
            UnityUINavigationScreen screen =
                root.AddComponent<UnityUINavigationScreen>();
            Assert.That(RouteField, Is.Not.Null);
            RouteField.SetValue(screen, route);

            if (!includeBridge)
            {
                return new ScreenFixture(root, screen, null);
            }

            root.AddComponent<UnityUINavigationScopeLifecycleBridge>();
            root.AddComponent<UnityUIScope>();
            StubUiParticipant participant =
                root.AddComponent<StubUiParticipant>();
            participant.Configure(route, calls);
            return new ScreenFixture(root, screen, participant);
        }

        private static ProviderHandle CreateProvider(
            string initialRoute,
            params UnityUINavigationScreen[] screens)
        {
            try
            {
                object provider = ProviderConstructor.Invoke(
                    new object[]
                    {
                        new EmptyServiceProvider(),
                        screens,
                        Array.Empty<UINavigationCatalog>(),
                        initialRoute,
                        100,
                        null,
                        null,
                        null,
                        null
                    });

                return new ProviderHandle(
                    provider);
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(
                    exception.InnerException).Throw();
                throw;
            }
        }

        private sealed class ProviderHandle : IDisposable
        {
            private static readonly MethodInfo AcquireInitialMethod =
                typeof(UnityUINavigationTargetProvider).GetMethod(
                    "AcquireInitial",
                    BindingFlags.Instance | BindingFlags.Public);

            private static readonly MethodInfo AcquireAsyncMethod =
                typeof(UnityUINavigationTargetProvider).GetMethod(
                    "AcquireAsync",
                    BindingFlags.Instance | BindingFlags.Public);

            private object _provider;
            private readonly object _screenLayer;

            public ProviderHandle(object provider)
            {
                _provider = provider
                    ?? throw new ArgumentNullException(nameof(provider));
                Assert.That(AcquireInitialMethod, Is.Not.Null);
                Assert.That(AcquireAsyncMethod, Is.Not.Null);
                Type layerType =
                    AcquireInitialMethod.GetParameters()[1].ParameterType;
                _screenLayer = Enum.Parse(layerType, "Screen");
            }

            public LeaseHandle AcquireInitial(string route)
            {
                return new LeaseHandle(
                    Invoke(
                        AcquireInitialMethod,
                        new[] { (object)route, _screenLayer }));
            }

            public LeaseHandle AcquireAsync(string route)
            {
                object taskObject = Invoke(
                    AcquireAsyncMethod,
                    new[]
                    {
                        (object)route,
                        _screenLayer,
                        default(System.Threading.CancellationToken)
                    });
                Task task = (Task)taskObject;
                task.GetAwaiter().GetResult();
                object lease = taskObject.GetType()
                    .GetProperty("Result")
                    .GetValue(taskObject);
                return new LeaseHandle(lease);
            }

            public void Dispose()
            {
                object provider = _provider;
                _provider = null;
                (provider as IDisposable)?.Dispose();
            }

            private object Invoke(
                MethodInfo method,
                object[] arguments)
            {
                try
                {
                    return method.Invoke(_provider, arguments);
                }
                catch (TargetInvocationException exception)
                    when (exception.InnerException != null)
                {
                    ExceptionDispatchInfo.Capture(
                        exception.InnerException).Throw();
                    throw;
                }
            }
        }

        private sealed class LeaseHandle : IDisposable
        {
            private object _lease;

            public object Target => _lease.GetType()
                .GetProperty("Target")
                .GetValue(_lease);

            public LeaseHandle(object lease)
            {
                _lease = lease
                    ?? throw new ArgumentNullException(nameof(lease));

                // The navigator enters the scope after preparation; these tests enter it directly.
                try
                {
                    ((UnityArchitect.Systems.UINavigation.IUINavigationScopedTargetLease)lease).EnterScope();
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            public void Dispose()
            {
                object lease = _lease;
                _lease = null;
                (lease as IDisposable)?.Dispose();
            }
        }

        private sealed class ScreenFixture
        {
            public GameObject Root { get; }
            public UnityUINavigationScreen Screen { get; }
            public StubUiParticipant Participant { get; }

            public ScreenFixture(
                GameObject root,
                UnityUINavigationScreen screen,
                StubUiParticipant participant)
            {
                Root = root;
                Screen = screen;
                Participant = participant;
            }
        }

        private sealed class StubUiParticipant :
            MonoBehaviour,
            IUiScopeParticipant
        {
            private string _id;
            private List<string> _calls;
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
                        "Resident UI initialization failed.");
                }
            }

            public void Enter()
            {
                _calls.Add($"enter:{_id}");

                if (ThrowDuringEnter)
                {
                    throw new InvalidOperationException(
                        "Resident UI enter failed.");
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

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }
    }
}
