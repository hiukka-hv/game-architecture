using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using Game.Mission;
using Game.PlayerProgress.Tests;
using NUnit.Framework;
using UnityArchitect.Systems.LevelFlow;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests.Mission
{
    public sealed class MissionPresenterLifecycleTests
    {
        private const string ConfigPath = "Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset";
        private const string ResultPopupPath = "Assets/Game/LevelBase/Gameplay/Examples/Mission/Result/Prefabs/WinPopup.prefab";

        private GamePlayerProgressIntegrationTests.Context _progress;
        private GameObject _host;
        private WinPopupPresenter _presenter;
        private WinPopupView _view;
        private RecordingPopupService _popups;
        private RecordingNavigator _navigator;
        private RecordingLevels _levels;

        [SetUp]
        public async Task SetUp()
        {
            _progress = await MissionProgressFixture.CreateAsync();
            await _progress.SeedMissionAsync(3);
            GameplayConfig config = AssetDatabase.LoadAssetAtPath<GameplayConfig>(ConfigPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ResultPopupPath);
            Assert.That(config, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            _host = new GameObject("PresenterTestHost");
            _host.SetActive(false);
            GameObject instance = UnityEngine.Object.Instantiate(prefab, _host.transform);
            _view = instance.GetComponentInChildren<WinPopupView>(true);
            ResultPopupNavigationTarget target = instance.GetComponent<ResultPopupNavigationTarget>();
            Assert.That(_view, Is.Not.Null);
            Assert.That(target, Is.Not.Null);
            FieldInfo field = typeof(ResultPopupNavigationTarget).GetField("_currentResult", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, new MissionResult(1, MissionProgressFixture.CompletedMission(), 7f));
            _popups = new RecordingPopupService();
            _navigator = new RecordingNavigator();
            _levels = new RecordingLevels();
            MissionRewardedAdClaimService claims = new MissionRewardedAdClaimService(
                MissionRewardedAdClaimServiceTests.Rewarded(new RecordingAdvertisingService()),
                new MissionRewardRepository(_progress.Owner), "reward", 25);
            _presenter = new WinPopupPresenter(_view, target, new RecordingLocalization(), _popups, _navigator,
                config.ResolveReturnRoute(ShellRouting()), _levels, claims, new RecordingLogService());
            _presenter.Initialize();
        }

        [TearDown]
        public async Task TearDown()
        {
            _popups?.DismissGate?.TrySetResult(true);
            _presenter?.Dispose();
            if (_host != null)
            {
                UnityEngine.Object.DestroyImmediate(_host);
            }
            if (_progress != null)
            {
                await _progress.DisposeAsync();
            }
        }

        [Test]
        public void Result_WhenRewardStateCompletesDuringActivation_RendersReward()
        {
            _presenter.Activate();
            IActionButtonView reward = GetButton("rewardButton");
            Assert.That(reward.IsVisible, Is.True);
            Assert.That(reward.IsInteractable, Is.True);
        }

        [Test]
        public async Task Return_WhenRequestedRepeatedly_AdmitsOneNavigation()
        {
            _popups.DismissGate = new TaskCompletionSource<bool>();
            _presenter.Activate();
            try
            {
                RequestReturn();
                RequestReturn();
                Assert.That(_popups.DismissCalls, Is.EqualTo(1));
                Assert.That(_navigator.NavigateCalls, Is.Zero);
                Assert.That(GetButton("returnToMenuButton").IsBusy, Is.True);
            }
            finally
            {
                _popups.DismissGate.TrySetResult(true);
                await _navigator.Navigated.Task;
            }
            Assert.That(_navigator.NavigateCalls, Is.EqualTo(1));
        }

        [Test]
        public async Task Return_WhenReactivatedDuringNavigation_BlocksDuplicateRequest()
        {
            _popups.DismissGate = new TaskCompletionSource<bool>();
            _presenter.Activate();
            try
            {
                RequestReturn();
                _presenter.Deactivate();
                _presenter.Activate();
                RequestReturn();
                Assert.That(_popups.DismissCalls, Is.EqualTo(1));
                Assert.That(GetButton("returnToMenuButton").IsInteractable, Is.False);
            }
            finally
            {
                _popups.DismissGate.TrySetResult(true);
                await _navigator.Navigated.Task;
            }
            Assert.That(_navigator.NavigateCalls, Is.EqualTo(1));
            Assert.That(GetButton("returnToMenuButton").IsBusy, Is.False);
        }

        [Test]
        public void Next_IsHiddenOnTheLastLevel_AndShownOnceTheWinIsSaved()
        {
            _presenter.Activate();
            Assert.That(GetButton("nextButton").IsVisible, Is.False);

            _levels.HasNext = true;
            _levels.Settle();

            Assert.That(GetButton("nextButton").IsVisible, Is.True);
            Assert.That(GetButton("nextButton").IsInteractable, Is.True);
        }

        [Test]
        public async Task Next_WhenRequestedTwice_ClosesThePopupsThenOpensOneLevel()
        {
            _levels.HasNext = true;
            _popups.DismissGate = new TaskCompletionSource<bool>();
            _presenter.Activate();

            RequestNext();
            RequestNext();
            Assert.That(_popups.DismissCalls, Is.EqualTo(1));
            Assert.That(_levels.NextCalls, Is.Zero, "The popups close before the next level loads.");
            Assert.That(GetButton("returnToMenuButton").IsInteractable, Is.False);

            _popups.DismissGate.TrySetResult(true);
            await _levels.Advanced.Task;

            Assert.That(_levels.NextCalls, Is.EqualTo(1));
            Assert.That(_navigator.NavigateCalls, Is.Zero);
        }

        [Test]
        public async Task LosePopup_WhenRetryIsRequestedTwice_RetriesTheLevelOnce()
        {
            var levels = new RecordingLevels();
            _popups.DismissGate = new TaskCompletionSource<bool>();
            using (LosePopupFixture fixture = CreateLosePopup(levels))
            {
                fixture.Presenter.Activate();
                fixture.Click("OnRetryClicked");
                fixture.Click("OnRetryClicked");
                Assert.That(_popups.DismissCalls, Is.EqualTo(1));
                Assert.That(levels.RetryCalls, Is.Zero, "The popups close before the new attempt starts.");

                _popups.DismissGate.TrySetResult(true);
                await levels.Retried.Task;

                Assert.That(levels.RetryCalls, Is.EqualTo(1));
                Assert.That(_navigator.NavigateCalls, Is.Zero);
            }
        }

        [Test]
        public async Task LosePopup_WhenReturnIsRequested_NavigatesToTheReturnRoute()
        {
            using (LosePopupFixture fixture = CreateLosePopup(new RecordingLevels()))
            {
                fixture.Presenter.Activate();
                fixture.Click("OnReturnToMenuClicked");
                await _navigator.Navigated.Task;

                Assert.That(_navigator.NavigateCalls, Is.EqualTo(1));
                Assert.That(_popups.DismissCalls, Is.EqualTo(1));
            }
        }

        private LosePopupFixture CreateLosePopup(IGameplayLevels levels)
        {
            GameplayConfig config = AssetDatabase.LoadAssetAtPath<GameplayConfig>(ConfigPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Game/LevelBase/Gameplay/Examples/Mission/Result/Prefabs/LosePopup.prefab");
            GameObject host = new GameObject("LosePopupHost");
            host.SetActive(false);
            GameObject instance = UnityEngine.Object.Instantiate(prefab, host.transform);
            LosePopupView view = instance.GetComponentInChildren<LosePopupView>(true);
            var presenter = new LosePopupPresenter(
                view, instance.GetComponent<ResultPopupNavigationTarget>(), new RecordingLocalization(), _popups,
                _navigator, config.ResolveReturnRoute(ShellRouting()), levels, new RecordingLogService());
            presenter.Initialize();
            return new LosePopupFixture(host, view, presenter);
        }

        private sealed class LosePopupFixture : IDisposable
        {
            private readonly GameObject _host;
            private readonly LosePopupView _view;

            public LosePopupFixture(GameObject host, LosePopupView view, LosePopupPresenter presenter)
            {
                _host = host;
                _view = view;
                Presenter = presenter;
            }

            public LosePopupPresenter Presenter { get; }

            public void Click(string handler)
            {
                MethodInfo method = (handler == "OnRetryClicked" ? typeof(LosePopupView) : typeof(ResultPopupViewBase))
                    .GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(method, Is.Not.Null);
                method.Invoke(_view, null);
            }

            public void Dispose()
            {
                Presenter.Dispose();
                UnityEngine.Object.DestroyImmediate(_host);
            }
        }

        private sealed class RecordingLevels : IGameplayLevels
        {
            public int RetryCalls { get; private set; }
            public TaskCompletionSource<bool> Retried { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public LevelFlowState State => LevelFlowState.Lost;
            public bool HasNext { get; set; }
            public int NextCalls { get; private set; }
            public TaskCompletionSource<bool> Advanced { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public void Settle() => OutcomeSettled?.Invoke(new LevelOutcome("campaign", 1, true, HasNext, false));

            public Task<bool> RetryAsync()
            {
                RetryCalls++;
                Retried.TrySetResult(true);
                return Task.FromResult(true);
            }

            public Task<bool> NextAsync()
            {
                NextCalls++;
                Advanced.TrySetResult(true);
                return Task.FromResult(HasNext);
            }

            public int LevelNumber => 1;
            public bool CanSkip => false;

            public Task<bool> SkipAsync() => Task.FromResult(false);

            public Task<bool> PlayLevelAsync(int number) => Task.FromResult(false);

            public event System.Action<LevelOutcome> OutcomeSettled;
        }

        private IActionButtonView GetButton(string fieldName)
        {
            FieldInfo field = (typeof(WinPopupView).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic) ??
                typeof(ResultPopupViewBase).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic));
            Assert.That(field, Is.Not.Null);
            return (IActionButtonView)field.GetValue(_view);
        }

        private void RequestReturn()
        {
            MethodInfo method = typeof(ResultPopupViewBase).GetMethod("OnReturnToMenuClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }

        private void RequestNext()
        {
            MethodInfo method = typeof(WinPopupView).GetMethod("OnNextClicked", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }

        private sealed class RecordingLocalization : ILocalizationService
        {
            public string CurrentLocale => "en-US";
            public string FallbackLocale => CurrentLocale;
            public IReadOnlyList<string> AvailableLocales => new[] { CurrentLocale };
            public event Action<string> LocaleChanged { add { } remove { } }
            public void SetLocale(string locale) { }
            public bool TryGet(string key, out string value)
            {
                value = key;
                return true;
            }
            public string Get(string key, string fallback = null) => key;
            public string Format(string key, params object[] arguments) => key;
        }

        private sealed class RecordingNavigator : IApplicationRouteNavigator
        {
            public ApplicationRoute CurrentRoute { get; private set; }
            public bool IsNavigating => false;
            public int NavigateCalls { get; private set; }
            public TaskCompletionSource<bool> Navigated { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public UniTask NavigateAsync(ApplicationRoute targetRoute, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                NavigateCalls++;
                CurrentRoute = targetRoute;
                Navigated.TrySetResult(true);
                return UniTask.CompletedTask;
            }
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
            public string CurrentRoute => string.Empty;
            public int Depth => 0;
            public int QueuedCount => 0;
            public bool IsNavigating => false;
            public int DismissCalls { get; private set; }
            public TaskCompletionSource<bool> DismissGate { get; set; }
            public event Action Changed { add { } remove { } }
            public Task PresentAsync(UINavigationRequest request, UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                return DismissAsync(cancellationToken);
            }

            public Task<bool> DismissAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
            public Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default)
            {
                DismissCalls++;
                return DismissGate?.Task ?? Task.CompletedTask;
            }
            public UINavigationSnapshot GetSnapshot() => default;
        }

        private sealed class RecordingLogService : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }

        internal sealed class RecordingAdvertisingService :
            IAdvertisingService
        {
            private readonly TaskCompletionSource<AdvertisingShowStatus>
                _showCompletion =
                    new TaskCompletionSource<AdvertisingShowStatus>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

            public bool AccessAllowed { get; set; } = true;
            public bool HoldShow { get; set; }
            public AdvertisingShowStatus ShowStatus { get; set; } =
                AdvertisingShowStatus.RewardEarned;
            public int ShowCalls { get; private set; }
            public TaskCompletionSource<bool> ShowStarted { get; } =
                new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);

            public AdvertisingServiceSnapshot Current => null;

            public event Action<AdvertisingServiceSnapshot> Changed
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingShowResult> ShowCompleted
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingImpression> ImpressionRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingClick> ClickRecorded
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingRevenue> RevenuePaid
            {
                add { }
                remove { }
            }

            public event Action<AdvertisingFailure> FailureReported
            {
                add { }
                remove { }
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }

            public AdvertisingAccessDecision CanShow(string placementId)
            {
                return AccessAllowed
                    ? AdvertisingAccessDecision.Allow()
                    : AdvertisingAccessDecision.Block(
                        "test access blocked");
            }

            public bool IsRemoved(string placementId) => false;

            public void SetRemoved(string placementId, bool removed)
            {
            }

            public Task<AdvertisingOperationResult> PreloadAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public async Task<AdvertisingShowResult> ShowAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ShowCalls++;
                ShowStarted.TrySetResult(true);
                AdvertisingShowStatus status = HoldShow
                    ? await _showCompletion.Task
                    : ShowStatus;
                return new AdvertisingShowResult(
                    "test-request",
                    placementId,
                    status,
                    status.ToString());
            }

            public Task<AdvertisingOperationResult> ShowDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public Task<AdvertisingOperationResult> SetDisplayVisibleAsync(
                string placementId,
                bool visible,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public Task<AdvertisingOperationResult> UpdateNativeOverlayAsync(
                AdvertisingNativeOverlayRequest request,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(
                    request.PlacementId,
                    cancellationToken);
            }

            public Task<AdvertisingOperationResult> DestroyDisplayAsync(
                string placementId,
                CancellationToken cancellationToken = default)
            {
                return OperationAsync(placementId, cancellationToken);
            }

            public void CompleteShow(AdvertisingShowStatus status)
            {
                _showCompletion.TrySetResult(status);
            }

            private static Task<AdvertisingOperationResult> OperationAsync(
                string placementId,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(
                    new AdvertisingOperationResult(
                        placementId,
                        AdvertisingOperationStatus.Completed));
            }
        }

        private static ApplicationRoutingConfig ShellRouting() =>
            AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                "Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset");
    }
}
