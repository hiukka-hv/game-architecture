using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using Unity.Services.Authentication.PlayerAccounts;
using Unity.Services.Core;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using Checks = UnityArchitect.Authentication.Tests.UnityPlayerAuthenticationServiceTests;

namespace UnityArchitect.Authentication.Tests
{
    public sealed class UnityPlayerAccountsSignInProviderTests
    {
        private Accounts _accounts;
        private Checks.Dispatcher _dispatcher;
        private IAuthenticationService _sdk;
        private Checks.AuthenticationProxy _proxy;
        private UnityPlayerAccountsSignInProvider _provider;

        [SetUp]
        public void SetUp()
        {
            _accounts = new Accounts();
            _dispatcher = new Checks.Dispatcher();
            _sdk = DispatchProxy.Create<IAuthenticationService, Checks.AuthenticationProxy>();
            _proxy = (Checks.AuthenticationProxy)(object)_sdk;
            _provider = new UnityPlayerAccountsSignInProvider(_accounts, _dispatcher, "configured-client");
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task SignInAsync_WhenLaunchAndCallbackArriveInEitherOrder_WaitsForBoth(bool eventFirst)
        {
            TaskCompletionSource<bool> launch = Checks.NewGate();
            _accounts.Launch = () => launch.Task;
            Task signIn = _provider.SignInAsync(_sdk, default);
            if (eventFirst)
            {
                _accounts.Succeed();
            }
            else
            {
                launch.SetResult(true);
            }
            Assert.That(signIn.IsCompleted, Is.False);
            Assert.That(_proxy.ExchangeCalls, Is.Zero);
            if (eventFirst)
            {
                launch.SetResult(true);
            }
            else
            {
                _accounts.Succeed();
            }
            await signIn;
            Assert.That(_proxy.ExchangeCalls, Is.EqualTo(1));
            Assert.That(_accounts.Subscribers, Is.Zero);
            Assert.That(_provider.HasPendingWork, Is.False);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCallbackIsSynchronous_DoesNotLoseOutcome()
        {
            _accounts.Launch = () => { _accounts.Succeed(); return Task.CompletedTask; };
            await _provider.SignInAsync(_sdk, default);
            Assert.That(_proxy.ExchangeCalls, Is.EqualTo(1));
            Assert.That(_accounts.Subscribers, Is.Zero);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCallbackFails_DoesNotExchangeToken()
        {
            Task signIn = _provider.SignInAsync(_sdk, default);
            _accounts.Fail();
            await Checks.ExpectFailureAsync(signIn);
            Assert.That(_proxy.ExchangeCalls, Is.Zero);
            Assert.That(_accounts.Subscribers, Is.Zero);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenDuplicateCallbackArrives_DoesNotExchangeTwice()
        {
            TaskCompletionSource<bool> launch = Checks.NewGate();
            _accounts.Launch = () => launch.Task;
            Task signIn = _provider.SignInAsync(_sdk, default);
            _accounts.Succeed();
            _accounts.Succeed();
            launch.SetResult(true);
            await signIn;
            _accounts.Succeed();
            Assert.That(_proxy.ExchangeCalls, Is.EqualTo(1));
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCanceledBeforeLaunch_DoesNotTouchProvider()
        {
            await ExpectCanceledAsync(_provider.SignInAsync(_sdk, new CancellationToken(true)));
            Assert.That(_accounts.Launches, Is.Zero);
            Assert.That(_accounts.SignOuts, Is.Zero);
            Assert.That(_accounts.Subscribers, Is.Zero);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCanceledWhileBrowserWaits_RetainsCallbacksUntilSettlement()
        {
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Task signIn = _provider.SignInAsync(_sdk, cancel.Token);
                cancel.Cancel();
                Assert.That(signIn.IsCompleted, Is.False);
                Assert.That(_provider.HasPendingWork, Is.True);
                Assert.That(_accounts.Subscribers, Is.EqualTo(2));
                Assert.Throws<InvalidOperationException>(() => _provider.SignInAsync(_sdk, default));
                Assert.Throws<InvalidOperationException>(() => _provider.SignOutAsync());
                _accounts.Succeed();
                await ExpectCanceledAsync(signIn);
                Assert.That(_proxy.ExchangeCalls, Is.Zero);
                Assert.That(_accounts.Subscribers, Is.Zero);
            }
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCanceledDuringUgsExchange_RetainsOperationUntilExchangeSettles()
        {
            TaskCompletionSource<bool> exchange = Checks.NewGate();
            _proxy.Exchange = async () => { await exchange.Task; _proxy.Authenticate(); };
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Task signIn = _provider.SignInAsync(_sdk, cancel.Token);
                _accounts.Succeed();
                await Checks.UntilAsync(() => _proxy.ExchangeCalls == 1);
                cancel.Cancel();
                Assert.That(signIn.IsCompleted, Is.False);
                Assert.That(_provider.HasPendingWork, Is.True);
                exchange.SetResult(true);
                await ExpectCanceledAsync(signIn);
            }
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenServiceCancelsExchange_DoesNotPublishLateAuthorizedAccount()
        {
            TaskCompletionSource<bool> exchange = Checks.NewGate();
            _proxy.Exchange = async () => { await exchange.Task; _proxy.Authenticate(); };
            IPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", "environment", new[] { _provider });
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Task<PlayerAuthenticationResult> signIn = service.SignInAsync(_provider.Id, cancel.Token);
                _accounts.Succeed();
                await Checks.UntilAsync(() => _proxy.ExchangeCalls == 1);
                cancel.Cancel();
                Assert.That((await signIn).Outcome, Is.EqualTo(PlayerAuthenticationOutcome.CleanupPending));
                Assert.That(service.CurrentSession, Is.Null);
                exchange.SetResult(true);
                await Checks.UntilAsync(() => !service.IsBusy);
                Assert.That(service.CurrentSession, Is.Null);
                Assert.That(_proxy.Values["IsSignedIn"], Is.False);
                Assert.That(_proxy.LastClearCredentials, Is.True);
                Assert.That(_accounts.IsSignedIn, Is.False);
            }
            await service.CloseAsync();
            Assert.That(_accounts.Subscribers + _proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task SignInAsync_WhenServiceCompletesTwoAccounts_UsesExplicitSignOutBetweenThem()
        {
            IPlayerAuthenticationService service = new UnityPlayerAuthenticationService(_sdk, _dispatcher,
                "project", "environment", new[] { _provider });
            Task<PlayerAuthenticationResult> first = service.SignInAsync(_provider.Id);
            _accounts.Succeed();
            Assert.That((await first).Session.SubjectId, Is.EqualTo("A"));
            Assert.That((await service.SignOutAsync()).Outcome, Is.EqualTo(PlayerAuthenticationOutcome.SignedOut));
            Assert.That(_accounts.IsSignedIn, Is.False);
            Assert.That(_proxy.Values["SessionTokenExists"], Is.False);
            _proxy.Exchange = () => { _proxy.Authenticate("B"); return Task.CompletedTask; };
            Task<PlayerAuthenticationResult> second = service.SignInAsync(_provider.Id);
            _accounts.Succeed();
            Assert.That((await second).Session.SubjectId, Is.EqualTo("B"));
            Assert.That(service.CurrentSession.SubjectId, Is.EqualTo("B"));
            await service.CloseAsync();
            Assert.That(_accounts.Subscribers + _proxy.Subscribers, Is.Zero);
        }

        [Test]
        public async Task CloseAsync_WhenBrowserStillPending_WaitsAndRejectsNewLogin()
        {
            Task signIn = _provider.SignInAsync(_sdk, default);
            Task close = _provider.CloseAsync();
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(_provider.CloseAsync(), Is.SameAs(close));
            Assert.Throws<InvalidOperationException>(() => _provider.SignInAsync(_sdk, default));
            _accounts.Succeed();
            await ExpectCanceledAsync(signIn);
            await close;
            Assert.That(_accounts.Subscribers, Is.Zero);
            Assert.That(_accounts.IsSignedIn, Is.False);
        }

        [Test]
        public async Task SignInAsync_WhenLaunchFailsWithoutOutcome_RequiresRecoveryUntilTerminalCallback()
        {
            _accounts.Launch = () => Task.FromException(new InvalidOperationException("Synthetic launch failure."));
            Task signIn = _provider.SignInAsync(_sdk, default);
            Assert.That(_provider.RequiresRecovery, Is.True);
            Assert.That(_provider.HasPendingWork, Is.True);
            Assert.That(signIn.IsCompleted, Is.False);
            _accounts.Fail();
            await Checks.ExpectFailureAsync(signIn);
            Assert.That(_provider.RequiresRecovery, Is.False);
            Assert.That(_accounts.Subscribers, Is.Zero);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenLaunchThrowsSynchronouslyWithFailureCallback_CleansHandlers()
        {
            _accounts.Launch = () => { _accounts.Fail(); throw new InvalidOperationException("Synthetic failure."); };
            await Checks.ExpectFailureAsync(_provider.SignInAsync(_sdk, default));
            Assert.That(_provider.HasPendingWork, Is.False);
            Assert.That(_accounts.Subscribers, Is.Zero);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenUgsExchangeFails_ObservesFailureAndCleansHandlers()
        {
            _proxy.Exchange = () => Task.FromException(new InvalidOperationException("Synthetic private token."));
            Task signIn = _provider.SignInAsync(_sdk, default);
            _accounts.Succeed();
            await Checks.ExpectFailureAsync(signIn);
            Assert.That(_accounts.Subscribers, Is.Zero);
            Assert.That(_provider.HasPendingWork, Is.False);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCallbackHasNoToken_RejectsBeforeUgs()
        {
            Task signIn = _provider.SignInAsync(_sdk, default);
            _accounts.Token = "";
            _accounts.Succeed();
            await Checks.ExpectFailureAsync(signIn);
            Assert.That(_proxy.ExchangeCalls, Is.Zero);
            await _provider.CloseAsync();
        }

        [Test]
        public async Task SignOutAsync_WhenLocalSdkRetainsSession_ReportsRecovery()
        {
            _accounts.Succeed();
            _accounts.IgnoreSignOut = true;
            Assert.Throws<InvalidOperationException>(() => _provider.SignOutAsync());
            Assert.That(_provider.RequiresRecovery, Is.True);
            await Checks.ExpectFailureAsync(_provider.CloseAsync());
        }

        [Test]
        public async Task Lifecycle_WhenOffMainThread_RejectsBeforeSdkAccess()
        {
            _dispatcher.IsMainThread = false;
            Assert.Throws<InvalidOperationException>(() => _provider.SignInAsync(_sdk, default));
            Assert.Throws<InvalidOperationException>(() => _provider.SignOutAsync());
            Assert.Throws<InvalidOperationException>(() => _provider.CloseAsync());
            Assert.Throws<InvalidOperationException>(() => new UnityPlayerAccountsSignInProvider(
                _accounts, _dispatcher, "client"));
            Assert.That(_accounts.Launches, Is.Zero);
            _dispatcher.IsMainThread = true;
            await _provider.CloseAsync();
        }

        [TestCase("")]
        [TestCase(" padded")]
        [TestCase(null)]
        public void Constructor_WhenClientIdMissing_RejectsWithoutSubscriptions(string clientId)
        {
            Assert.Throws<ArgumentException>(() => new UnityPlayerAccountsSignInProvider(
                _accounts, _dispatcher, clientId));
            Assert.That(_accounts.Subscribers, Is.Zero);
            Assert.That(_accounts.Launches, Is.Zero);
        }

        private static async Task ExpectCanceledAsync(Task task)
        {
            try
            {
                await task;
                Assert.Fail("Expected canceled settled attempt.");
            }
            catch (OperationCanceledException)
            {
            }
        }

        private sealed class Accounts : IPlayerAccountService
        {
            public event Action SignedIn;
            public event Action SignedOut;
            public event Action<RequestFailedException> SignInFailed;
            internal Func<Task> Launch = () => Task.CompletedTask;
            internal int Launches;
            internal int SignOuts;
            internal bool IgnoreSignOut;
            internal string Token = "synthetic-upa-token";
            internal int Subscribers => (SignedIn?.GetInvocationList().Length ?? 0) +
                (SignInFailed?.GetInvocationList().Length ?? 0) + (SignedOut?.GetInvocationList().Length ?? 0);
            public string AccessToken => Token;
            public string IdToken => "unused";
            public string AccountPortalUrl => "unused";
            public IdToken IdTokenClaims => null;
            public bool IsSignedIn { get; private set; }

            public Task StartSignInAsync(bool isSigningUp = false)
            {
                Launches++;
                return Launch();
            }

            public Task RefreshTokenAsync() => throw new NotSupportedException();

            public void SignOut()
            {
                SignOuts++;
                if (!IgnoreSignOut)
                {
                    IsSignedIn = false;
                    SignedOut?.Invoke();
                }
            }

            internal void Succeed()
            {
                IsSignedIn = true;
                SignedIn?.Invoke();
            }

            internal void Fail()
            {
                SignInFailed?.Invoke(new RequestFailedException(1, "Synthetic provider failure."));
                IsSignedIn = false;
            }
        }
    }
}
