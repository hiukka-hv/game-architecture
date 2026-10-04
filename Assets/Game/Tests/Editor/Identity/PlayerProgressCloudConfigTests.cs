using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.PlayerProgress;
using UnityArchitect.Systems.Threading;

namespace Game.Tests
{
    public sealed class PlayerProgressCloudConfigTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object asset in _assets)
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
            _assets.Clear();
        }

        [Test]
        public async Task SelectedCloud_WhenTwoCloudsShareLogin_UsesOnlySelectedAuthorityAndBackend()
        {
            TestLoginConfig login = Login("editor");
            TestCloudConfig first = Cloud("first.cloud", login);
            TestCloudConfig second = Cloud("second.cloud", login);
            PlayerCloudConfig selection = Asset<PlayerCloudConfig>();
            Select(selection, first);
            PlayerCloudRuntime firstRuntime = selection.SelectedCloud.CreateRuntime("editor", new Dispatcher());
            Select(selection, second);
            PlayerCloudRuntime secondRuntime = selection.SelectedCloud.CreateRuntime("editor", new Dispatcher());
            foreach (PlayerCloudRuntime runtime in new[] { firstRuntime, secondRuntime })
            {
                await runtime.InitializeAsync();
                PlayerAuthenticationResult result = await runtime.SignInAsync("test.login");
                Assert.That(result.Session.Authority, Is.EqualTo(runtime.CloudId));
                Assert.That(runtime.TryCapture(out _), Is.False);
            }
            Assert.That(login.Creations, Is.EqualTo(2));
            Assert.That(first.ReaderCreations, Is.EqualTo(1));
            Assert.That(second.ReaderCreations, Is.EqualTo(1));
            Assert.That(first.LastProfileAuthority, Is.EqualTo("first.cloud"));
            Assert.That(second.LastProfileAuthority, Is.EqualTo("second.cloud"));
            Assert.That(firstRuntime.CloudId,
                Is.EqualTo("first.cloud"), "Editing selection must not retarget a live owner.");
            await firstRuntime.CloseAsync();
            await secondRuntime.CloseAsync();
        }

        [Test]
        public void CaptureLogins_WhenHostDiffers_FiltersWithoutCreatingProviders()
        {
            TestLoginConfig login = Login("android");
            TestCloudConfig cloud = Cloud("test.cloud", login);
            Assert.That(cloud.CaptureLogins("editor"), Is.Empty);
            Assert.That(cloud.CaptureLogins("android"), Has.Count.EqualTo(1));
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public void Validate_WhenCloudDoesNotSupportLogin_RejectsBeforeCreatingAnything()
        {
            TestLoginConfig login = Login("editor");
            TestCloudConfig cloud = Cloud("test.cloud", login);
            cloud.SupportedId = "other.login";
            Assert.That(Assert.Throws<InvalidOperationException>(cloud.Validate).Message,
                Does.Contain("test.cloud").And.Contain("test.login"));
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public void Validate_WhenLoginIsDuplicated_RejectsAmbiguousChoices()
        {
            TestLoginConfig login = Login("editor");
            Assert.Throws<InvalidOperationException>(() => Cloud("test.cloud", login, login).Validate());
        }

        [Test]
        public void Validate_WhenLoginReferenceMissing_ReportsIt()
        {
            Assert.Throws<InvalidOperationException>(() => Cloud("test.cloud",
                new PlayerLoginProviderConfig[] { null }).Validate());
        }

        [Test]
        public void Validate_WhenHostUnsupported_RejectsAuthoredConfiguration()
        {
            TestLoginConfig login = Login("unknown");
            Assert.Throws<InvalidOperationException>(login.Validate);
        }

        [Test]
        public void CaptureLogins_WhenOrderChanges_PreservesCapturedChoices()
        {
            TestLoginConfig first = Login("editor");
            TestLoginConfig second = Login("editor");
            second.Id = "second.login";
            TestCloudConfig cloud = Cloud("test.cloud", first, second);
            cloud.SupportedId = null;
            IReadOnlyList<PlayerLoginProviderConfig> captured = cloud.CaptureLogins("editor");
            SetLogins(cloud, second, first);
            Assert.That(captured[0], Is.SameAs(first));
            Assert.That(cloud.CaptureLogins("editor")[0], Is.SameAs(second));
        }

        [Test]
        public async Task SignInAsync_WhenAlreadySignedIn_RequiresLogoutWithoutClosingCurrentReader()
        {
            TestCloudConfig cloud = Cloud("test.cloud", Login("editor"));
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", new Dispatcher());
            await runtime.SignInAsync("test.login");
            runtime.TryCapture(out _);
            Assert.That((await runtime.SignInAsync("test.login")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.RequiresSignOut));
            Assert.That(cloud.Reader.Closes, Is.Zero);
            Assert.That(runtime.CurrentSession, Is.Not.Null);
            await runtime.CloseAsync();
        }

        [Test]
        public async Task SignOutAsync_WhenCloudReadStillOwned_DrainsBeforeChangingAccount()
        {
            TestCloudConfig cloud = Cloud("test.cloud", Login("editor"));
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", new Dispatcher());
            await runtime.SignInAsync("test.login");
            runtime.TryCapture(out _);
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            cloud.Reader.CloseGate = gate.Task;
            Task<PlayerAuthenticationResult> logout = runtime.SignOutAsync();
            Assert.That(logout.IsCompleted, Is.False);
            Assert.That(runtime.CurrentSession, Is.Null);
            Assert.That(runtime.TryCapture(out _), Is.False);
            Assert.That(cloud.Authentication.SignOuts, Is.Zero);
            Assert.That((await runtime.SignInAsync("test.login")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.Busy));
            gate.SetResult(true);
            Assert.That((await logout).Outcome, Is.EqualTo(PlayerAuthenticationOutcome.SignedOut));
            Assert.That(cloud.Authentication.SignOuts, Is.EqualTo(1));
            await runtime.CloseAsync();
        }

        [Test]
        public async Task SignOutAsync_WhenCloudDrainFails_KeepsIdentityAndBlocksReuse()
        {
            TestCloudConfig cloud = Cloud("test.cloud", Login("editor"));
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", new Dispatcher());
            await runtime.SignInAsync("test.login");
            runtime.TryCapture(out _);
            cloud.Reader.CloseGate = Task.FromException(new InvalidOperationException("synthetic"));
            Assert.That((await runtime.SignOutAsync()).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.RecoveryRequired));
            Assert.That(cloud.Authentication.SignOuts, Is.Zero);
            Assert.That(runtime.CurrentSession, Is.Null);
            try
            {
                await runtime.CloseAsync();
                Assert.Fail("A failed drain must not be treated as successful shutdown.");
            }
            catch (InvalidOperationException)
            {
            }
        }

        [Test]
        public async Task AccountSwitch_WhenExplicitLogoutCompletes_CreatesFreshCloudReader()
        {
            TestCloudConfig cloud = Cloud("test.cloud", Login("editor"));
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", new Dispatcher());
            await runtime.SignInAsync("test.login");
            Assert.That(cloud.ReaderCreations, Is.Zero, "Login must not load progress implicitly.");
            runtime.TryCapture(out _);
            await runtime.SignOutAsync();
            await runtime.SignInAsync("test.login");
            runtime.TryCapture(out _);
            Assert.That(cloud.ReaderCreations, Is.EqualTo(2));
            await runtime.CloseAsync();
            Assert.That((await runtime.SignInAsync("test.login")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.Closed));
        }

        [Test]
        public async Task LocalOnly_WhenNoCloudSelected_HasNoLoginOrCloudSideEffects()
        {
            PlayerCloudConfig selection = Asset<PlayerCloudConfig>();
            Assert.DoesNotThrow(selection.Validate);
            PlayerCloudRuntime runtime = PlayerCloudRuntime.CreateLocalOnly(new Dispatcher());
            await runtime.InitializeAsync();
            Assert.That(runtime.ProviderIds, Is.Empty);
            Assert.That(runtime.TryCapture(out _), Is.False);
            await runtime.CloseAsync();
        }

        [Test]
        public async Task Restore_WhenNoProviderCapability_LocalOnlyRemainsUnauthenticated()
        {
            PlayerCloudRuntime runtime = PlayerCloudRuntime.CreateLocalOnly(new Dispatcher());
            await runtime.InitializeAsync();
            Assert.That((await runtime.RestoreSessionAsync()).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.NoSavedSession));
            Assert.That(runtime.CurrentSession, Is.Null);
            Assert.That(runtime.TryCapture(out _), Is.False);
            await runtime.CloseAsync();
        }

        [Test]
        public async Task Restore_WhenOldCloudReaderStillOwned_DrainsBeforeRestoringIdentity()
        {
            TestCloudConfig cloud = Cloud("test.cloud", Login("editor"));
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", new Dispatcher());
            await runtime.SignInAsync("test.login");
            runtime.TryCapture(out _);
            cloud.Authentication.Invalidate();
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            cloud.Reader.CloseGate = gate.Task;
            Task<PlayerAuthenticationResult> restore = runtime.RestoreSessionAsync();
            Assert.That(cloud.Authentication.Restores, Is.Zero);
            Assert.That(runtime.TryCapture(out _), Is.False);
            Assert.That((await runtime.SignInAsync("test.login")).Outcome,
                Is.EqualTo(PlayerAuthenticationOutcome.Busy));
            gate.SetResult(true);
            Assert.That((await restore).Outcome, Is.EqualTo(PlayerAuthenticationOutcome.SignedIn));
            Assert.That(cloud.Authentication.Restores, Is.EqualTo(1));
            Assert.That(runtime.CurrentSession.Authority, Is.EqualTo("test.cloud"));
            await runtime.CloseAsync();
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        private TestLoginConfig Login(string host)
        {
            TestLoginConfig login = Asset<TestLoginConfig>();
            JsonUtility.FromJsonOverwrite("{\"enabledHosts\":[\"" + host + "\"]}", login);
            return login;
        }

        private TestCloudConfig Cloud(string id, params PlayerLoginProviderConfig[] logins)
        {
            TestCloudConfig cloud = Asset<TestCloudConfig>();
            cloud.Id = id;
            SetLogins(cloud, logins);
            return cloud;
        }

        private static void SetLogins(PlayerProgressCloudConfig cloud, params PlayerLoginProviderConfig[] logins)
        {
            SerializedObject serialized = new SerializedObject(cloud);
            SerializedProperty list = serialized.FindProperty("loginProviders");
            list.arraySize = logins.Length;
            for (int i = 0; i < logins.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = logins[i];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Select(PlayerCloudConfig selection, PlayerProgressCloudConfig cloud)
        {
            SerializedObject serialized = new SerializedObject(selection);
            serialized.FindProperty("selectedCloud").objectReferenceValue = cloud;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public sealed class TestLoginConfig : PlayerLoginProviderConfig
        {
            internal string Id = "test.login";
            internal int Creations;
            public override string ProviderId => Id;
            public override string DisplayName => "Test login";
            public override bool SupportsHost(string hostId) => hostId == "editor" || hostId == "android";
            public override string GetUnavailableReason() => string.Empty;
            public override IPlayerLoginProvider CreateProvider(IMainThreadDispatcher dispatcher)
            {
                Creations++;
                return new LoginProvider(Id);
            }
        }

        public sealed class TestCloudConfig : PlayerProgressCloudConfig
        {
            internal string Id;
            internal string SupportedId = "test.login";
            internal Authentication Authentication;
            internal Reader Reader;
            internal int ReaderCreations;
            internal string LastProfileAuthority;
            public override string CloudId => Id;
            public override bool SupportsLogin(string providerId) => SupportedId == null || providerId == SupportedId;
            public override PlayerCloudRuntime CreateRuntime(string hostId, IMainThreadDispatcher dispatcher)
            {
                IReadOnlyList<PlayerLoginProviderConfig> logins = CaptureLogins(hostId);
                Authentication = new Authentication(Id, logins[0].CreateProvider(dispatcher));
                return new PlayerCloudRuntime(Id, Authentication, () => Task.CompletedTask, () => string.Empty,
                    session =>
                    {
                        ReaderCreations++;
                        LastProfileAuthority = session.Authority;
                        Reader = new Reader();
                        return Reader;
                    }, dispatcher);
            }
        }

        internal sealed class LoginProvider : IPlayerLoginProvider
        {
            internal LoginProvider(string id) => Id = id;
            public string Id { get; }
            public bool HasPendingWork => false;
            public bool RequiresRecovery => false;
            public Task<PlayerLoginCredential> SignInAsync(CancellationToken cancellationToken) =>
                Task.FromResult(new PlayerLoginCredential(Id, "access.token", "synthetic"));
            public Task SignOutAsync() => Task.CompletedTask;
            public Task CloseAsync() => Task.CompletedTask;
        }

        internal sealed class Authentication : IPlayerAuthenticationService, IPlayerAuthenticationSessionRestorer
        {
            private readonly string _authority;
            private readonly IPlayerLoginProvider _login;
            internal int SignOuts;
            internal int Restores;
            internal void Invalidate() => CurrentSession = null;
            public Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken token = default)
            {
                Restores++;
                CurrentSession = new PlayerAuthenticationSession(_authority, "environment", "player", _login.Id);
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn,
                    CurrentSession));
            }
            internal Authentication(string authority, IPlayerLoginProvider login)
            {
                _authority = authority;
                _login = login;
            }
            public IReadOnlyList<string> ProviderIds => new[] { _login.Id };
            public PlayerAuthenticationSession CurrentSession { get; private set; }
            public bool IsBusy => false;
            public bool RequiresRecovery => false;
            public async Task<PlayerAuthenticationResult> SignInAsync(string providerId,
                CancellationToken cancellationToken)
            {
                using (PlayerLoginCredential credential = await _login.SignInAsync(cancellationToken))
                {
                    Assert.That(credential.Secret, Is.EqualTo("synthetic"));
                    CurrentSession = new PlayerAuthenticationSession(_authority, "environment", "player", providerId);
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn, CurrentSession);
                }
            }
            public async Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken cancellationToken)
            {
                SignOuts++;
                await _login.SignOutAsync();
                CurrentSession = null;
                return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedOut);
            }
            public Task CloseAsync() => _login.CloseAsync();
        }

        internal sealed class Reader : IPlayerProgressCloudSession
        {
            internal Task CloseGate = Task.CompletedTask;
            internal int Closes;
            public bool TryCapture(out IPlayerProgressCloudReadOperation operation)
            {
                operation = null;
                return false;
            }
            public Task StopAndDrainAsync() => CloseGate;
            public void Resume() { }
            public Task CloseAsync()
            {
                Closes++;
                return CloseGate;
            }
        }

        private sealed class Dispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;
            public bool TryPost(Action action) { action(); return true; }
            public void Post(Action action) => action();
            public Task InvokeAsync(Action action, CancellationToken cancellationToken = default)
            {
                action();
                return Task.CompletedTask;
            }
            public Task<T> InvokeAsync<T>(Func<T> action, CancellationToken cancellationToken = default)
                => Task.FromResult(action());
        }
    }
}
