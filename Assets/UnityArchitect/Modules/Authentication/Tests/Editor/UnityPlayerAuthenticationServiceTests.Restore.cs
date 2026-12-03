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
    }
}
