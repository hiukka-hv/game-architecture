using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using Checks = UnityArchitect.Authentication.Tests.UnityPlayerAuthenticationServiceTests;

namespace UnityArchitect.Authentication.Tests
{
    public sealed class UnityAuthenticationLoginAdapterTests
    {
        [TestCase(false)]
        [TestCase(true)]
        public async Task SignInAsync_WhenExchangeSettles_ReleasesCredential(bool fail)
        {
            Login login = new Login();
            int exchanges = 0;
            UnityAuthenticationLoginAdapter adapter = Create(login, (sdk, credential) =>
            {
                exchanges++;
                Assert.That(credential.Secret, Is.EqualTo("synthetic"));
                return fail
                    ? Task.FromException(new InvalidOperationException("private response")) : Task.CompletedTask;
            });
            Task task = adapter.SignInAsync(Sdk(), default);
            if (fail)
            {
                await Checks.ExpectFailureAsync(task);
            }
            else
            {
                await task;
            }
            Assert.That(exchanges, Is.EqualTo(1));
            Assert.Throws<ObjectDisposedException>(() => { string value = login.Credential.Secret; });
            Assert.That(login.Credential.ToString(), Does.Not.Contain("synthetic"));
            await adapter.CloseAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCredentialBelongsToAnotherLogin_RejectsBeforeExchange()
        {
            Login login = new Login { Credential = new PlayerLoginCredential("other", "access.token", "synthetic") };
            int exchanges = 0;
            UnityAuthenticationLoginAdapter adapter = Create(login, (sdk, credential) =>
            {
                exchanges++;
                return Task.CompletedTask;
            });
            await Checks.ExpectFailureAsync(adapter.SignInAsync(Sdk(), default));
            Assert.That(exchanges, Is.Zero);
            Assert.That(adapter.HasPendingWork, Is.False);
            await adapter.CloseAsync();
        }

        [Test]
        public async Task CloseAsync_WhenExchangePending_RetainsOwnedWorkUntilSettlement()
        {
            Login login = new Login();
            TaskCompletionSource<bool> gate = Checks.NewGate();
            UnityAuthenticationLoginAdapter adapter = Create(login, (sdk, credential) => gate.Task);
            Task signIn = adapter.SignInAsync(Sdk(), default);
            Task close = adapter.CloseAsync();
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(adapter.HasPendingWork, Is.True);
            Assert.That(login.Closes, Is.Zero);
            gate.SetResult(true);
            try
            {
                await signIn;
                Assert.Fail("Close must cancel publication after the exchange settles.");
            }
            catch (OperationCanceledException)
            {
            }
            await close;
            Assert.That(login.Closes, Is.EqualTo(1));
            Assert.That(adapter.HasPendingWork, Is.False);
        }

        [Test]
        public async Task SignInAsync_WhenCloudExchangeIsReplaced_ReusesLoginContract()
        {
            string destination = null;
            foreach (string cloud in new[] { "first", "second" })
            {
                Login login = new Login();
                UnityAuthenticationLoginAdapter adapter = Create(login, (sdk, credential) =>
                {
                    destination = cloud;
                    return Task.CompletedTask;
                });
                await adapter.SignInAsync(Sdk(), default);
                Assert.That(destination, Is.EqualTo(cloud));
                await adapter.CloseAsync();
            }
        }

        [Test]
        public async Task CloseAsync_WhenExchangeRequestsCloseReentrantly_JoinsBeforeClosingLogin()
        {
            Login login = new Login();
            TaskCompletionSource<bool> gate = Checks.NewGate();
            UnityAuthenticationLoginAdapter adapter = null;
            Task close = null;
            adapter = Create(login, (sdk, credential) =>
            {
                close = adapter.CloseAsync();
                return gate.Task;
            });
            Task signIn = adapter.SignInAsync(Sdk(), default);
            Assert.That(close, Is.Not.Null);
            Assert.That(close.IsCompleted, Is.False);
            Assert.That(login.Closes, Is.Zero);
            gate.SetResult(true);
            try
            {
                await signIn;
                Assert.Fail("The reentrant close must cancel publication.");
            }
            catch (OperationCanceledException)
            {
            }
            await close;
            Assert.That(login.Closes, Is.EqualTo(1));
        }

        private static IAuthenticationService Sdk() =>
            DispatchProxy.Create<IAuthenticationService, Checks.AuthenticationProxy>();

        private static UnityAuthenticationLoginAdapter Create(Login login,
            Func<IAuthenticationService, PlayerLoginCredential, Task> exchange) =>
            new UnityAuthenticationLoginAdapter(login, new Checks.Dispatcher(), exchange);

        private sealed class Login : IPlayerLoginProvider
        {
            internal PlayerLoginCredential Credential
                = new PlayerLoginCredential("test.login", "access.token", "synthetic");
            internal int Closes;
            public string Id => "test.login";
            public bool HasPendingWork => false;
            public bool RequiresRecovery => false;
            public Task<PlayerLoginCredential> SignInAsync(CancellationToken cancellationToken)
                => Task.FromResult(Credential);
            public Task SignOutAsync() => Task.CompletedTask;
            public Task CloseAsync()
            {
                Closes++;
                return Task.CompletedTask;
            }
        }
    }
}
