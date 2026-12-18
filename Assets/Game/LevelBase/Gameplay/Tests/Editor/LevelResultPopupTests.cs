using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Gameplay;
using NUnit.Framework;
using UnityArchitect.Systems.LevelFlow;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    /// <summary>The shared level result popup: its prefab wiring and the commands each outcome offers.</summary>
    public sealed class LevelResultPopupTests
    {
        private const string PrefabPath =
            "Assets/Game/LevelBase/Gameplay/Flow/Result/Prefabs/LevelResultPopup.prefab";
        private const string ConfigPath = "Assets/Game/LevelBase/Gameplay/Configs/Settings/GameplayConfig.asset";

        private GameObject _host;
        private LevelResultPopupView _view;
        private LevelResultPopupPresenter _presenter;
        private Levels _levels;
        private Popups _popups;
        private LevelResultPopupNavigationTarget _target;
        private Navigator _navigator;
        private Presentation _presentation;
        private Interstitial _interstitial;
        private WinDouble _double;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("LevelResultHost");
            _host.SetActive(false);
            GameObject popup = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath),
                _host.transform);
            _view = popup.GetComponentInChildren<LevelResultPopupView>(true);
            var target = popup.GetComponent<LevelResultPopupNavigationTarget>();
            _levels = new Levels();
            _popups = new Popups();
            _navigator = new Navigator();
            _presentation = new Presentation(_popups, _levels);
            _interstitial = new Interstitial(_navigator);
            _double = new WinDouble();
            _target = target;
            _presenter = CreatePresenter(0);
        }

        private LevelResultPopupPresenter CreatePresenter(int returnHomeFromLevel)
        {
            var presenter = new LevelResultPopupPresenter(_view, _target, new Text(), _popups, _navigator,
                AssetDatabase.LoadAssetAtPath<GameplayConfig>(ConfigPath).ResolveReturnRoute(ShellRouting()), _levels,
                new Logs(), _interstitial, returnHomeFromLevel, _presentation, _double);
            presenter.Initialize();
            return presenter;
        }

        [TearDown]
        public void TearDown()
        {
            _presenter.Dispose();
            UnityEngine.Object.DestroyImmediate(_host);
        }

        [Test]
        public void Prefab_WiresTheBinderViewTargetAndEveryButton()
        {
            GameObject popup = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var view = popup.GetComponentInChildren<LevelResultPopupView>(true);
            var binder = new SerializedObject(popup.GetComponentInChildren<LevelResultPopupPresenterBinder>(true));

            Assert.That(binder.FindProperty("view").objectReferenceValue, Is.SameAs(view));
            Assert.That(binder.FindProperty("navigationTarget").objectReferenceValue,
                Is.SameAs(popup.GetComponent<LevelResultPopupNavigationTarget>()));
            Assert.DoesNotThrow(view.ValidateConfiguration);
        }

        [Test]
        public async Task WonWithANextLevel_OffersNextAndOpensIt()
        {
            await Open(new LevelOutcome("mode", 3, true, true, false));

            Assert.That(Visible("nextButton"), Is.True);
            Assert.That(Visible("retryButton"), Is.False);
            Assert.That(Visible("skipButton"), Is.False);
            Click("OnNext");
            await _levels.Called.Task;
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "next" }));
            Assert.That(_popups.Dismissed, Is.EqualTo(1));
        }

        [Test]
        public async Task WonFromTheReturnHomeLevel_NextGoesHomeInsteadOfTheNextLevel()
        {
            _presenter.Dispose();
            _presenter = CreatePresenter(3);
            await Open(new LevelOutcome("mode", 3, true, true, false));

            Click("OnNext");
            await _navigator.Navigated.Task;
            Assert.That(_navigator.Routes, Has.Count.EqualTo(1));
            Assert.That(_levels.Calls, Is.Empty);
        }

        [Test]
        public async Task WonBeforeTheReturnHomeLevel_NextOpensTheNextLevel()
        {
            _presenter.Dispose();
            _presenter = CreatePresenter(4);
            await Open(new LevelOutcome("mode", 3, true, true, false));

            Click("OnNext");
            await _levels.Called.Task;
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "next" }));
            Assert.That(_navigator.Routes, Is.Empty);
        }

        [Test]
        public async Task WonNext_WithAnInterstitialThatNeverCloses_StillOpensTheNextLevel()
        {
            _interstitial.NeverCloses = true;
            await Open(new LevelOutcome("mode", 3, true, true, false));

            Click("OnNext");
            await _levels.Called.Task;

            Assert.That(_interstitial.Log, Is.EqualTo(new[] { "level 3 before 0 routes" }));
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "next" }));
        }

        [Test]
        public async Task WonBackHome_WhenPopupIsDisposedAndInterstitialStaysOpen_StillGoesHome()
        {
            _interstitial.NeverCloses = true;
            _popups.OnDismiss = _presenter.Dispose;
            await Open(new LevelOutcome("mode", 3, true, true, false));

            Click("OnReturnToMenuClicked");
            Assert.That(_presenter.IsDisposed, Is.True);

            Assert.That(_interstitial.Log, Is.EqualTo(new[] { "level 3 before 0 routes" }));
            Assert.That(_navigator.Routes, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task WonNext_WhileTheCoinsFly_LocksTheButtonsWithoutTheBusyLook()
        {
            var coins = new[] { new Game.Rewards.RewardItem("coin", 40) };
            _presentation.Hold = new UniTaskCompletionSource();
            await Open(new LevelOutcome("mode", 3, true, true, false, coins));

            Click("OnNext");
            var next = (IActionButtonView)typeof(LevelResultPopupView)
                .GetField("_next", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_view);
            Assert.That(next.IsInteractable, Is.False);
            Assert.That(next.IsBusy, Is.False, "the same look as during the double reward's ad");

            _presentation.Hold.TrySetResult();
            await _levels.Called.Task;
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "next" }));
        }

        [Test]
        public async Task WonWithCoins_HoldsThemWhileShown_ThenFliesThemBeforeClosingAndTheNextLevel()
        {
            var coins = new[] { new Game.Rewards.RewardItem("coin", 40) };
            var rewardRoot = new GameObject("RewardRoot", typeof(RectTransform));
            rewardRoot.transform.SetParent(_view.transform, false);
            typeof(LevelResultPopupView).GetField("rewardRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_view, rewardRoot);
            await Open(new LevelOutcome("mode", 3, true, true, false, coins));

            Assert.That(_presentation.Log, Is.EqualTo(new[] { "reserve 40 coin" }));
            Click("OnNext");
            await _levels.Called.Task;

            Assert.That(_presentation.Log, Is.EqualTo(new[]
            {
                "reserve 40 coin", "present 40 coin from reward root; dismissed 0, levels 0",
            }), "The coins fly on the open popup, before it closes and the next level opens.");
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "next" }));
        }

        [Test]
        public async Task WonThenBackHome_FliesTheCoinsThenShowsTheInterstitialBeforeGoingHome()
        {
            var coins = new[] { new Game.Rewards.RewardItem("coin", 40) };
            var rewardRoot = new GameObject("RewardRoot", typeof(RectTransform));
            rewardRoot.transform.SetParent(_view.transform, false);
            typeof(LevelResultPopupView).GetField("rewardRoot", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(_view, rewardRoot);
            await Open(new LevelOutcome("mode", 3, true, true, false, coins));

            Click("OnReturnToMenuClicked");
            await _navigator.Navigated.Task;

            Assert.That(_presentation.Log, Has.Count.EqualTo(2), "The coins fly as with the claim button.");
            Assert.That(_interstitial.Log, Is.EqualTo(new[] { "level 3 before 0 routes" }));
            Assert.That(_navigator.Routes, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task LostThenBackHome_GoesHomeWithoutTheInterstitial()
        {
            await Open(new LevelOutcome("mode", 3, false, true, true));

            Click("OnReturnToMenuClicked");
            await _navigator.Navigated.Task;

            Assert.That(_interstitial.Log, Is.Empty);
            Assert.That(_navigator.Routes, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task WonWithCoins_ClosedWithoutAClaim_ReleasesTheHeldCoins()
        {
            await Open(new LevelOutcome("mode", 3, true, true, false,
                new[] { new Game.Rewards.RewardItem("coin", 5) }));

            _presenter.Deactivate();

            Assert.That(_presentation.Log, Is.EqualTo(new[] { "reserve 5 coin", "release" }));
        }

        [Test]
        public async Task LostOrWonWithoutReward_ReservesNothing()
        {
            await Open(new LevelOutcome("mode", 3, false, false, true));
            Click("OnRetry");
            await _levels.Called.Task;

            Assert.That(_presentation.Log, Is.Empty);
        }

        [Test]
        public async Task LostWithSkip_OffersRetryAndSkipAndSkips()
        {
            await Open(new LevelOutcome("mode", 3, false, false, true));

            Assert.That(Visible("nextButton"), Is.False);
            Assert.That(Visible("retryButton"), Is.True);
            Assert.That(Visible("skipButton"), Is.True);
            Click("OnSkip");
            await _levels.Called.Task;
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "skip" }));
        }

        [Test]
        public void Request_UsesTheModeRouteWhenSetAndTheSharedRouteOtherwise()
        {
            var definition = ScriptableObject.CreateInstance<LevelModeDefinition>();
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("winPopupRoute").stringValue = "mode.win";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            try
            {
                Assert.That(LevelResultPopupRequest.RouteFor(definition, "shared",
                    new LevelOutcome("mode", 1, true, true, false)), Is.EqualTo("mode.win"));
                Assert.That(LevelResultPopupRequest.RouteFor(definition, "shared",
                    new LevelOutcome("mode", 1, false, false, false)), Is.EqualTo("shared"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(definition);
            }
        }

        [Test]
        public void Request_FindsThePopupServiceInTheGameplaySceneBeforeTheApplication()
        {
            var scene = new Popups();
            var app = new Popups();

            Assert.That(LevelResultPopupRequest.FindPopups(new Services(scene), new Services(app)), Is.SameAs(scene));
            Assert.That(LevelResultPopupRequest.FindPopups(new Services(null), new Services(app)), Is.SameAs(app));
            Assert.Throws<InvalidOperationException>(() =>
                LevelResultPopupRequest.FindPopups(null, new Services(null)));
        }

        [Test]
        public async Task WinDouble_KeepsButtonsVisibleAndDisabledThenOpensNextWithoutAnInterstitial()
        {
            _double.Offered = true;
            _double.AdResult = new TaskCompletionSource<bool>();
            _popups.OnDismiss = _presenter.Dispose;
            GiveTheDoubleButtonAnAmount();
            await Open(new LevelOutcome("mode", 3, true, true, false, new[] { new Game.Rewards.RewardItem("coin", 25) }));

            Assert.That(Visible("doubleRewardButton"), Is.True);
            Assert.That(RewardText(), Is.EqualTo("25"), "the claim shows the win");
            Assert.That(TextOf("doubleRewardAmountText"), Is.EqualTo("50"), "the double shows what its ad ends with");
            Click("OnDouble");
            Assert.That(Visible("nextButton"), Is.True);
            Assert.That(Visible("doubleRewardButton"), Is.True);
            Assert.That(((IActionButtonView)Field("nextButton").GetValue(_view)).IsInteractable, Is.False);
            Assert.That(((IActionButtonView)Field("doubleRewardButton").GetValue(_view)).IsInteractable, Is.False);
            Click("OnNext");
            Click("OnReturnToMenuClicked");
            Assert.That(_levels.Calls, Is.Empty);
            Assert.That(_navigator.Routes, Is.Empty);

            _double.AdResult.SetResult(true);
            await _levels.Called.Task;

            Assert.That(_double.Claims, Is.EqualTo(1));
            Assert.That(_popups.Dismissed, Is.EqualTo(1));
            Assert.That(_levels.Calls, Is.EqualTo(new[] { "next" }));
            Assert.That(_interstitial.Log, Is.Empty);
        }

        [Test]
        public async Task WinDouble_SkippedAd_KeepsTheButtonAndTheAmount()
        {
            _double.Offered = true;
            _double.Pays = false;
            await Open(new LevelOutcome("mode", 3, true, true, false, new[] { new Game.Rewards.RewardItem("coin", 25) }));

            Click("OnDouble");
            await _double.Claimed.Task;
            await Task.Yield();

            Assert.That(Visible("doubleRewardButton"), Is.True);
            Assert.That(Visible("nextButton"), Is.True);
            Assert.That(((IActionButtonView)Field("nextButton").GetValue(_view)).IsInteractable, Is.True);
            Assert.That(((IActionButtonView)Field("doubleRewardButton").GetValue(_view)).IsInteractable, Is.True);
            Assert.That(RewardText(), Is.EqualTo("25"));
            Assert.That(_popups.Dismissed, Is.Zero);
        }

        [Test]
        public async Task WinDouble_NotOffered_HidesTheButton()
        {
            await Open(new LevelOutcome("mode", 3, true, true, false, new[] { new Game.Rewards.RewardItem("coin", 25) }));

            Assert.That(Visible("doubleRewardButton"), Is.False);
        }

        // The shared prefab has no amount on its double button; a copy of the reward label stands in for one.
        private void GiveTheDoubleButtonAnAmount()
        {
            var label = (MonoBehaviour)Field("rewardAmountText").GetValue(_view);
            MonoBehaviour copy = UnityEngine.Object.Instantiate(label, label.transform.parent);
            Field("doubleRewardAmountText").SetValue(_view, copy);
        }

        private static FieldInfo Field(string name) =>
            typeof(LevelResultPopupView).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);

        private string RewardText() => TextOf("rewardAmountText");

        // A label's shown text, read from whichever text component it drives.
        private string TextOf(string field)
        {
            var label = (MonoBehaviour)Field(field).GetValue(_view);
            foreach (Component part in label.GetComponents<Component>())
            {
                PropertyInfo text = part.GetType().GetProperty("text", typeof(string));
                if (text != null)
                {
                    return (string)text.GetValue(part);
                }
            }

            return null;
        }

        private async Task Open(LevelOutcome outcome)
        {
            MethodInfo prepare = typeof(LevelResultPopupNavigationTarget).GetMethod("OnPrepareAsync",
                BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(LevelOutcome), typeof(CancellationToken) }, null);
            await (UniTask)prepare.Invoke(_target, new object[] { outcome, CancellationToken.None });
            _presenter.Activate();
        }

        private bool Visible(string field) => ((IActionButtonView)typeof(LevelResultPopupView)
            .GetField("_" + field.Replace("Button", string.Empty), BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(_view)).IsVisible;

        private void Click(string handler) => (typeof(LevelResultPopupView)
                .GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? typeof(ResultPopupViewBase).GetMethod(handler, BindingFlags.Instance | BindingFlags.NonPublic))
            .Invoke(_view, null);

        private sealed class Interstitial : ILevelWinInterstitial
        {
            private readonly Navigator _navigator;

            public Interstitial(Navigator navigator) => _navigator = navigator;

            public List<string> Log { get; } = new List<string>();

            // Set to keep the ad open forever, as when its close callback never arrives.
            public bool NeverCloses { get; set; }

            public Task ShowAfterWinAsync(int levelNumber, CancellationToken cancellationToken)
            {
                Log.Add($"level {levelNumber} before {_navigator.Routes.Count} routes");
                return NeverCloses ? new TaskCompletionSource<bool>().Task : Task.CompletedTask;
            }
        }

        private sealed class Presentation : Game.Rewards.IRewardPresentationService
        {
            private readonly Popups _popups;
            private readonly Levels _levels;

            public Presentation(Popups popups, Levels levels)
            {
                _popups = popups;
                _levels = levels;
            }

            public List<string> Log { get; } = new List<string>();

            // Set to keep the coins flying until it completes.
            public UniTaskCompletionSource Hold { get; set; }

            public UniTask PresentAsync(Game.Rewards.RewardPresentationRequest request,
                CancellationToken cancellationToken = default)
            {
                string origin = request.Origin != null ? "reward root" : "nowhere";
                Log.Add($"present {string.Join(", ", request.Items)} from {origin}; " +
                        $"dismissed {_popups.Dismissed}, levels {_levels.Calls.Count}");
                return Hold != null ? Hold.Task : UniTask.CompletedTask;
            }

            public Game.Rewards.RewardReservation Reserve(IEnumerable<Game.Rewards.RewardItem> items)
            {
                var held = new List<Game.Rewards.RewardItem>(items);
                Log.Add($"reserve {string.Join(", ", held)}");
                return new Game.Rewards.RewardReservation(held, _ => Log.Add("release"));
            }
        }

        private sealed class WinDouble : ILevelWinDouble
        {
            public bool Offered { get; set; }
            public bool Pays { get; set; } = true;
            public TaskCompletionSource<bool> AdResult { get; set; }
            public int Claims { get; private set; }
            public TaskCompletionSource<bool> Claimed { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public bool IsOffered(LevelOutcome outcome) => Offered;

            public Task<bool> ClaimAsync(LevelOutcome outcome, RectTransform origin, CancellationToken token)
            {
                Claims++;
                Claimed.TrySetResult(true);
                return AdResult?.Task ?? Task.FromResult(Pays);
            }
        }

        private sealed class Levels : IGameplayLevels
        {
            public List<string> Calls { get; } = new List<string>();
            public TaskCompletionSource<bool> Called { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public LevelFlowState State => LevelFlowState.Won;
            public bool HasNext => true;
            public int LevelNumber => 3;
            public bool CanSkip => true;
            public event Action<LevelOutcome> OutcomeSettled { add { } remove { } }
            public Task<bool> RetryAsync() => Record("retry");
            public Task<bool> NextAsync() => Record("next");
            public Task<bool> SkipAsync() => Record("skip");
            public Task<bool> PlayLevelAsync(int number) => Record("play");

            private Task<bool> Record(string call)
            {
                Calls.Add(call);
                Called.TrySetResult(true);
                return Task.FromResult(true);
            }
        }

        private sealed class Popups : IUIPopupService
        {
            public int Dismissed { get; private set; }
            public Action OnDismiss { get; set; }
            public string CurrentRoute => string.Empty;
            public int Depth => 0;
            public int QueuedCount => 0;
            public bool IsNavigating => false;
            public event Action Changed { add { } remove { } }
            public Task PresentAsync(UINavigationRequest request,
                UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default) =>
                Task.FromResult(true);
            public Task<bool> DismissAsync(CancellationToken cancellationToken = default) => Task.FromResult(true);
            public UINavigationSnapshot GetSnapshot() => default;

            public Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default)
            {
                Dismissed++;
                OnDismiss?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            }
        }

        private sealed class Services : IServiceProvider
        {
            private readonly IUIPopupService _popups;

            public Services(IUIPopupService popups) => _popups = popups;

            public object GetService(Type serviceType) => serviceType == typeof(IUIPopupService) ? _popups : null;
        }

        private sealed class Navigator : IApplicationRouteNavigator
        {
            public List<ApplicationRoute> Routes { get; } = new List<ApplicationRoute>();
            public TaskCompletionSource<bool> Navigated { get; } =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public ApplicationRoute CurrentRoute => null;
            public bool IsNavigating => false;

            public UniTask NavigateAsync(ApplicationRoute targetRoute, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Routes.Add(targetRoute);
                Navigated.TrySetResult(true);
                return UniTask.CompletedTask;
            }
        }

        private sealed class Text : ILocalizationService
        {
            public string CurrentLocale => "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales => new[] { "en" };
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

        private sealed class Logs : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) => Fail(level, message, null);
            public void Log(LogLevel level, string message, Exception exception) => Fail(level, message, exception);

            private static void Fail(LogLevel level, string message, Exception exception)
            {
                if (level >= LogLevel.Error)
                {
                    Assert.Fail(message + " " + exception);
                }
            }
        }

        private static ApplicationRoutingConfig ShellRouting() =>
            AssetDatabase.LoadAssetAtPath<ApplicationRoutingConfig>(
                "Assets/Game/Shell/Shared/Configs/Flow/ApplicationRoutingConfig.asset");
    }
}
