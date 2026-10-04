using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;
using Outcome = UnityArchitect.Systems.Authentication.PlayerAuthenticationOutcome;

namespace UnityArchitect.Authentication.Tests
{
    public sealed class UnityPlayerAuthenticationServiceTests
    {
        private IAuthenticationService _sdk;
        private AuthenticationProxy _proxy;
        private Dispatcher _dispatcher;
        private Provider _provider;

        [SetUp]
        public void SetUp()
        {
            _sdk = DispatchProxy.Create<IAuthenticationService, AuthenticationProxy>();
            _proxy = (AuthenticationProxy)(object)_sdk;
            _dispatcher = new Dispatcher();
            _provider = new Provider(_proxy);
        }

        [TestCase("future.provider")]
        [TestCase("google")]
        public async Task SignInAsync_WhenRegistered_UsesSelectedAdapterAndPublishesScopedIdentity(string id)
        {
            _provider.Name = id;
            IPlayerAuthenticationService service = Create();
            PlayerAuthenticationResult result = await service.SignInAsync(id);
            Assert.That(result.Outcome, Is.EqualTo(Outcome.SignedIn));
            Assert.That(result.Session.Authority, Is.EqualTo("ugs/project"));
            Assert.That(result.Session.EnvironmentId, Is.EqualTo("environment"));
            Assert.That(result.Session.SubjectId, Is.EqualTo("A"));
            Assert.That(result.Session.ProviderId, Is.EqualTo(id));
            Assert.That(service.CurrentSession, Is.SameAs(result.Session));
            Assert.That(_provider.SignIns, Is.EqualTo(1));
            Assert.Throws<NotSupportedException>(() => ((IList<string>)service.ProviderIds).Clear());
            await service.CloseAsync();
            Assert.That(_proxy.Subscribers, Is.Zero);
        }

        [TestCase("project")]
        [TestCase("environment")]
        public async Task SignInAsync_WhenContextDiffers_PreservesExactScope(string field)
        {
            IPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                field == "project" ? "other" : "project", field == "environment" ? "other" : "environment",
                new[] { _provider });
            PlayerAuthenticationResult result = await service.SignInAsync(_provider.Id);
            Assert.That(result.Session.Authority, Is.EqualTo(field == "project" ? "ugs/other" : "ugs/project"));
            Assert.That(result.Session.EnvironmentId, Is.EqualTo(field == "environment" ? "other" : "environment"));
            await service.CloseAsync();
        }

        [Test]
        public void Constructor_WhenRegistrationInvalid_RejectsBeforeSubscribing()
        {
            Assert.Throws<ArgumentException>(() => new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", "environment", new[] { _provider, _provider }));
            _provider.Name = "Bad.Provider";
            Assert.Throws<ArgumentException>(() => Create());
            Assert.Throws<ArgumentException>(() => new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "bad/project", "environment", Array.Empty<IUnityAuthenticationSignInProvider>()));
            Assert.Throws<ArgumentNullException>(() => new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", "environment", null));
            Assert.That(_proxy.Subscribers, Is.Zero);
            Assert.That(_proxy.SignOutCalls, Is.Zero);
        }

        [Test]
        public async Task SignInAsync_WhenProviderUnknown_RejectsBeforeSdkMutation()
        {
            IPlayerAuthenticationService service = Create();
            Assert.Throws<ArgumentException>(() => service.SignInAsync("unknown"));
            Assert.That(_provider.SignIns, Is.Zero);
            Assert.That(_proxy.SignOutCalls, Is.Zero);
            await service.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenAlreadySignedIn_RequiresExplicitSignOut()
        {
            IPlayerAuthenticationService service = Create();
            await service.SignInAsync(_provider.Id);
            PlayerAuthenticationSession original = service.CurrentSession;
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.RequiresSignOut));
            Assert.That(service.CurrentSession, Is.SameAs(original));
            Assert.That(_provider.SignIns, Is.EqualTo(1));
            await service.CloseAsync();
        }

        [Test]
        public async Task SignOutAsync_WhenSwitchingAccounts_ClearsCredentialsBeforeNextSignIn()
        {
            IPlayerAuthenticationService service = Create();
            PlayerAuthenticationResult first = await service.SignInAsync(_provider.Id);
            Assert.That((await service.SignOutAsync()).Outcome, Is.EqualTo(Outcome.SignedOut));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.LastClearCredentials, Is.True);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.False);
            _provider.Subject = "B";
            PlayerAuthenticationResult second = await service.SignInAsync(_provider.Id);
            Assert.That(first.Session.SubjectId, Is.EqualTo("A"));
            Assert.That(second.Session.SubjectId, Is.EqualTo("B"));
            await service.SignOutAsync();
            await service.SignOutAsync();
            await service.CloseAsync();
        }

        [TestCase("SignedOut")]
        [TestCase("Expired")]
        [TestCase("SignedIn")]
        [TestCase("PlayerIdChanged")]
        public async Task CurrentSession_WhenSdkInvalidates_DoesNotReuseSnapshot(string eventName)
        {
            IPlayerAuthenticationService service = Create();
            await service.SignInAsync(_provider.Id);
            _proxy.Raise(eventName);
            Assert.That(service.CurrentSession, Is.Null);
            await service.CloseAsync();
        }

        [TestCase("IsSignedIn", false)]
        [TestCase("IsAuthorized", false)]
        [TestCase("IsExpired", true)]
        public async Task SignInAsync_WhenAuthorizationNotConfirmed_DoesNotPublishSuccess(string field, bool value)
        {
            _provider.AfterSignIn = () => _proxy.Values[field] = value;
            IPlayerAuthenticationService service = Create();
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.Failed));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.LastClearCredentials, Is.True);
            await service.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCanceledBeforeStart_DoesNotTouchSdk()
        {
            IPlayerAuthenticationService service = Create();
            Assert.That((await service.SignInAsync(_provider.Id, new CancellationToken(true))).Outcome,
                Is.EqualTo(Outcome.Canceled));
            Assert.That(_provider.SignIns, Is.Zero);
            Assert.That(_proxy.SignOutCalls, Is.Zero);
            await service.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCanceledDuringWork_RetainsOwnershipAndCleansLateSuccess()
        {
            _provider.Gate = NewGate();
            IPlayerAuthenticationService service = Create();
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Task<PlayerAuthenticationResult> signIn = service.SignInAsync(_provider.Id, cancel.Token);
                Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.Busy));
                cancel.Cancel();
                Assert.That((await signIn).Outcome, Is.EqualTo(Outcome.CleanupPending));
                Assert.That(service.IsBusy, Is.True);
                Assert.That(service.CurrentSession, Is.Null);
                Assert.That((await service.SignOutAsync()).Outcome, Is.EqualTo(Outcome.CleanupPending));
                _provider.Gate.SetResult(true);
                await UntilAsync(() => !service.IsBusy);
                Assert.That(service.CurrentSession, Is.Null);
                Assert.That(_proxy.Values["IsSignedIn"], Is.False);
                Assert.That(_proxy.LastClearCredentials, Is.True);
            }
            _provider.Gate = null;
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.SignedIn));
            await service.CloseAsync();
        }

        [Test]
        public async Task CloseAsync_WhenSignInIsPending_WaitsAndBlocksNewCommands()
        {
            _provider.Gate = NewGate();
            IPlayerAuthenticationService service = Create();
            Task<PlayerAuthenticationResult> signIn = service.SignInAsync(_provider.Id);
            Task close = service.CloseAsync();
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(service.CloseAsync(), Is.SameAs(close));
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.Closed));
            _provider.Gate.SetResult(true);
            Assert.That((await signIn).Outcome, Is.EqualTo(Outcome.Canceled));
            await close;
            Assert.That(_proxy.Subscribers, Is.Zero);
            Assert.That(_provider.Closes, Is.EqualTo(1));
        }

        [Test]
        public async Task SignInAsync_WhenProviderFails_ReturnsSanitizedFailureAndCleansCredentials()
        {
            _provider.ShouldFail = true;
            IPlayerAuthenticationService service = Create();
            PlayerAuthenticationResult result = await service.SignInAsync(_provider.Id);
            Assert.That(result.Outcome, Is.EqualTo(Outcome.Failed));
            Assert.That(result.Session, Is.Null);
            Assert.That(service.IsBusy, Is.False);
            Assert.That(_proxy.LastClearCredentials, Is.True);
            await service.CloseAsync();
        }

        [Test]
        public async Task SignOutAsync_WhenCleanupFails_BlocksReuseAndDoesNotClaimCleanClose()
        {
            _provider.FailCleanup = true;
            IPlayerAuthenticationService service = Create();
            await service.SignInAsync(_provider.Id);
            Assert.That((await service.SignOutAsync()).Outcome, Is.EqualTo(Outcome.RecoveryRequired));
            Assert.That(service.RequiresRecovery, Is.True);
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.RecoveryRequired));
            Assert.That(_proxy.LastClearCredentials, Is.True);
            await ExpectFailureAsync(service.CloseAsync());
        }

        [Test]
        public async Task SignInAsync_WhenProviderLiesAboutSettlement_QuarantinesSdk()
        {
            _provider.RetainPending = true;
            IPlayerAuthenticationService service = Create();
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.RecoveryRequired));
            Assert.That(_proxy.SignOutCalls, Is.Zero);
            Assert.That(service.CurrentSession, Is.Null);
            await ExpectFailureAsync(service.CloseAsync());
        }

        [Test]
        public async Task Lifecycle_WhenOffMainThread_RejectsBeforeSideEffects()
        {
            IPlayerAuthenticationService service = Create();
            _dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => service.SignInAsync(_provider.Id));
            Assert.Throws<InvalidOperationException>(() => service.SignOutAsync());
            Assert.Throws<InvalidOperationException>(() => service.CloseAsync());
            Assert.Throws<InvalidOperationException>(() => { _ = service.CurrentSession; });
            Assert.Throws<InvalidOperationException>(() => Create());
            _dispatcher.IsMainThread = true;
            Assert.That(_provider.SignIns, Is.Zero);
            await service.CloseAsync();
        }

        [TestCase("", "env", "subject", "provider")]
        [TestCase("authority", " env", "subject", "provider")]
        [TestCase("authority", "env", "", "provider")]
        [TestCase("authority", "env", "subject", "provider.")]
        [TestCase("authority", "env", "subject", "1provider")]
        [TestCase("authority", "env", "subject", "Provider")]
        public void Constructor_WhenIdentityInvalid_RejectsIt(string authority, string environment,
            string subject, string provider)
        {
            Assert.Throws<ArgumentException>(() => new PlayerAuthenticationSession(authority, environment,
                subject, provider));
        }

        [Test]
        public void Constructor_WhenResultMisrepresentsIdentity_RejectsIt()
        {
            PlayerAuthenticationSession session = new PlayerAuthenticationSession("custom.server", "env", "id", "web");
            foreach (Outcome outcome in Enum.GetValues(typeof(Outcome)))
            {
                if (outcome == Outcome.SignedIn)
                {
                    Assert.Throws<ArgumentException>(() => new PlayerAuthenticationResult(outcome));
                }
                else
                {
                    Assert.Throws<ArgumentException>(() => new PlayerAuthenticationResult(outcome, session));
                }
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerAuthenticationResult((Outcome)999));
        }

        [Test]
        public async Task SignInAsync_WhenEnvironmentArrivesFromSdk_ResolvesAfterAuthorization()
        {
            string environment = null;
            int reads = 0;
            UnityPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", () => { reads++; return environment; }, new[] { _provider });
            Assert.That(reads, Is.Zero);
            _provider.AfterSignIn = () => environment = "sdk-environment";
            PlayerAuthenticationResult result = await service.SignInAsync(_provider.Id);
            Assert.That(result.Session.EnvironmentId, Is.EqualTo("sdk-environment"));
            await service.CloseAsync();
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("invalid/environment")]
        public async Task SignInAsync_WhenSdkEnvironmentUnavailable_CleansWithoutPublishing(string environment)
        {
            UnityPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", () => environment, new[] { _provider });
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.Failed));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.Values["IsSignedIn"], Is.False);
            await service.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenEnvironmentChangesBetweenAccounts_RejectsNewScope()
        {
            string environment = "first-environment";
            UnityPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", () => environment, new[] { _provider });
            Assert.That((await service.SignInAsync(_provider.Id)).Session.EnvironmentId,
                Is.EqualTo(environment));
            await service.SignOutAsync();
            environment = "other-environment";
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.Failed));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.Values["IsSignedIn"], Is.False);
            await service.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenEnvironmentChangesAtCommit_CleansWithoutPublishing()
        {
            int reads = 0;
            UnityPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", () => ++reads == 1 ? "first-environment" : "other-environment", new[] { _provider });
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.Failed));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.Values["IsSignedIn"], Is.False);
            await service.CloseAsync();
        }

        [Test]
        public async Task CurrentSession_WhenSdkEnvironmentChanges_HidesSessionAndRequiresRecovery()
        {
            string environment = "first-environment";
            UnityPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", () => environment, new[] { _provider });
            await service.SignInAsync(_provider.Id);
            environment = "other-environment";
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(service.RequiresRecovery, Is.True);
            await ExpectFailureAsync(service.CloseAsync());
        }

        [Test]
        public async Task RestoreSession_WhenOwnerRecreated_KeepsIdentityWithoutProviderOrAccountCreation()
        {
            Store store = new Store();
            UnityPlayerAuthenticationService first = Resumable(store);
            await first.SignInAsync(_provider.Id);
            await first.CloseAsync();
            Assert.That(_proxy.LastClearCredentials, Is.False);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.True);
            Assert.That(_proxy.Subscribers, Is.Zero);
            UnityPlayerAuthenticationService second = Resumable(store);
            PlayerAuthenticationResult result = await second.RestoreSessionAsync();
            Assert.That(result.Outcome, Is.EqualTo(Outcome.SignedIn));
            Assert.That(result.Session.SubjectId, Is.EqualTo("A"));
            Assert.That(result.Session.ProviderId, Is.EqualTo(_provider.Id));
            Assert.That(_provider.SignIns, Is.EqualTo(1));
            Assert.That(_proxy.Restores, Is.EqualTo(1));
            Assert.That(_proxy.CreateAccount, Is.False);
            await second.SignOutAsync();
            await second.CloseAsync();
            Assert.That(store.Session, Is.Null);
            UnityPlayerAuthenticationService third = Resumable(store);
            Assert.That((await third.RestoreSessionAsync()).Outcome, Is.EqualTo(Outcome.NoSavedSession));
            Assert.That(_proxy.Restores, Is.EqualTo(1));
            await third.CloseAsync();
        }

        [Test]
        public async Task RestoreSession_WhenNetworkFails_PreservesResumeAndRetryUsesSameAccount()
        {
            Store store = await SavedAsync();
            _proxy.Restore = () => Task.FromException(new TimeoutException());
            UnityPlayerAuthenticationService service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync()).Outcome, Is.EqualTo(Outcome.RestoreUnavailable));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.True);
            Assert.That(store.Session.SubjectId, Is.EqualTo("A"));
            Assert.That((await service.SignInAsync(_provider.Id)).Outcome, Is.EqualTo(Outcome.RequiresSignOut));
            _proxy.Restore = null;
            Assert.That((await service.RestoreSessionAsync()).Session.SubjectId, Is.EqualTo("A"));
            await service.CloseAsync();
        }

        [Test]
        public async Task Close_WhenRestoreWasOffline_PreservesSavedTokenAcrossAnotherRestart()
        {
            Store store = await SavedAsync();
            _proxy.Restore = () => Task.FromException(new TimeoutException());
            UnityPlayerAuthenticationService service = Resumable(store);
            await service.RestoreSessionAsync();
            await service.CloseAsync();
            _proxy.Restore = null;
            service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync()).Session.SubjectId, Is.EqualTo("A"));
            await service.CloseAsync();
        }

        [TestCase(10007)]
        [TestCase(10001)]
        [TestCase(10009)]
        [TestCase(10010)]
        public async Task RestoreSession_WhenCredentialRejected_ClearsResumeAndRequiresLogin(int errorCode)
        {
            Store store = await SavedAsync();
            _proxy.Restore = () => Task.FromException(new Unity.Services.Core.RequestFailedException(
                errorCode, "Synthetic rejected session"));
            UnityPlayerAuthenticationService service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync()).Outcome, Is.EqualTo(Outcome.SessionExpired));
            Assert.That(store.Session, Is.Null);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.False);
            Assert.That(service.CurrentSession, Is.Null);
            await service.CloseAsync();
        }

        [TestCase("authority")]
        [TestCase("provider")]
        [TestCase("token")]
        [TestCase("receipt")]
        public async Task RestoreSession_WhenCacheCannotIdentifyAccount_DoesNotExchangeOrCreate(string invalid)
        {
            Store store = await SavedAsync();
            if (invalid == "authority")
            {
                store.Session = new PlayerAuthenticationSession("other", "environment", "A", _provider.Id);
            }
            if (invalid == "provider")
            {
                store.Session = new PlayerAuthenticationSession("ugs/project", "environment", "A", "missing");
            }
            if (invalid == "token")
            {
                _proxy.Values["SessionTokenExists"] = false;
            }
            if (invalid == "receipt")
            {
                store.Session = null;
            }
            UnityPlayerAuthenticationService service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync()).Outcome,
                Is.EqualTo(invalid == "token" || invalid == "receipt" ? Outcome.NoSavedSession : Outcome.SessionExpired));
            Assert.That(_proxy.Restores, Is.Zero);
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(store.Session, Is.Null);
            await service.CloseAsync();
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task RestoreSession_WhenServerIdentityDoesNotMatch_RejectsBeforePublication(bool otherSubject)
        {
            Store store = await SavedAsync();
            _proxy.Restore = () =>
            {
                _proxy.Authenticate(otherSubject ? "B" : "A");
                return Task.CompletedTask;
            };
            UnityPlayerAuthenticationService service = Resumable(store, otherSubject ? "environment" : "other");
            Assert.That((await service.RestoreSessionAsync()).Outcome, Is.EqualTo(Outcome.SessionExpired));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(store.Session, Is.Null);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.False);
            await service.CloseAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task RestoreSession_WhenCanceledOrClosed_DrainsLateResponseWithoutPublishing(bool close)
        {
            Store store = await SavedAsync();
            TaskCompletionSource<bool> gate = NewGate();
            _proxy.Restore = async () => { await gate.Task; _proxy.Authenticate(); };
            UnityPlayerAuthenticationService service = Resumable(store);
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Task<PlayerAuthenticationResult> restore = service.RestoreSessionAsync(cancel.Token);
                Assert.That((await service.RestoreSessionAsync()).Outcome, Is.EqualTo(Outcome.Busy));
                Task closing = close ? service.CloseAsync() : null;
                cancel.Cancel();
                Assert.That((await restore).Outcome, Is.EqualTo(Outcome.CleanupPending));
                Assert.That(service.IsBusy, Is.True);
                gate.SetResult(true);
                if (closing != null)
                {
                    await closing;
                }
                else
                {
                    await UntilAsync(() => !service.IsBusy);
                    await service.CloseAsync();
                }
            }
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.True);
            _proxy.Restore = null;
            service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync()).Session.SubjectId, Is.EqualTo("A"));
            await service.CloseAsync();
        }

        [Test]
        public async Task RestoreSession_WhenAccountSwitchedAndRestarted_OnlyRestoresNewAccount()
        {
            Store store = await SavedAsync();
            UnityPlayerAuthenticationService service = Resumable(store);
            await service.RestoreSessionAsync();
            await service.SignOutAsync();
            _provider.Subject = "B";
            await service.SignInAsync(_provider.Id);
            await service.CloseAsync();
            service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync()).Session.SubjectId, Is.EqualTo("B"));
            await service.CloseAsync();
        }

        [Test]
        public async Task RestoreSession_WhenSdkAndOwnerRecreated_UsesDurableCacheWithoutLiveState()
        {
            Store store = await SavedAsync();
            string subject = (string)_proxy.Values["PlayerId"];
            bool cached = (bool)_proxy.Values["SessionTokenExists"];
            _sdk = DispatchProxy.Create<IAuthenticationService, AuthenticationProxy>();
            _proxy = (AuthenticationProxy)(object)_sdk;
            _proxy.Values["PlayerId"] = subject;
            _proxy.Values["SessionTokenExists"] = cached;
            _provider = new Provider(_proxy);
            UnityPlayerAuthenticationService service = Resumable(store);
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That((await service.RestoreSessionAsync()).Session.SubjectId, Is.EqualTo(subject));
            Assert.That(_provider.SignIns, Is.Zero);
            await service.CloseAsync();
        }

        [Test]
        public async Task RestoreSession_WhenCanceledBeforeStarting_DoesNotTouchSavedCredentials()
        {
            Store store = await SavedAsync();
            UnityPlayerAuthenticationService service = Resumable(store);
            Assert.That((await service.RestoreSessionAsync(new CancellationToken(true))).Outcome,
                Is.EqualTo(Outcome.Canceled));
            Assert.That(_proxy.Restores, Is.Zero);
            Assert.That(store.Session.SubjectId, Is.EqualTo("A"));
            await service.CloseAsync();
            Assert.That(_proxy.Values["SessionTokenExists"], Is.True);
        }

        [Test]
        public async Task RestoreSession_WhenEnvironmentChangesAtFinalCommit_DropsSavedContext()
        {
            Store store = await SavedAsync();
            int reads = 0;
            UnityPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", () => ++reads == 1 ? "environment" : "other", new[] { _provider }, store);
            Assert.That((await service.RestoreSessionAsync()).Outcome, Is.EqualTo(Outcome.Failed));
            Assert.That(service.CurrentSession, Is.Null);
            Assert.That(store.Session, Is.Null);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.False);
            await service.CloseAsync();
        }

        private UnityPlayerAuthenticationService Resumable(Store store, string environment = "environment")
            => new UnityPlayerAuthenticationService(_sdk, _dispatcher, "project", () => environment,
                new[] { _provider }, store);

        private async Task<Store> SavedAsync()
        {
            Store store = new Store();
            UnityPlayerAuthenticationService service = Resumable(store);
            await service.SignInAsync(_provider.Id);
            await service.CloseAsync();
            return store;
        }

        private sealed class Store : UnityPlayerAuthenticationService.ISessionStore
        {
            internal PlayerAuthenticationSession Session;
            public PlayerAuthenticationSession Load() => Session;
            public void Save(PlayerAuthenticationSession session) => Session = session;
            public void Clear() => Session = null;
        }

        private UnityPlayerAuthenticationService Create() => new UnityPlayerAuthenticationService(
            _sdk, _dispatcher, "project", "environment", new[] { _provider });

        public static TaskCompletionSource<bool> NewGate() => new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        public static async Task UntilAsync(Func<bool> condition)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (!condition() && watch.Elapsed < TimeSpan.FromSeconds(5))
            {
                await Task.Delay(1);
            }
            Assert.That(condition(), Is.True, "The owned operation did not reach the expected state.");
        }

        public static async Task ExpectFailureAsync(Task task)
        {
            try
            {
                await task;
                Assert.Fail("Expected an explicit failure.");
            }
            catch (InvalidOperationException)
            {
            }
        }

        public sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread { get; set; } = true;
            public bool TryPost(Action action) => throw new NotSupportedException();
            public void Post(Action action) => throw new NotSupportedException();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                action();
                return Task.CompletedTask;
            }
            public Task<T> InvokeAsync<T>(Func<T> action, CancellationToken cancellationToken = default)
                => Task.FromResult(action());
        }

        // Public/nonsealed is required by DispatchProxy. This SDK never initializes or calls the network.
        public class AuthenticationProxy : DispatchProxy
        {
            public readonly Dictionary<string, object> Values = new Dictionary<string, object>
            {
                ["IsSignedIn"] = false, ["IsAuthorized"] = false, ["IsExpired"] = false,
                ["PlayerId"] = "A", ["AccessToken"] = "synthetic", ["SessionTokenExists"] = false
            };
            private readonly Dictionary<string, Delegate> _events = new Dictionary<string, Delegate>();
            public Func<Task> Exchange;
            public int ExchangeCalls;
            public int Restores;
            public bool CreateAccount;
            public Func<Task> Restore;
            public int SignOutCalls;
            public bool LastClearCredentials;
            public int Subscribers
            {
                get
                {
                    int count = 0;
                    foreach (Delegate handler in _events.Values)
                    {
                        count += handler?.GetInvocationList().Length ?? 0;
                    }
                    return count;
                }
            }

            public void Authenticate(string subject = "A")
            {
                Values["PlayerId"] = subject;
                Values["IsSignedIn"] = true;
                Values["IsAuthorized"] = true;
                Values["SessionTokenExists"] = true;
                Raise("SignedIn");
            }

            public void Raise(string name)
            {
                if (_events.TryGetValue(name, out Delegate handler))
                {
                    handler?.DynamicInvoke(name == "PlayerIdChanged" ? new object[] { "B" } : Array.Empty<object>());
                }
            }

            protected override object Invoke(MethodInfo method, object[] args)
            {
                string name = method.Name;
                if (name.StartsWith("get_", StringComparison.Ordinal))
                {
                    return Values[name.Substring(4)];
                }
                bool add = name.StartsWith("add_", StringComparison.Ordinal);
                bool remove = name.StartsWith("remove_", StringComparison.Ordinal);
                if (add || remove)
                {
                    string eventName = name.Substring(add ? 4 : 7);
                    _events.TryGetValue(eventName, out Delegate current);
                    _events[eventName] = add ? Delegate.Combine(current, (Delegate)args[0]) :
                        Delegate.Remove(current, (Delegate)args[0]);
                    return null;
                }
                if (name == "SignInAnonymouslyAsync")
                {
                    Restores++;
                    CreateAccount = ((SignInOptions)args[0]).CreateAccount;
                    if (Restore != null)
                    {
                        return Restore();
                    }
                    Authenticate((string)Values["PlayerId"]);
                    return Task.CompletedTask;
                }
                if (name == "SignInWithUnityAsync")
                {
                    ExchangeCalls++;
                    if (Exchange != null)
                    {
                        return Exchange();
                    }
                    Authenticate();
                    return Task.CompletedTask;
                }
                if (name == "SignOut")
                {
                    SignOutCalls++;
                    LastClearCredentials = (bool)args[0];
                    Values["IsSignedIn"] = false;
                    Values["IsAuthorized"] = false;
                    if (LastClearCredentials)
                    {
                        Values["SessionTokenExists"] = false;
                    }
                    Raise("SignedOut");
                    return null;
                }
                throw new InvalidOperationException("Unexpected SDK method: " + name);
            }
        }

        private sealed class Provider : IUnityAuthenticationSignInProvider
        {
            private readonly AuthenticationProxy _proxy;
            internal string Name = "test.provider";
            internal string Subject = "A";
            internal TaskCompletionSource<bool> Gate;
            internal Action AfterSignIn;
            internal bool ShouldFail;
            internal bool FailCleanup;
            internal bool RetainPending;
            internal int SignIns;
            internal int Closes;

            internal Provider(AuthenticationProxy proxy) => _proxy = proxy;
            public string Id => Name;
            public bool HasPendingWork { get; private set; }
            public bool RequiresRecovery => false;

            public async Task SignInAsync(IAuthenticationService authentication, CancellationToken cancellationToken)
            {
                SignIns++;
                HasPendingWork = true;
                if (Gate != null)
                {
                    await Gate.Task;
                }
                HasPendingWork = RetainPending;
                if (ShouldFail)
                {
                    throw new InvalidOperationException("Synthetic private response.");
                }
                _proxy.Authenticate(Subject);
                AfterSignIn?.Invoke();
            }

            public Task SignOutAsync()
            {
                if (FailCleanup)
                {
                    throw new InvalidOperationException("Synthetic cleanup failure.");
                }
                return Task.CompletedTask;
            }

            public Task CloseAsync()
            {
                Closes++;
                if (HasPendingWork)
                {
                    throw new InvalidOperationException("Still pending.");
                }
                return Task.CompletedTask;
            }
        }
    }
}
