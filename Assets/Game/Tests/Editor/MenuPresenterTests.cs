using Game.Tests.Samples;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Menu;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests
{
    public sealed class MenuPresenterTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void Activate_ShowsStartOnlyWhenThereIsAPlayRoute(bool hasPlayRoute)
        {
            RecordingMenuView view = new RecordingMenuView();
            MenuPresenter presenter = new MenuPresenter(
                view,
                new RecordingPopupService(),
                new RecordingRouteNavigator(),
                new RecordingInputService(),
                new RecordingLogService(),
                hasPlayRoute ? SampleRouting.Route : null,
                "Menu",
                "Start",
                "settings",
                "shop");

            presenter.Initialize();
            presenter.Activate();

            Assert.That(view.IsStartVisible, Is.EqualTo(hasPlayRoute));
            presenter.Dispose();
        }

        [Test]
        public async Task SettingsRequested_WhenRepeated_PresentsOnceUntilComplete()
        {
            RecordingMenuView view = new RecordingMenuView();
            RecordingPopupService popups = new RecordingPopupService();
            RecordingLogService logging = new RecordingLogService();
            MenuPresenter presenter = new MenuPresenter(
                view,
                popups,
                new RecordingRouteNavigator(),
                new RecordingInputService(),
                logging,
                SampleRouting.Route,
                "Menu",
                "Start",
                "settings",
                "shop");

            presenter.Initialize();
            presenter.Activate();

            view.RequestSettings();
            view.RequestSettings();

            Assert.That(popups.PresentCount, Is.EqualTo(1));
            Assert.That(popups.LastRequest.Route, Is.EqualTo("settings"));
            Assert.That(view.IsBusy, Is.True);

            popups.CompletePresent();
            await WaitUntilAsync(() => !view.IsBusy);

            Assert.That(logging.ErrorCount, Is.Zero);
            presenter.Dispose();
        }

        [Test]
        public async Task SettingsRequested_WhenPresentationFails_LogsAndRestoresBusy()
        {
            RecordingMenuView view = new RecordingMenuView();
            RecordingPopupService popups = new RecordingPopupService
            {
                PresentException = new InvalidOperationException("failed")
            };
            RecordingLogService logging = new RecordingLogService();
            MenuPresenter presenter = new MenuPresenter(
                view,
                popups,
                new RecordingRouteNavigator(),
                new RecordingInputService(),
                logging,
                SampleRouting.Route,
                "Menu",
                "Start",
                "settings",
                "shop");

            presenter.Initialize();
            presenter.Activate();
            view.RequestSettings();

            await WaitUntilAsync(() => !view.IsBusy);

            Assert.That(logging.ErrorCount, Is.EqualTo(1));
            presenter.Dispose();
        }

        [Test]
        public void SettingsRequested_AfterDeactivate_DoesNotPresent()
        {
            RecordingMenuView view = new RecordingMenuView();
            RecordingPopupService popups = new RecordingPopupService();
            MenuPresenter presenter = new MenuPresenter(
                view,
                popups,
                new RecordingRouteNavigator(),
                new RecordingInputService(),
                new RecordingLogService(),
                SampleRouting.Route,
                "Menu",
                "Start",
                "settings",
                "shop");

            presenter.Initialize();
            presenter.Activate();
            presenter.Deactivate();
            view.RequestSettings();

            Assert.That(popups.PresentCount, Is.Zero);
            Assert.That(view.IsBusy, Is.False);
            presenter.Dispose();
        }

        [Test]
        public async Task Dispose_DuringPresentation_CancelsWithoutError()
        {
            RecordingMenuView view = new RecordingMenuView();
            RecordingPopupService popups = new RecordingPopupService();
            RecordingLogService logging = new RecordingLogService();
            MenuPresenter presenter = new MenuPresenter(
                view,
                popups,
                new RecordingRouteNavigator(),
                new RecordingInputService(),
                logging,
                SampleRouting.Route,
                "Menu",
                "Start",
                "settings",
                "shop");

            presenter.Initialize();
            presenter.Activate();
            view.RequestSettings();

            Assert.That(view.IsBusy, Is.True);
            presenter.Dispose();

            await WaitUntilAsync(() => popups.WasCanceled);

            Assert.That(view.IsBusy, Is.False);
            Assert.That(logging.ErrorCount, Is.Zero);
        }

        private static async Task WaitUntilAsync(Func<bool> predicate)
        {
            for (int index = 0; index < 100 && !predicate(); index++)
            {
                await Task.Yield();
            }

            Assert.That(predicate(), Is.True);
        }

        [Test]
        public async Task ShopRequested_WhenRepeated_PresentsOnceUntilComplete()
        {
            RecordingMenuView view = new RecordingMenuView();
            RecordingPopupService popups = new RecordingPopupService();
            MenuPresenter presenter = new MenuPresenter(
                view,
                popups,
                new RecordingRouteNavigator(),
                new RecordingInputService(),
                new RecordingLogService(),
                SampleRouting.Route,
                "Menu",
                "Start",
                "settings",
                "shop");

            presenter.Initialize();
            presenter.Activate();

            view.RequestShop();
            view.RequestShop();

            Assert.That(popups.PresentCount, Is.EqualTo(1));
            Assert.That(popups.LastRequest.Route, Is.EqualTo("shop"));
            Assert.That(view.IsShopBusy, Is.True);

            popups.CompletePresent();
            await WaitUntilAsync(() => !view.IsShopBusy);
            presenter.Dispose();
        }

        [Test]
        public async Task Back_WhenPopupIsOpen_DismissesItAndStaysInApp()
        {
            RecordingPopupService popups = new RecordingPopupService { Depth = 1 };
            RecordingInputService input = new RecordingInputService();
            int backgroundRequests = 0;
            MenuPresenter presenter = CreateWithBack(popups, input, () => backgroundRequests++);

            presenter.Initialize();
            presenter.Activate();
            input.Back.Perform();
            await WaitUntilAsync(() => popups.DismissCount == 1);

            Assert.That(popups.DismissCount, Is.EqualTo(1));
            Assert.That(backgroundRequests, Is.Zero);
            presenter.Dispose();
        }

        [Test]
        public async Task Back_OnRootMenu_MovesAppToBackground()
        {
            RecordingPopupService popups = new RecordingPopupService();
            RecordingInputService input = new RecordingInputService();
            int backgroundRequests = 0;
            MenuPresenter presenter = CreateWithBack(popups, input, () => backgroundRequests++);

            presenter.Initialize();
            presenter.Activate();
            input.Back.Perform();
            await WaitUntilAsync(() => backgroundRequests == 1);

            Assert.That(backgroundRequests, Is.EqualTo(1));
            Assert.That(popups.DismissCount, Is.Zero);
            presenter.Dispose();
        }

        [Test]
        public void Back_AfterDeactivate_DoesNothing()
        {
            RecordingPopupService popups = new RecordingPopupService();
            RecordingInputService input = new RecordingInputService();
            int backgroundRequests = 0;
            MenuPresenter presenter = CreateWithBack(popups, input, () => backgroundRequests++);

            presenter.Initialize();
            presenter.Activate();
            presenter.Deactivate();
            input.Back.Perform();

            Assert.That(backgroundRequests, Is.Zero);
            Assert.That(popups.DismissCount, Is.Zero);
            presenter.Dispose();
        }

        private static MenuPresenter CreateWithBack(
            RecordingPopupService popups,
            RecordingInputService input,
            Action moveToBackground)
        {
            return new MenuPresenter(
                new RecordingMenuView(),
                popups,
                new RecordingRouteNavigator(),
                input,
                new RecordingLogService(),
                SampleRouting.Route,
                "Menu",
                "Start",
                "settings",
                "shop",
                "Back",
                moveToBackground);
        }

        private sealed class RecordingMenuView : IMenuView
        {
            public event Action StartRequested
            {
                add { }
                remove { }
            }

            public event Action SettingsRequested;

            public event Action ShopRequested;

            public bool IsBusy { get; private set; }

            public bool IsStartBusy { get; private set; }

            public bool IsShopBusy { get; private set; }

            public bool IsInteractable { get; private set; }

            public void SetStartBusy(bool isBusy)
            {
                IsStartBusy = isBusy;
            }

            public void SetStartInteractable(bool isInteractable)
            {
            }

            public bool? IsStartVisible { get; private set; }

            public void SetStartVisible(bool isVisible)
            {
                IsStartVisible = isVisible;
            }

            public void SetSettingsBusy(bool isBusy)
            {
                IsBusy = isBusy;
            }

            public void SetSettingsInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void SetShopBusy(bool isBusy)
            {
                IsShopBusy = isBusy;
            }

            public void SetShopInteractable(bool isInteractable)
            {
            }

            public void RequestSettings()
            {
                SettingsRequested?.Invoke();
            }

            public void RequestShop()
            {
                ShopRequested?.Invoke();
            }
        }

        private sealed class RecordingRouteNavigator :
            IApplicationRouteNavigator
        {
            public ApplicationRoute CurrentRoute { get; private set; }

            public bool IsNavigating => false;

            public UniTask NavigateAsync(
                ApplicationRoute targetRoute,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CurrentRoute = targetRoute;
                return UniTask.CompletedTask;
            }
        }

        private sealed class RecordingInputService : IInputService
        {
            private readonly RecordingInputMap _map =
                new RecordingInputMap();

            public RecordingInputAction Back => _map.BackAction;

            public IReadOnlyList<IInputMap> Maps => new[] { _map };

            public bool IsSuspended => false;

            public bool ContainsMap(string mapId) =>
                string.Equals(mapId, _map.Id, StringComparison.Ordinal);

            public bool TryGetMap(string mapId, out IInputMap map)
            {
                map = ContainsMap(mapId) ? _map : null;
                return map != null;
            }

            public IInputMap GetMap(string mapId)
            {
                if (!TryGetMap(mapId, out IInputMap map))
                {
                    throw new InvalidOperationException();
                }

                return map;
            }

            public IInputMapHandle AcquireMap(string mapId)
            {
                _ = GetMap(mapId);
                return new RecordingMapHandle(mapId);
            }

            public IInputSuspensionHandle AcquireSuspension()
            {
                return new RecordingSuspensionHandle();
            }

            public void EnableMap(string mapId)
            {
                GetMap(mapId).Enable();
            }

            public void DisableMap(string mapId)
            {
                GetMap(mapId).Disable();
            }

            public void DisableAll()
            {
                _map.Disable();
            }
        }

        private sealed class RecordingInputMap : IInputMap
        {
            public readonly RecordingInputAction StartAction =
                new RecordingInputAction("Start");
            public readonly RecordingInputAction BackAction =
                new RecordingInputAction("Back");

            public string Id => "Menu";
            public bool IsEnabled { get; private set; }
            public IReadOnlyList<IInputAction> Actions => new[] { StartAction, BackAction };

            public void Enable() => IsEnabled = true;
            public void Disable() => IsEnabled = false;

            public bool ContainsAction(string actionId) =>
                actionId == StartAction.Id || actionId == BackAction.Id;

            public bool TryGetAction(
                string actionId,
                out IInputAction action)
            {
                action = actionId == StartAction.Id
                    ? StartAction
                    : actionId == BackAction.Id ? BackAction : null;
                return action != null;
            }

            public IInputAction GetAction(string actionId)
            {
                if (!TryGetAction(actionId, out IInputAction action))
                {
                    throw new InvalidOperationException();
                }

                return action;
            }

            public bool TryGetValueAction<TValue>(
                string actionId,
                out IInputValueAction<TValue> action)
            {
                action = null;
                return false;
            }

            public IInputValueAction<TValue> GetValueAction<TValue>(
                string actionId)
            {
                throw new InvalidOperationException();
            }
        }

        private sealed class RecordingInputAction : IInputAction
        {
            private Action _performed;

            public RecordingInputAction(string id)
            {
                Id = id;
            }

            public string Id { get; }

            public void Perform() => _performed?.Invoke();
            public bool IsEnabled => true;
            public InputActionPhase Phase => InputActionPhase.Waiting;

            public event Action Started
            {
                add { }
                remove { }
            }

            public event Action Performed
            {
                add => _performed += value;
                remove => _performed -= value;
            }

            public event Action Canceled
            {
                add { }
                remove { }
            }
        }

        private sealed class RecordingMapHandle : IInputMapHandle
        {
            public string MapId { get; }
            public bool IsActive { get; private set; } = true;

            public RecordingMapHandle(string mapId)
            {
                MapId = mapId;
            }

            public void Dispose()
            {
                IsActive = false;
            }
        }

        private sealed class RecordingSuspensionHandle :
            IInputSuspensionHandle
        {
            public bool IsActive { get; private set; } = true;

            public void Dispose()
            {
                IsActive = false;
            }
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
            private TaskCompletionSource<bool> _presentSource =
                NewSource();

            public Exception PresentException { get; set; }
            public int PresentCount { get; private set; }
            public UINavigationRequest LastRequest { get; private set; }
            public bool WasCanceled { get; private set; }
            public string CurrentRoute => string.Empty;
            public int Depth { get; set; }
            public int DismissCount { get; private set; }
            public int QueuedCount => 0;
            public bool IsNavigating => false;

            public event Action Changed;

            public Task PresentAsync(
                UINavigationRequest request,
                UIPopupPresentationMode mode =
                    UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default)
            {
                PresentCount++;
                LastRequest = request;
                cancellationToken.Register(
                    () =>
                    {
                        WasCanceled = true;
                        _presentSource.TrySetCanceled(cancellationToken);
                    });
                return PresentException == null
                    ? _presentSource.Task
                    : Task.FromException(PresentException);
            }

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                return DismissAsync(cancellationToken);
            }

            public Task<bool> DismissAsync(
                CancellationToken cancellationToken = default)
            {
                DismissCount++;
                bool dismissed = Depth > 0;
                Depth = Math.Max(0, Depth - 1);
                return Task.FromResult(dismissed);
            }

            public Task DismissAllAsync(
                bool clearQueue = true,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public UINavigationSnapshot GetSnapshot()
            {
                return default;
            }

            public void CompletePresent()
            {
                _presentSource.TrySetResult(true);
                Changed?.Invoke();
            }

            private static TaskCompletionSource<bool> NewSource()
            {
                return new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }

        private sealed class RecordingLogService : ILogService
        {
            public int ErrorCount { get; private set; }

            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
                if (level >= LogLevel.Error)
                {
                    ErrorCount++;
                }
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
                Log(level, message);
            }
        }
    }
}
