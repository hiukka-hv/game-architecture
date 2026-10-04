using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace UnityArchitect.Authentication.Tests
{
    public sealed class UnityPlayerAuthenticationRuntimeTests
    {
        private const string Project = "11111111-1111-1111-1111-111111111111";
        private const string Environment = "22222222-2222-2222-2222-222222222222";
        private UnityPlayerAuthenticationConfig _config;
        private Host _host;
        private Dispatcher _dispatcher;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<UnityPlayerAuthenticationConfig>();
            JsonUtility.FromJsonOverwrite("{\"environmentName\":\"sandbox\"}", _config);
            _host = new Host();
            _dispatcher = new Dispatcher();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_config);

        [Test]
        public async Task InitializeAsync_WhenProviderConfigurationUnavailable_DoesNotTouchSdk()
        {
            _config.SetHostValidationError("Configure the SDK Client ID.");
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That(_host.Initializations, Is.Zero);
            Assert.That(runtime.IsReady, Is.False);
            Assert.That(runtime.UnavailableReason, Does.Contain("Client ID"));
            Assert.That((await runtime.SignInAsync("test.provider")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.Failed));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task InitializeAsync_WhenProviderDoesNotUseUpa_DoesNotRequireItsClientId()
        {
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That(runtime.IsReady, Is.True);
            Assert.That(_host.Initializations, Is.EqualTo(1));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task InitializeAsync_WhenConfigMissing_LeavesLocalConsumerUsable()
        {
            UnityPlayerAuthenticationRuntime runtime = new UnityPlayerAuthenticationRuntime(null, _dispatcher, _host);
            await runtime.InitializeAsync();
            Assert.That(runtime.IsReady, Is.False);
            Assert.That(_host.Initializations, Is.Zero);
            await runtime.CloseAsync();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task InitializeAsync_WhenForeignOwnerOrProject_RejectsBeforeInitializing(bool foreignOwner)
        {
            _host.IsInitializedOrInitializing = foreignOwner;
            _host.ProjectId = foreignOwner ? Project : "other";
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That(_host.Initializations, Is.Zero);
            Assert.That(runtime.IsReady, Is.False);
            Assert.That(_host.Service.Closes, Is.Zero);
            await runtime.CloseAsync();
        }

        [Test]
        public async Task InitializeAsync_WhenRepeatedDuringPendingSdk_RetainsOneAttempt()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            _host.Initialization = gate.Task;
            UnityPlayerAuthenticationRuntime runtime = Create();
            Task first = runtime.InitializeAsync();
            Assert.That(runtime.InitializeAsync(), Is.SameAs(first));
            Assert.That(runtime.IsBusy, Is.True);
            Assert.That((await runtime.SignInAsync("test.provider")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.Busy));
            gate.SetResult(true);
            await first;
            Assert.That(_host.Initializations, Is.EqualTo(1));
            Assert.That(runtime.IsReady, Is.True);
            Assert.That(_host.ReceivedEnvironment, Is.EqualTo("sandbox"));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task CloseAsync_WhenInitializationPending_JoinsAndCleansWithoutPublishing()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            _host.Initialization = gate.Task;
            UnityPlayerAuthenticationRuntime runtime = Create();
            Task start = runtime.InitializeAsync();
            Task close = runtime.CloseAsync();
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(runtime.CloseAsync(), Is.SameAs(close));
            gate.SetResult(true);
            await start;
            await close;
            Assert.That(_host.Service.Closes, Is.EqualTo(1));
            Assert.That(runtime.IsReady, Is.False);
            Assert.That(runtime.CurrentSession, Is.Null);
            Assert.That((await runtime.SignInAsync("test.provider")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.Closed));
        }

        [Test]
        public async Task InitializeAsync_WhenSdkFails_ReportsUnavailableWithoutEscapingStartup()
        {
            _host.Initialization = Task.FromException(new InvalidOperationException("private SDK detail"));
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That(runtime.RequiresRecovery, Is.True);
            Assert.That(runtime.UnavailableReason, Does.Not.Contain("private SDK detail"));
            Assert.That(runtime.CurrentSession, Is.Null);
            await runtime.CloseAsync();
        }

        [TestCase("environment")]
        [TestCase("project")]
        public async Task SignInAsync_WhenActualContextDiffers_CleansAndNeverPublishes(string field)
        {
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            if (field == "environment")
            {
                _host.EnvironmentId = "wrong";
            }
            else
            {
                _host.ProjectId = "wrong";
            }
            PlayerAuthenticationResult result = await runtime.SignInAsync("test.provider");
            Assert.That(result.Outcome, Is.EqualTo(PlayerAuthenticationOutcome.RecoveryRequired));
            Assert.That(result.Session, Is.Null);
            Assert.That(runtime.CurrentSession, Is.Null);
            Assert.That(_host.Service.SignOuts, Is.EqualTo(1));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCorrectContext_CanSignOutAndUseAnotherIdentity()
        {
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That((await runtime.SignInAsync("test.provider")).Session.SubjectId, Is.EqualTo("A"));
            Assert.That(runtime.CurrentSession.SubjectId, Is.EqualTo("A"));
            await runtime.SignOutAsync();
            _host.Service.Subject = "B";
            Assert.That((await runtime.SignInAsync("test.provider")).Session.SubjectId, Is.EqualTo("B"));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenPreCanceled_DoesNotReachProvider()
        {
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.That((await runtime.SignInAsync("test.provider", cancellation.Token)).Outcome,
                    Is.EqualTo(PlayerAuthenticationOutcome.Canceled));
            }
            Assert.That(_host.Service.SignIns, Is.Zero);
            await runtime.CloseAsync();
        }

        [Test]
        public void Constructor_WhenNotOnOwnerThread_RejectsBeforeSdkWork()
        {
            _dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => Create());
            Assert.That(_host.Initializations, Is.Zero);
        }

        [Test]
        public async Task InitializeAsync_WhenLinkedProjectChangesDuringInitialization_RejectsIt()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            _host.Initialization = gate.Task;
            UnityPlayerAuthenticationRuntime runtime = Create();
            Task start = runtime.InitializeAsync();
            _host.ProjectId = "33333333-3333-3333-3333-333333333333";
            gate.SetResult(true);
            await start;
            Assert.That(runtime.IsReady, Is.False);
            Assert.That(runtime.RequiresRecovery, Is.True);
            await runtime.CloseAsync();
        }

        [Test]
        public async Task InitializeAsync_WhenEnvironmentIdNotYetAvailable_DoesNotRequireManualId()
        {
            _host.EnvironmentId = null;
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That(runtime.IsReady, Is.True);
            _host.EnvironmentId = Environment;
            Assert.That((await runtime.SignInAsync("test.provider")).Session.EnvironmentId,
                Is.EqualTo(Environment));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task InitializeAsync_WhenDifferentLinkedProject_UsesCurrentHost()
        {
            _host.ProjectId = "33333333-3333-3333-3333-333333333333";
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            Assert.That(runtime.IsReady, Is.True);
            Assert.That(_host.ReceivedProject, Is.EqualTo(_host.ProjectId));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task RestoreSession_WhenReady_UsesOptionalRestorerAndValidatesContext()
        {
            UnityPlayerAuthenticationRuntime runtime = Create();
            Assert.That((await runtime.RestoreSessionAsync()).Outcome, Is.EqualTo(PlayerAuthenticationOutcome.Failed));
            await runtime.InitializeAsync();
            PlayerAuthenticationResult result = await runtime.RestoreSessionAsync();
            Assert.That(result.Session.SubjectId, Is.EqualTo("A"));
            Assert.That(_host.Service.Restores, Is.EqualTo(1));
            Assert.That(_host.Service.SignIns, Is.Zero);
            await runtime.CloseAsync();
        }

        [Test]
        public async Task RestoreSession_WhenEnvironmentDiffers_RejectsAndClearsForeignSession()
        {
            UnityPlayerAuthenticationRuntime runtime = Create();
            await runtime.InitializeAsync();
            _host.EnvironmentId = "other";
            Assert.That((await runtime.RestoreSessionAsync()).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.RecoveryRequired));
            Assert.That(runtime.CurrentSession, Is.Null);
            Assert.That(_host.Service.SignOuts, Is.EqualTo(1));
            await runtime.CloseAsync();
        }

        private UnityPlayerAuthenticationRuntime Create() =>
            new UnityPlayerAuthenticationRuntime(_config, _dispatcher, _host);

        private sealed class Host : UnityPlayerAuthenticationRuntime.IHost
        {
            public bool IsInitializedOrInitializing { get; set; }
            public string ProjectId { get; set; } = Project;
            public string EnvironmentId { get; set; } = Environment;
            internal string ReceivedEnvironment;
            internal string ReceivedProject;
            internal int Initializations;
            internal Task Initialization = Task.CompletedTask;
            internal FakeAuthentication Service = new FakeAuthentication();
            public Task InitializeAsync(string environmentName)
            {
                Initializations++;
                ReceivedEnvironment = environmentName;
                return Initialization;
            }
            public IPlayerAuthenticationService CreateService(string projectId)
            {
                ReceivedProject = projectId;
                return Service;
            }
        }

        private sealed class FakeAuthentication : IPlayerAuthenticationService, IPlayerAuthenticationSessionRestorer
        {
            public IReadOnlyList<string> ProviderIds { get; } = new[] { "test.provider" };
            public PlayerAuthenticationSession CurrentSession { get; private set; }
            public bool IsBusy => false;
            public bool RequiresRecovery => false;
            internal string Subject = "A";
            internal int Restores;
            public Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken token = default)
            {
                Restores++;
                CurrentSession = new PlayerAuthenticationSession("ugs/" + Project, Environment, Subject, "test.provider");
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn,
                    CurrentSession));
            }
            internal int SignIns;
            internal int SignOuts;
            internal int Closes;
            public Task<PlayerAuthenticationResult> SignInAsync(string id, CancellationToken token = default)
            {
                SignIns++;
                CurrentSession = new PlayerAuthenticationSession("ugs/" + Project, Environment, Subject, id);
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn,
                    CurrentSession));
            }
            public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken token = default)
            {
                SignOuts++;
                CurrentSession = null;
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedOut));
            }
            public Task CloseAsync()
            {
                Closes++;
                CurrentSession = null;
                return Task.CompletedTask;
            }
        }

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            public bool TryPost(Action action)
            {
                action();
                return true;
            }
            public void Post(Action action) => action();
            public Task InvokeAsync(Action action, CancellationToken token = default)
            {
                action();
                return Task.CompletedTask;
            }
            public Task<T> InvokeAsync<T>(Func<T> action, CancellationToken token = default) =>
                Task.FromResult(action());
        }
    }
}
