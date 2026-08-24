using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Menu;
using NUnit.Framework;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests
{
    public sealed class MenuPresenterTests
    {
        [Test]
        public async Task SettingsRequested_WhenRepeated_PresentsOnceUntilComplete()
        {
            RecordingMenuView view = new RecordingMenuView();
            RecordingPopupService popups = new RecordingPopupService();
            RecordingLogService logging = new RecordingLogService();
            MenuPresenter presenter = new MenuPresenter(
                view,
                popups,
                logging,
                "settings");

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
                logging,
                "settings");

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
                new RecordingLogService(),
                "settings");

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
                logging,
                "settings");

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

        private sealed class RecordingMenuView : IMenuView
        {
            public event Action SettingsRequested;

            public bool IsBusy { get; private set; }

            public bool IsInteractable { get; private set; }

            public void SetSettingsBusy(bool isBusy)
            {
                IsBusy = isBusy;
            }

            public void SetSettingsInteractable(bool isInteractable)
            {
                IsInteractable = isInteractable;
            }

            public void RequestSettings()
            {
                SettingsRequested?.Invoke();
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
            public int Depth => 0;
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

            public Task<bool> DismissAsync(
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(false);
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
