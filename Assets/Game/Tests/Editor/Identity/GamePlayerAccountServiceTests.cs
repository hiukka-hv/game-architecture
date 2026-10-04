using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityArchitect.Platforms.Unity.Scene;
using UnityEngine;
using UnityArchitect.Systems.Authentication;

namespace Game.Tests
{
    public sealed class GamePlayerAccountServiceTests
    {
        private GameLoginProviderConfig _config;
        private FakeAuthentication _authentication;
        private int _checkpoints;

        [SetUp]
        public void SetUp()
        {
            _config = CreateConfig();
            _authentication = new FakeAuthentication();
            _checkpoints = 0;
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(_config);

        [Test]
        public void PersistentScene_WhenImported_RegistersAccountInstallerInSharedScope()
        {
            UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenPreviewScene(
                "Assets/Game/Scenes/Application/Persistent.unity");
            try
            {
                GameObject[] roots = scene.GetRootGameObjects();
                foreach (Transform transform in roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)))
                {
                    Assert.That(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject),
                        Is.Zero, transform.name + " has an unresolved component.");
                }
                PlayerAccountInstaller[] installers = roots.SelectMany(root =>
                    root.GetComponentsInChildren<PlayerAccountInstaller>(true)).ToArray();
                Assert.That(installers, Has.Length.EqualTo(1));
                PlayerAccountInstaller installer = installers[0];
                Assert.That(installer.enabled && installer.gameObject.activeInHierarchy, Is.True);
                Assert.That(installer.GetComponentInParent<UnitySharedSceneServiceScope>(), Is.Not.Null);
                Assert.That(installer.Dependencies, Does.Contain(typeof(PlayerProgressInstaller)));
                SerializedObject serialized = new SerializedObject(installer);
                PlayerCloudConfig selection = serialized.FindProperty("cloud").objectReferenceValue
                    as PlayerCloudConfig;
                Assert.That(selection, Is.Not.Null);
                Assert.That(selection.SelectedCloud, Is.TypeOf<UnityPlayerProgressCloudConfig>());
                Assert.DoesNotThrow(selection.Validate);
                Assert.That(selection.SelectedCloud.CaptureLogins("editor"), Has.Count.EqualTo(1));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public async Task SignInAsync_WhenLocalCheckpointFails_DoesNotChangeIdentity()
        {
            GamePlayerAccountService service = Create(checkpoint: token => Task.FromResult(false));
            service.Start();
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.local_save_failed"));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCheckpointPending_RejectsOverlappingCommands()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            GamePlayerAccountService service = Create(checkpoint: token => gate.Task);
            service.Start();
            Task first = service.SignInAsync("test.provider", default);
            await service.SignInAsync("test.provider", default);
            Assert.That(service.Capture().IsBusy, Is.True);
            Assert.That(_authentication.SignIns, Is.Zero);
            gate.SetResult(true);
            await first;
            Assert.That(_authentication.SignIns, Is.EqualTo(1));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task SignInAsync_WhenCanceledDuringCheckpoint_DoesNotLaunchAuthentication()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            GamePlayerAccountService service = Create(checkpoint: token => gate.Task);
            service.Start();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task pending = service.SignInAsync("test.provider", cancellation.Token);
                cancellation.Cancel();
                gate.SetResult(true);
                await pending;
            }
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.canceled"));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task SignInAsync_WhenSwitchingAccounts_CheckpointsBeforeEachTransition()
        {
            GamePlayerAccountService service = Create();
            service.Start();
            await service.SignInAsync("test.provider", default);
            Assert.That(service.Capture().Session.SubjectId, Is.EqualTo("A"));
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.EqualTo(1));
            await service.SignOutAsync(default);
            Assert.That(service.Capture().Session, Is.Null);
            _authentication.Subject = "B";
            await service.SignInAsync("test.provider", default);
            Assert.That(service.Capture().Session.SubjectId, Is.EqualTo("B"));
            Assert.That(_checkpoints, Is.EqualTo(3));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task SignOutAsync_WhenLocalCheckpointFails_KeepsPreviousAccount()
        {
            bool canSave = true;
            GamePlayerAccountService service = Create(checkpoint: token => Task.FromResult(canSave));
            service.Start();
            await service.SignInAsync("test.provider", default);
            canSave = false;
            await service.SignOutAsync(default);
            Assert.That(_authentication.SignOuts, Is.Zero);
            Assert.That(service.Capture().Session.SubjectId, Is.EqualTo("A"));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Capture_WhenProviderUnavailable_DisablesChoiceWithoutSdkCall()
        {
            GamePlayerAccountService service = Create(reason: () => "Configure Client ID.");
            service.Start();
            Assert.That(service.Capture().Choices[0].CanSignIn, Is.False);
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.Zero);
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Start_WhenInitializationPending_DoesNotRepeatOrEnableProvider()
        {
            int starts = 0;
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            GamePlayerAccountService service = Create(start: () => { starts++; return gate.Task; });
            service.Start();
            service.Start();
            Assert.That(service.Capture().IsBusy, Is.True);
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.Zero);
            gate.SetResult(true);
            await Task.Yield();
            Assert.That(starts, Is.EqualTo(1));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task ShutdownAsync_WhenCheckpointPending_CancelsIntentAndClosesOnce()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            GamePlayerAccountService service = Create(checkpoint: token => gate.Task);
            service.Start();
            Task signIn = service.SignInAsync("test.provider", default);
            Task close = service.ShutdownAsync().AsTask();
            Assert.That(close.IsCompleted, Is.False);
            gate.SetResult(true);
            await signIn;
            await close;
            await service.ShutdownAsync();
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(_authentication.Closes, Is.EqualTo(1));
        }

        [Test]
        public async Task Capture_WhenOldSdkSessionRequiresLogout_OffersExplicitSignOut()
        {
            _authentication.RejectWithSignOut = true;
            GamePlayerAccountService service = Create();
            service.Start();
            await service.SignInAsync("test.provider", default);
            Assert.That(service.Capture().CanSignOut, Is.True);
            await service.SignOutAsync(default);
            Assert.That(_authentication.SignOuts, Is.EqualTo(1));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Capture_WhenSdkStillCleaning_BlocksNewProvider()
        {
            GamePlayerAccountService service = Create();
            service.Start();
            _authentication.IsBusy = true;
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(service.Capture().IsBusy, Is.True);
            _authentication.IsBusy = false;
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Capture_WhenCanceledSdkSettles_StopsShowingPendingCleanup()
        {
            _authentication.ReturnCleanupPending = true;
            GamePlayerAccountService service = Create();
            service.Start();
            await service.SignInAsync("test.provider", default);
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.cleanup_pending"));
            Assert.That(service.Capture().IsBusy, Is.True);
            _authentication.IsBusy = false;
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.canceled"));
            Assert.That(service.Capture().IsBusy, Is.False);
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Capture_WhenAuthenticationIsInvalidated_DoesNotKeepSignedInStatus()
        {
            GamePlayerAccountService service = Create();
            service.Start();
            await service.SignInAsync("test.provider", default);
            _authentication.Invalidate();
            Assert.That(service.Capture().Session, Is.Null);
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.session_ended"));
            await service.ShutdownAsync();
        }

        private GamePlayerAccountService Create(Func<CancellationToken, Task<bool>> checkpoint = null,
            Func<Task> start = null, Func<string> reason = null) =>
            new GamePlayerAccountService(_authentication, start ?? (() => Task.CompletedTask),
                reason ?? (() => string.Empty), checkpoint ?? (token =>
                {
                    _checkpoints++;
                    Assert.That(_authentication.SignIns + _authentication.SignOuts, Is.EqualTo(_checkpoints - 1));
                    return Task.FromResult(true);
                }), _config, CreateCatalog(), "editor");

        [Test]
        public async Task Start_WhenSavedSessionRestores_ShowsIdentityWithoutInteractiveLogin()
        {
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.SignedIn;
            GamePlayerAccountService service = Create();
            service.Start();
            Assert.That(service.Capture().Session.SubjectId, Is.EqualTo("A"));
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.signed_in"));
            Assert.That(service.Capture().CanSignOut, Is.True);
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(_authentication.Restores, Is.EqualTo(1));
            Assert.That(_checkpoints, Is.Zero);
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Start_WhenRestoreUnavailable_OffersRetryOrSignOutAndBlocksInteractiveLogin()
        {
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.RestoreUnavailable;
            GamePlayerAccountService service = Create();
            service.Start();
            Assert.That(service.Capture().Session, Is.Null);
            Assert.That(service.Capture().CanRetryRestore, Is.True);
            Assert.That(service.Capture().CanSignOut, Is.True);
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.Zero);
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.SignedIn;
            await service.RetryRestoreAsync(default);
            Assert.That(service.Capture().Session.SubjectId, Is.EqualTo("A"));
            Assert.That(service.Capture().CanRetryRestore, Is.False);
            await service.SignOutAsync(default);
            Assert.That(service.Capture().CanRetryRestore, Is.False);
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Start_WhenSessionExpired_OffersFreshLoginWithoutClaimingIdentity()
        {
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.SessionExpired;
            GamePlayerAccountService service = Create();
            service.Start();
            Assert.That(service.Capture().Session, Is.Null);
            Assert.That(service.Capture().CanRetryRestore, Is.False);
            Assert.That(service.Capture().CanSignOut, Is.False);
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.session_expired"));
            await service.SignInAsync("test.provider", default);
            Assert.That(_authentication.SignIns, Is.EqualTo(1));
            await service.ShutdownAsync();
        }

        [Test]
        public async Task Shutdown_WhenRestorePending_DrainsAndHidesLateSession()
        {
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.SignedIn;
            _authentication.RestoreGate = new TaskCompletionSource<bool>();
            GamePlayerAccountService service = Create();
            service.Start();
            Assert.That(service.Capture().IsRestoring, Is.True);
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.restoring"));
            Task shutdown = service.ShutdownAsync().AsTask();
            Assert.That(shutdown.IsCompleted, Is.False);
            _authentication.RestoreGate.SetResult(true);
            await shutdown;
            Assert.That(service.Capture().Session, Is.Null);
            Assert.That(_authentication.Closes, Is.EqualTo(1));
        }

        internal static GameLoginProviderConfig CreateConfig()
        {
            GameLoginProviderConfig config = ScriptableObject.CreateInstance<GameLoginProviderConfig>();
            JsonUtility.FromJsonOverwrite("{\"hosts\":[{\"id\":\"editor\",\"providers\":[" +
                "{\"id\":\"test.provider\",\"isEnabled\":true}]}]}", config);
            return config;
        }

        internal static GameLoginProviderCatalog CreateCatalog() => new GameLoginProviderCatalog(new[]
        {
            new GameLoginProviderCatalog.Provider("test.provider", "Test provider", new[] { "editor" })
        });

        internal sealed class FakeAuthentication : IPlayerAuthenticationService, IPlayerAuthenticationSessionRestorer
        {
            public IReadOnlyList<string> ProviderIds { get; } = new[] { "test.provider" };
            public PlayerAuthenticationSession CurrentSession { get; private set; }
            public bool IsBusy { get; set; }
            public bool RequiresRecovery { get; set; }
            internal PlayerAuthenticationOutcome RestoreOutcome = PlayerAuthenticationOutcome.NoSavedSession;
            internal TaskCompletionSource<bool> RestoreGate;
            internal int Restores;
            public async Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken token = default)
            {
                Restores++;
                if (RestoreGate != null)
                {
                    await RestoreGate.Task;
                }
                if (RestoreOutcome == PlayerAuthenticationOutcome.SignedIn)
                {
                    CurrentSession = new PlayerAuthenticationSession("test", "sandbox", Subject, "test.provider");
                }
                return new PlayerAuthenticationResult(RestoreOutcome,
                    RestoreOutcome == PlayerAuthenticationOutcome.SignedIn ? CurrentSession : null);
            }
            internal int SignIns;
            internal int SignOuts;
            internal int Closes;
            internal string Subject = "A";
            internal bool RejectWithSignOut;
            internal bool ReturnCleanupPending;
            public Task<PlayerAuthenticationResult> SignInAsync(string id, CancellationToken token = default)
            {
                SignIns++;
                if (ReturnCleanupPending)
                {
                    IsBusy = true;
                    return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.CleanupPending));
                }
                if (RejectWithSignOut)
                {
                    return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.RequiresSignOut));
                }
                CurrentSession = new PlayerAuthenticationSession("test", "sandbox", Subject, id);
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn,
                    CurrentSession));
            }
            public Task<PlayerAuthenticationResult> SignOutAsync(CancellationToken token = default)
            {
                SignOuts++;
                CurrentSession = null;
                return Task.FromResult(new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedOut));
            }
            internal void Invalidate() => CurrentSession = null;

            public Task CloseAsync()
            {
                Closes++;
                CurrentSession = null;
                return Task.CompletedTask;
            }
        }
    }
}
