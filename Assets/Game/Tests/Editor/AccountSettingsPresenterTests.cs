using System;
using System.Collections.Generic;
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

        private void Create(Func<CancellationToken, Task<bool>> checkpoint = null)
        {
            _service = new GamePlayerAccountService(_authentication, () => Task.CompletedTask, () => string.Empty,
                checkpoint ?? (token => Task.FromResult(true)), _config,
                GamePlayerAccountServiceTests.CreateCatalog(), "editor");
            _service.Start();
            _presenter = new AccountSettingsPresenter(_view, _service, new Localization());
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
