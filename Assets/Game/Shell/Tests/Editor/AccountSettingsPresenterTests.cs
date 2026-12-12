using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Game.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Localization;

namespace Game.Tests
{
    public sealed class AccountSettingsPresenterTests
    {
        private GameLoginProviderConfig _config;
        private GamePlayerAccountServiceTests.FakeAuthentication _authentication;
        private GamePlayerAccountService _service;
        private View _view;
        private AccountSettingsPresenter _presenter;

        [SetUp]
        public void SetUp()
        {
            _config = GamePlayerAccountServiceTests.CreateConfig();
            _authentication = new GamePlayerAccountServiceTests.FakeAuthentication();
            _view = new View();
        }

        [TearDown]
        public async Task TearDown()
        {
            _presenter?.Dispose();
            if (_service != null)
            {
                await _service.ShutdownAsync();
            }
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Cloud_WhenCapacityBlocked_ShowsRecheckAndDisablesSave(bool isUpload)
        {
            Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture fixture =
                await Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture.CreateAsync();
            try
            {
                await fixture.LoadAsync();
                if (isUpload)
                {
                    await fixture.Context.SeedAsync(12);
                    fixture.Remote.RejectCapacity = true;
                    await fixture.Service.SaveAsync();
                }
                else
                {
                    fixture.Remote.Result = new UnityArchitect.Systems.PlayerProgress.PlayerProgressCloudReadResult(
                        fixture.Profile,
                        UnityArchitect.Systems.PlayerProgress.PlayerProgressCloudReadStatus.LimitExceeded,
                        Array.Empty<UnityArchitect.Systems.PlayerProgress.PlayerProgressCloudCandidate>());
                    await fixture.Service.CheckAsync();
                }
                _service = new GamePlayerAccountService(fixture.Authentication, () => Task.CompletedTask,
                    () => string.Empty, token => Task.FromResult(true), _config,
                    GamePlayerAccountServiceTests.CreateCatalog(), "editor");
                _service.Start();
                _presenter = new AccountSettingsPresenter(_view, _service, new Localization(),
                    fixture.Service, fixture.Routes);
                _presenter.Initialize();
                _presenter.Activate();
                _view.Open();
                Assert.That(_view.CloudStatus,
                    Does.Contain(isUpload ? "ui.cloud.upload_limit" : "ui.cloud.read_limit"));
                Assert.That(_view.VisibleActions["check"], Is.True);
                Assert.That(_view.EnabledActions["save"], Is.False);
                Assert.That(_view.ProvidersVisible, Is.False);
            }
            finally
            {
                _presenter?.Dispose();
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public void Open_WhenRestored_HidesLoginAndShowsAccount()
        {
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.SignedIn;
            Create();
            _view.Open();
            Assert.That(_view.ProvidersVisible, Is.False);
            Assert.That(_view.Status, Does.Contain("A"));
            Assert.That(_view.CanSignOut, Is.True);
            Assert.That(_authentication.SignIns, Is.Zero);
        }

        [Test]
        public void Open_WhenRestoreOffline_OffersRetryWithoutLoginOrCloudMutation()
        {
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.RestoreUnavailable;
            Create();
            _view.Open();
            Assert.That(_view.ProvidersVisible, Is.False);
            Assert.That(_view.VisibleActions["restore"], Is.True);
            Assert.That(_view.CanSignOut, Is.True);
            _authentication.RestoreOutcome = PlayerAuthenticationOutcome.SignedIn;
            _view.Cloud("restore");
            Assert.That(_view.Status, Does.Contain("A"));
            Assert.That(_view.VisibleActions["restore"], Is.False);
            Assert.That(_authentication.Restores, Is.EqualTo(2));
        }

        [Test]
        public void Open_WhenServiceMissing_ShowsUnavailableWithoutInteractiveAccountActions()
        {
            _presenter = new AccountSettingsPresenter(_view, null, new Localization());
            _presenter.Initialize();
            _presenter.Activate();
            _view.Open();
            Assert.That(_view.IsOpen, Is.True);
            Assert.That(_view.Status, Is.EqualTo("ui.account.unavailable"));
            Assert.That(_view.CanSignOut, Is.False);
        }

        [Test]
        public void SignIn_WhenButtonClicked_UsesConfiguredProviderAndRefreshesIdentity()
        {
            Create();
            _view.Open();
            Assert.That(_view.Providers["test.provider"], Is.True);
            _view.SignIn("test.provider");
            Assert.That(_authentication.SignIns, Is.EqualTo(1));
            Assert.That(_view.Status, Does.Contain("A"));
            Assert.That(_view.CanSignOut, Is.True);
            Assert.That(_view.ProvidersVisible, Is.False);
        }

        [Test]
        public void SignOut_WhenSignedIn_RefreshesProviderChoices()
        {
            Create();
            _view.Open();
            _view.SignIn("test.provider");
            _view.SignOut();
            Assert.That(_view.Providers["test.provider"], Is.True);
            Assert.That(_view.CanSignOut, Is.False);
            Assert.That(_view.Status, Does.Contain("ui.account.signed_out"));
        }

        [Test]
        public async Task Back_WhenCheckpointPending_CancelsWithoutLaunchingProvider()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            Create(token => gate.Task);
            _view.Open();
            _view.SignIn("test.provider");
            _view.Back();
            int writes = _view.Writes;
            gate.SetResult(true);
            await Task.Yield();
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(_view.IsOpen, Is.False);
            Assert.That(_view.Writes, Is.EqualTo(writes));
        }

        [Test]
        public async Task Dispose_WhenCheckpointPending_DoesNotUpdateDisposedView()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            Create(token => gate.Task);
            _view.Open();
            _view.SignIn("test.provider");
            _presenter.Dispose();
            int writes = _view.Writes;
            gate.SetResult(true);
            await Task.Yield();
            Assert.That(_view.Writes, Is.EqualTo(writes));
            Assert.That(_authentication.SignIns, Is.Zero);
        }

        [Test]
        public void Activate_WhenRepeated_DoesNotSubscribeOrLaunchTwice()
        {
            Create();
            _presenter.Deactivate();
            _presenter.Activate();
            _presenter.Activate();
            _view.Open();
            _view.SignIn("test.provider");
            Assert.That(_authentication.SignIns, Is.EqualTo(1));
        }

        [Test]
        public void Open_WhenReturningFromBack_ReusesCurrentAccountState()
        {
            Create();
            _view.Open();
            _view.SignIn("test.provider");
            _view.Back();
            _view.Open();
            Assert.That(_view.Status, Does.Contain("A"));
            Assert.That(_view.CanSignOut, Is.True);
            Assert.That(_view.Providers.Count, Is.EqualTo(1));
        }

        [Test]
        public async Task Cancel_WhenCheckpointPending_LeavesUiResponsiveAndDoesNotLaunchProvider()
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            Create(token => gate.Task);
            _view.Open();
            _view.SignIn("test.provider");
            _view.Cancel();
            gate.SetResult(true);
            await Task.Yield();
            Assert.That(_authentication.SignIns, Is.Zero);
            Assert.That(_view.IsOpen, Is.True);
            Assert.That(_view.Status, Does.Not.Contain("ui.account.busy"));
        }

        [Test]
        public async Task CloudUnknown_WhenCheckRequested_RecoversConditionalUploadWithoutSendingAgain()
        {
            Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture fixture =
                await Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture.CreateAsync();
            try
            {
                await fixture.LoadAsync();
                await fixture.Context.SeedAsync(10);
                fixture.Remote.LoseCompletion = true;
                await fixture.Service.SaveAsync();
                fixture.Remote.CanRecoverConditionalUpdates = true;
                _service = new GamePlayerAccountService(fixture.Authentication, () => Task.CompletedTask,
                    () => string.Empty, token => Task.FromResult(true), _config,
                    GamePlayerAccountServiceTests.CreateCatalog(), "editor");
                _service.Start();
                _presenter = new AccountSettingsPresenter(_view, _service, new Localization(),
                    fixture.Service, fixture.Routes);
                _presenter.Initialize();
                _presenter.Activate();
                _view.Open();
                Assert.That(_view.VisibleActions["check"], Is.True);
                Assert.That(_view.EnabledActions["save"], Is.False);
                _view.Cloud("check");
                await GamePlayerAccountServiceTests.WaitUntil(() => !fixture.Service.IsBusy);
                _view.Back();
                _view.Open();
                Assert.That(_view.EnabledActions["save"], Is.True);
                Assert.That(_view.VisibleActions["check"], Is.False);
                Assert.That(fixture.Remote.Writes, Is.EqualTo(1));
                Assert.That(fixture.Sequence, Is.EqualTo(10));
            }
            finally
            {
                _presenter?.Dispose();
                await fixture.DisposeAsync();
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task CloudDecision_WhenAcceptedOrDeferred_ShowsMatchingSaveAndLoginControls(bool accepted)
        {
            Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture fixture =
                await Game.PlayerProgress.Tests.GamePlayerCloudProgressTests.Fixture.CreateAsync();
            try
            {
                await fixture.Service.CheckAsync();
                _service = new GamePlayerAccountService(fixture.Authentication, () => Task.CompletedTask,
                    () => string.Empty, token => Task.FromResult(true), _config,
                    GamePlayerAccountServiceTests.CreateCatalog(), "editor");
                _service.Start();
                _presenter = new AccountSettingsPresenter(_view, _service, new Localization(),
                    fixture.Service, fixture.Routes);
                _presenter.Initialize();
                _presenter.Activate();
                _view.Open();
                Assert.That(_view.ProvidersVisible, Is.False);
                Assert.That(_view.VisibleActions["confirm"], Is.True);
                Assert.That(_view.EnabledActions["save"], Is.False);
                _view.Cloud(accepted ? "confirm" : "later");
                DateTime deadline = DateTime.UtcNow.AddSeconds(10);
                while (fixture.Service.IsBusy && DateTime.UtcNow < deadline)
                {
                    await Task.Delay(10);
                }
                Assert.That(fixture.Service.IsBusy, Is.False);
                // Reopening renders the persistent state independently of a transient command callback.
                _view.Back();
                _view.Open();
                Assert.That(_view.VisibleActions["confirm"], Is.False);
                Assert.That(_view.EnabledActions["save"], Is.EqualTo(accepted));
                Assert.That(_view.VisibleActions["load"], Is.True);
                Assert.That(_view.IsConfirmationVisible, Is.False);
                Assert.That(_view.LocalStatus, Does.Contain("ui.cloud.local_title"));
                Assert.That(_view.CloudStatus, Does.Contain("ui.cloud.title"));
                Assert.That(_view.EnabledActions["local"], Is.True);
                Assert.That(_view.ProvidersVisible, Is.False);
            }
            finally
            {
                _presenter?.Dispose();
                await fixture.DisposeAsync();
            }
        }

        [TestCase(0d)]
        [TestCase(-1d)]
        [TestCase(0.0001d)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.MaxValue)]
        public void Observation_WhenInvalid_RejectsBeforeStartingLoop(double value)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AccountObservationConfig(value));
            AccountObservationConfig config = new AccountObservationConfig();
            typeof(AccountObservationConfig).GetField("intervalSeconds",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(config, value);
            Assert.Throws<ArgumentOutOfRangeException>(config.Validate);
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new AccountSettingsPresenter(_view, null, new Localization(), observation: config));
        }

        [Test]
        public async Task Observe_WhenSessionExpires_RefreshesAtCapturedCadence()
        {
            Assert.That(new AccountObservationConfig().Interval, Is.EqualTo(TimeSpan.FromSeconds(1)));
            AccountObservationConfig observation = new AccountObservationConfig(0.02);
            Create(observation: observation);
            JsonUtility.FromJsonOverwrite("{\"intervalSeconds\":30}", observation);
            _view.Open();
            _view.SignIn("test.provider");
            _authentication.Invalidate();
            await GamePlayerAccountServiceTests.WaitUntil(() => _view.Status.Contains("ui.account.session_ended"));
            Assert.That(_view.ProvidersVisible, Is.True);
            Assert.That(_view.CanSignOut, Is.False);
        }

        [Test]
        public async Task Observe_WhenLateCleanupSettles_EnablesLoginAgain()
        {
            Create(observation: new AccountObservationConfig(0.02));
            _authentication.ReturnCleanupPending = true;
            _view.Open();
            _view.SignIn("test.provider");
            Assert.That(_view.Providers["test.provider"], Is.False);
            _authentication.IsBusy = false;
            _authentication.ReturnCleanupPending = false;
            await GamePlayerAccountServiceTests.WaitUntil(() => _view.Providers["test.provider"]);
            Assert.That(_view.Status, Does.Contain("ui.account.canceled"));
        }

        [TestCase("back")]
        [TestCase("deactivate")]
        [TestCase("dispose")]
        public async Task Observe_WhenPanelStops_DoesNotWriteAgain(string action)
        {
            Create(observation: new AccountObservationConfig(0.01));
            _view.Open();
            int initial = _view.Writes;
            await GamePlayerAccountServiceTests.WaitUntil(() => _view.Writes > initial);
            if (action == "back")
            {
                _view.Back();
            }
            else if (action == "deactivate")
            {
                _presenter.Deactivate();
            }
            else
            {
                _presenter.Dispose();
            }
            int stopped = _view.Writes;
            await Task.Delay(60);
            Assert.That(_view.Writes, Is.EqualTo(stopped));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Command_WhenPreviousPanelCompletes_DoesNotRefreshReopenedPanel(bool fail)
        {
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            Create(_ => gate.Task, new AccountObservationConfig(30));
            _view.Open();
            _view.SignIn("test.provider");
            _view.Back();
            _view.Open();
            int writes = _view.Writes;
            _view.SignIn("test.provider");
            Assert.That(_authentication.SignIns, Is.Zero, "The canceled command must still own its drain.");
            if (fail)
            {
                gate.SetException(new InvalidOperationException("Synthetic checkpoint failure."));
            }
            else
            {
                gate.SetResult(true);
            }
            await GamePlayerAccountServiceTests.WaitUntil(() => typeof(AccountSettingsPresenter)
                .GetField("_attempt", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_presenter) == null);
            Assert.That(_view.Writes, Is.EqualTo(writes));
            Assert.That(_authentication.SignIns, Is.Zero);
        }

        [Test]
        public void Binder_WhenObservationSerialized_PassesCadenceToPresenter()
        {
            GameObject host = new GameObject("Account observation composition test");
            host.SetActive(false);
            try
            {
                AccountSettingsView view = host.AddComponent<AccountSettingsView>();
                AccountSettingsPresenterBinder binder = host.AddComponent<AccountSettingsPresenterBinder>();
                typeof(AccountSettingsPresenterBinder).GetField("view",
                    BindingFlags.Instance | BindingFlags.NonPublic).SetValue(binder, view);
                JsonUtility.FromJsonOverwrite("{\"observation\":{\"intervalSeconds\":0.125}}", binder);
                _presenter = (AccountSettingsPresenter)typeof(AccountSettingsPresenterBinder)
                    .GetMethod("CreatePresenter", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(binder, new object[] { new Services() });
                Assert.That(typeof(AccountSettingsPresenter).GetField("_observationInterval",
                    BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_presenter),
                    Is.EqualTo(TimeSpan.FromMilliseconds(125)));
                _presenter.Dispose();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        private sealed class Services : IServiceProvider
        {
            public object GetService(Type type) => type == typeof(ILocalizationService) ? new Localization() : null;
        }

        private void Create(Func<CancellationToken, Task<bool>> checkpoint = null,
            AccountObservationConfig observation = null)
        {
            _service = new GamePlayerAccountService(_authentication, () => Task.CompletedTask, () => string.Empty,
                checkpoint ?? (token => Task.FromResult(true)), _config,
                GamePlayerAccountServiceTests.CreateCatalog(), "editor");
            _service.Start();
            _presenter = new AccountSettingsPresenter(_view, _service, new Localization(), observation: observation);
            _presenter.Initialize();
            _presenter.Activate();
        }

        private sealed class View : IAccountSettingsView
        {
            public event Action OpenRequested;
            public event Action BackRequested;
            public event Action SignOutRequested;
            public event Action<string> SignInRequested;
            public event Action<string> CloudActionRequested;
            internal string LocalStatus;
            internal string CloudStatus;
            internal bool IsConfirmationVisible;
            public void SetProgress(string local, string cloud, string confirmation, bool isConfirmationVisible)
            {
                LocalStatus = local;
                CloudStatus = cloud;
                IsConfirmationVisible = isConfirmationVisible;
            }
            public void SetProvidersVisible(bool isVisible) { ProvidersVisible = isVisible; }
            public void SetCloudAction(string id, string label, bool isVisible, bool isInteractable)
            {
                VisibleActions[id] = isVisible;
                EnabledActions[id] = isInteractable;
            }
            internal readonly Dictionary<string, bool> VisibleActions = new Dictionary<string, bool>();
            internal readonly Dictionary<string, bool> EnabledActions = new Dictionary<string, bool>();
            internal void Cloud(string id) => CloudActionRequested?.Invoke(id);
            internal bool ProvidersVisible;
            internal bool IsOpen;
            internal bool CanSignOut;
            internal string Status;
            internal int Writes;
            internal Dictionary<string, bool> Providers = new Dictionary<string, bool>();
            public void SetPanelOpen(bool isOpen)
            {
                IsOpen = isOpen;
                Writes++;
            }
            public void SetStatus(string value)
            {
                Status = value;
                Writes++;
            }
            public void SetSignOut(string label, bool isInteractable)
            {
                CanSignOut = isInteractable;
                Writes++;
            }
            public void ClearProviders() => Providers.Clear();
            public void SetProvider(string id, string label, bool isInteractable) => Providers[id] = isInteractable;
            internal void Open() => OpenRequested?.Invoke();
            internal void Back() => BackRequested?.Invoke();
            internal void SignIn(string id) => SignInRequested?.Invoke(id);
            internal void SignOut() => SignOutRequested?.Invoke();
            internal void Cancel() => CloudActionRequested?.Invoke("cancel");
        }

        private sealed class Localization : ILocalizationService
        {
            public string CurrentLocale => "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales { get; } = new[] { "en" };
            public event Action<string> LocaleChanged;
            public void SetLocale(string locale) => LocaleChanged?.Invoke(locale);
            public bool TryGet(string key, out string value)
            {
                value = key;
                return true;
            }
            public string Get(string key, string fallback = null) => key;
            public string Format(string key, params object[] arguments) => key;
        }
    }
}
