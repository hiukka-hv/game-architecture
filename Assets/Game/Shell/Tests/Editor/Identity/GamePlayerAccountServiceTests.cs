using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Logging;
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
                "Assets/Game/Shell/Persistent/Scenes/Persistent.unity");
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
        public async Task Start_WhenInitializationThrows_RecordsOnlySanitizedFailure()
        {
            GamePlayerAccountService service = Create(start: () =>
                Task.FromException(new InvalidOperationException("private account secret")));
            service.Start();
            await service.ShutdownAsync();
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.unavailable"));
            Assert.That(service.LastDiagnostic, Is.Not.Null);
            Assert.That(service.LastDiagnostic.Operation, Is.EqualTo("Startup"));
            Assert.That(service.LastDiagnostic.ExceptionType, Is.EqualTo("InvalidOperationException"));
            Assert.That(service.LastDiagnostic.ToString(), Does.Not.Contain("private account secret"));
        }

        [Test]
        public async Task SignIn_WhenCheckpointThrows_RecordsSanitizedCommandFailure()
        {
            GamePlayerAccountService service = Create(checkpoint: token =>
                Task.FromException<bool>(new InvalidOperationException("private session token")));
            service.Start();
            await service.SignInAsync("test.provider", default);
            Assert.That(service.LastDiagnostic.Operation, Is.EqualTo("SignIn"));
            Assert.That(service.LastDiagnostic.Stage, Is.EqualTo("Checkpoint"));
            Assert.That(service.LastDiagnostic.ToString(), Does.Not.Contain("private session token"));
            Assert.That(service.Capture().MessageKey, Is.EqualTo("ui.account.failed"));
            await service.ShutdownAsync();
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

        [Test]
        public async Task Shutdown_WhenStartupReenters_DrainsStartupBeforeClosingAuthentication()
        {
            GamePlayerAccountService service = null;
            Task close = null;
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            service = Create(start: () =>
            {
                close = service.ShutdownAsync().AsTask();
                return gate.Task;
            });

            service.Start();
            try
            {
                Assert.That(close, Is.Not.Null);
                Assert.That(close.IsCompleted, Is.False);
                Assert.That(_authentication.Closes, Is.Zero);
            }
            finally
            {
                gate.TrySetResult(true);
                await service.ShutdownAsync();
            }

            Assert.That(_authentication.Closes, Is.EqualTo(1));
        }

        [Test]
        public async Task Shutdown_WhenCheckpointReenters_WaitsForCommand()
        {
            GamePlayerAccountService service = null;
            Task close = null;
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            service = Create(checkpoint: token =>
            {
                close = service.ShutdownAsync().AsTask();
                return gate.Task;
            });
            service.Start();
            Task command = service.SignInAsync("test.provider", default);
            try
            {
                Assert.That(close, Is.Not.Null);
                Assert.That(close.IsCompleted, Is.False);
                Assert.That(_authentication.Closes, Is.Zero);
            }
            finally
            {
                gate.TrySetResult(true);
                await command;
                await service.ShutdownAsync();
            }

            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(_authentication.Closes, Is.EqualTo(1));
        }

        private GamePlayerAccountService Create(Func<CancellationToken, Task<bool>> checkpoint = null,
            Func<Task> start = null, Func<string> reason = null, PlayerAccountTimingConfig timing = null) =>
            new GamePlayerAccountService(_authentication, start ?? (() => Task.CompletedTask),
                reason ?? (() => string.Empty), checkpoint ?? (token =>
                {
                    _checkpoints++;
                    Assert.That(_authentication.SignIns + _authentication.SignOuts, Is.EqualTo(_checkpoints - 1));
                    return Task.FromResult(true);
                }), _config, CreateCatalog(), "editor", timing);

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

        [Test]
        public void Timing_WhenDefaultsOrCustom_PreservesIndependentValidatedDurations()
        {
            PlayerAccountTimingConfig defaults = new PlayerAccountTimingConfig();
            Assert.That(defaults.RestoreTimeout, Is.EqualTo(TimeSpan.FromSeconds(120)));
            Assert.That(defaults.CommandTimeout, Is.EqualTo(TimeSpan.FromSeconds(120)));
            PlayerAccountTimingConfig custom = new PlayerAccountTimingConfig(3, 7);
            Assert.That(custom.RestoreTimeout, Is.EqualTo(TimeSpan.FromSeconds(3)));
            Assert.That(custom.CommandTimeout, Is.EqualTo(TimeSpan.FromSeconds(7)));
        }

        [TestCase(0d)]
        [TestCase(-1d)]
        [TestCase(0.0001d)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.MaxValue)]
        public void Timing_WhenInvalid_RejectsConstructorAndSerializedConfiguration(double value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerAccountTimingConfig(value, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlayerAccountTimingConfig(1, value));
            PlayerAccountTimingConfig config = new PlayerAccountTimingConfig();
            typeof(PlayerAccountTimingConfig).GetField("commandTimeoutSeconds",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(config, value);
            Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(() => Create(timing: config));
        }

        [Test]
        public async Task Command_WhenDeadlineExpiresDuringCheckpoint_CancelsBeforeProvider()
        {
            TaskCompletionSource<bool> checkpoint = new TaskCompletionSource<bool>();
            CancellationToken captured = default;
            PlayerAccountTimingConfig timing = new PlayerAccountTimingConfig(30, 0.02);
            GamePlayerAccountService service = Create(token => { captured = token; return checkpoint.Task; },
                timing: timing);
            service.Start();
            Task command = service.SignInAsync("test.provider", default);
            try
            {
                await WaitUntil(() => captured.IsCancellationRequested);
                Assert.That(command.IsCompleted, Is.False, "Cancellation cannot abandon checkpoint ownership.");
                await service.SignInAsync("test.provider", default);
                Assert.That(_authentication.SignIns, Is.Zero);
            }
            finally
            {
                checkpoint.TrySetResult(true);
                await command;
                await service.ShutdownAsync();
            }
            Assert.That(_authentication.SignIns, Is.Zero);
        }

        [Test]
        public async Task Restore_WhenDeadlineExpires_WaitsForDrainAndAllowsRetry()
        {
            _authentication.RestoreGate = new TaskCompletionSource<bool>();
            GamePlayerAccountService service = Create(timing: new PlayerAccountTimingConfig(0.02, 30));
            service.Start();
            try
            {
                await WaitUntil(() => _authentication.RestoreToken.IsCancellationRequested);
                Assert.That(service.Capture().IsRestoring, Is.True);
                Assert.That(service.Capture().IsBusy, Is.True);
                await service.SignInAsync("test.provider", default);
                Assert.That(_authentication.SignIns, Is.Zero);
                _authentication.RestoreGate.SetResult(true);
                await WaitUntil(() => !service.Capture().IsBusy);
                Assert.That(service.Capture().CanRetryRestore, Is.True);
                _authentication.RestoreGate = null;
                await service.RetryRestoreAsync(default);
                Assert.That(_authentication.Restores, Is.EqualTo(2));
            }
            finally
            {
                _authentication.RestoreGate?.TrySetResult(true);
                await service.ShutdownAsync();
            }
        }

        [Test]
        public async Task Command_WhenSdkPending_TimeoutKeepsOwnershipAndCapturedPolicy()
        {
            PlayerAccountTimingConfig timing = new PlayerAccountTimingConfig(30, 0.02);
            GamePlayerAccountService service = Create(timing: timing);
            JsonUtility.FromJsonOverwrite("{\"commandTimeoutSeconds\":30}", timing);
            _authentication.SignInGate = new TaskCompletionSource<bool>();
            service.Start();
            Task command = service.SignInAsync("test.provider", default);
            Task shutdown = null;
            try
            {
                await WaitUntil(() => _authentication.SignInToken.IsCancellationRequested);
                shutdown = service.ShutdownAsync().AsTask();
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(_authentication.Closes, Is.Zero);
            }
            finally
            {
                _authentication.SignInGate.TrySetResult(true);
                await command;
                if (shutdown != null)
                {
                    await shutdown;
                }
                else
                {
                    await service.ShutdownAsync();
                }
            }
            Assert.That(_authentication.Closes, Is.EqualTo(1));
            Assert.That(service.Capture().Session, Is.Null);
        }

        [Test]
        public async Task Installer_WhenTimingSerialized_PassesCapturedPolicyToAccountService()
        {
            Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture fixture =
                await Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture.CreateAsync();
            GameObject host = new GameObject("Account timing composition test");
            try
            {
                PlayerAccountInstaller installer = host.AddComponent<PlayerAccountInstaller>();
                JsonUtility.FromJsonOverwrite(
                    "{\"timing\":{\"restoreTimeoutSeconds\":3,\"commandTimeoutSeconds\":7}}", installer);
                ApplicationBuilder builder = new ApplicationBuilder();
                builder.Services.AddSingleton<IMainThreadDispatcher>(new PlayerProgressCloudConfigTests.Dispatcher());
                builder.Services.AddSingleton<GamePlayerProgressService>(fixture.Context.Owner);
                builder.Services.AddSingleton<GamePlayerProgressLoadFlow>(
                    new GamePlayerProgressLoadFlow(fixture.Context.Owner));
                builder.Services.AddSingleton<IVersionedSaveService>(fixture.Context.Save);
                builder.Services.AddSingleton<ILogService>(new TestLog());
                ((IModule)installer).ConfigureServices(builder.Services);
                JsonUtility.FromJsonOverwrite(
                    "{\"timing\":{\"restoreTimeoutSeconds\":30,\"commandTimeoutSeconds\":70}}", installer);
                using (IApplication application = builder.Build())
                {
                    GamePlayerAccountService service = application.Services.GetRequiredService<GamePlayerAccountService>();
                    Assert.That(typeof(GamePlayerAccountService).GetField("_restoreTimeout",
                        BindingFlags.Instance | BindingFlags.NonPublic).GetValue(service),
                        Is.EqualTo(TimeSpan.FromSeconds(3)));
                    Assert.That(typeof(GamePlayerAccountService).GetField("_commandTimeout",
                        BindingFlags.Instance | BindingFlags.NonPublic).GetValue(service),
                        Is.EqualTo(TimeSpan.FromSeconds(7)));
                    await service.ShutdownAsync();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                await fixture.DisposeAsync();
            }
        }

        internal static async Task WaitUntil(Func<bool> ready)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (!ready() && DateTime.UtcNow < deadline)
            {
                await Task.Delay(5);
            }
            Assert.That(ready(), Is.True, "The expected account transition did not settle before the deadline.");
        }

        private sealed class TestLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => false;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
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
            internal CancellationToken RestoreToken;
            internal CancellationToken SignInToken;
            internal TaskCompletionSource<bool> SignInGate;
            public async Task<PlayerAuthenticationResult> RestoreSessionAsync(CancellationToken token = default)
            {
                Restores++;
                RestoreToken = token;
                if (RestoreGate != null)
                {
                    await RestoreGate.Task;
                }
                if (token.IsCancellationRequested)
                {
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Canceled);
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
            public async Task<PlayerAuthenticationResult> SignInAsync(string id, CancellationToken token = default)
            {
                SignIns++;
                SignInToken = token;
                if (SignInGate != null)
                {
                    await SignInGate.Task;
                }
                if (token.IsCancellationRequested)
                {
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.Canceled);
                }
                if (ReturnCleanupPending)
                {
                    IsBusy = true;
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.CleanupPending);
                }
                if (RejectWithSignOut)
                {
                    return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.RequiresSignOut);
                }
                CurrentSession = new PlayerAuthenticationSession("test", "sandbox", Subject, id);
                return new PlayerAuthenticationResult(PlayerAuthenticationOutcome.SignedIn, CurrentSession);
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
