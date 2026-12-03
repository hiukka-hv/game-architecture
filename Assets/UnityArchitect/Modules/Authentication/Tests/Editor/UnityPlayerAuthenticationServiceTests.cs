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
    public sealed partial class UnityPlayerAuthenticationServiceTests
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

    }
}
