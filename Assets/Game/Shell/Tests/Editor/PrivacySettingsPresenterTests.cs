using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using NUnit.Framework;
using UnityArchitect.Systems.Advertising;
using UnityArchitect.Systems.Logging;

namespace Game.Tests
{
    public sealed class PrivacySettingsPresenterTests
    {
        [Test]
        public void Row_ShowsOnlyWhenPrivacyOptionsAreRequired()
        {
            var view = new FakeView();
            var consent = new FakeConsent(Snapshot(false));
            var presenter = new PrivacySettingsPresenter(view, consent, new SilentLog());
            presenter.Initialize();
            presenter.Activate();

            Assert.That(view.IsVisible, Is.False);
            consent.Publish(Snapshot(true));
            Assert.That(view.IsVisible, Is.True);

            presenter.Dispose();
        }

        [Test]
        public void Row_StaysHiddenWithoutAdvertising()
        {
            var view = new FakeView();
            var presenter = new PrivacySettingsPresenter(view, null, new SilentLog());
            presenter.Initialize();
            presenter.Activate();

            Assert.That(view.IsVisible, Is.False);
            presenter.Dispose();
        }

        [Test]
        public void Manage_OpensTheFormOnceWhileItIsOpen()
        {
            var view = new FakeView();
            var consent = new FakeConsent(Snapshot(true));
            var presenter = new PrivacySettingsPresenter(view, consent, new SilentLog());
            presenter.Initialize();
            presenter.Activate();

            view.Click();
            view.Click();
            Assert.That(consent.ShowCount, Is.EqualTo(1));
            Assert.That(view.IsBusy, Is.True);

            consent.FinishForm();
            Assert.That(view.IsBusy, Is.False);
            presenter.Dispose();
        }

        private static AdvertisingConsentSnapshot Snapshot(bool privacyOptions) =>
            new AdvertisingConsentSnapshot(true, false, AdvertisingConsentStatus.Obtained, "", privacyOptions);

        private sealed class FakeView : IPrivacySettingsView
        {
            public event Action ManageRequested;
            public bool IsVisible { get; private set; }
            public bool IsBusy { get; private set; }
            public void SetVisible(bool isVisible) => IsVisible = isVisible;
            public void SetBusy(bool isBusy) => IsBusy = isBusy;
            public void Click() => ManageRequested?.Invoke();
        }

        private sealed class FakeConsent : IAdvertisingConsentService
        {
            private TaskCompletionSource<bool> _form;

            public FakeConsent(AdvertisingConsentSnapshot current) => Current = current;

            public AdvertisingConsentSnapshot Current { get; private set; }
            public event Action<AdvertisingConsentSnapshot> Changed;
            public int ShowCount { get; private set; }

            public void Publish(AdvertisingConsentSnapshot snapshot)
            {
                Current = snapshot;
                Changed?.Invoke(snapshot);
            }

            public void FinishForm() => _form.SetResult(true);

            public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task RefreshAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

            public Task ShowPrivacyOptionsAsync(CancellationToken cancellationToken = default)
            {
                ShowCount++;
                _form = new TaskCompletionSource<bool>();
                return _form.Task;
            }

            public void Dispose()
            {
            }
        }

        private sealed class SilentLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => false;
            public void Log(LogLevel level, string message)
            {
            }

            public void Log(LogLevel level, string message, Exception exception)
            {
            }
        }
    }
}
