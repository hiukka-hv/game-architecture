using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent.IAP;
using Game.Shop;
using NUnit.Framework;
using UnityArchitect.Systems.IAP;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests
{
    public sealed class ShopPresenterTests
    {
        [Test]
        public async Task Activate_WhenUninitialized_InitializesAndRetriesPending()
        {
            RecordingIAPService iap = new RecordingIAPService(
                Snapshot(IAPServiceState.Uninitialized, false, false));
            RecordingShopView view = new RecordingShopView();
            ShopPresenter presenter = CreatePresenter(view, iap);

            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(
                () => iap.RetryPendingCount == 1 &&
                      view.Status == "Shop ready");

            Assert.That(iap.InitializeCount, Is.EqualTo(1));
            Assert.That(view.Status, Is.EqualTo("Shop ready"));
            presenter.Dispose();
        }

        [Test]
        public async Task Purchase_WhenProductAvailable_PresentsResultOnly()
        {
            RecordingIAPService iap = new RecordingIAPService(
                Snapshot(IAPServiceState.Ready, true, true));
            RecordingShopView view = new RecordingShopView();
            ShopPresenter presenter = CreatePresenter(view, iap);

            presenter.Initialize();
            presenter.Activate();
            Assert.That(view.PurchaseInteractable, Is.True);

            view.RequestPurchase();
            await WaitUntilAsync(
                () => iap.PurchaseCount == 1 && !view.PurchaseBusy);

            Assert.That(iap.LastProductId, Is.EqualTo("premium_access"));
            Assert.That(view.Status, Is.EqualTo("Purchase completed"));
            presenter.Dispose();
        }

        [Test]
        public async Task Purchase_WhileStoreDialogIsOpen_ShowsImmediateFeedback()
        {
            RecordingIAPService iap = new RecordingIAPService(
                Snapshot(IAPServiceState.Ready, true, true));
            var completion = new TaskCompletionSource<IAPPurchaseResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            iap.PurchaseCompletion = completion;
            RecordingShopView view = new RecordingShopView();
            ShopPresenter presenter = CreatePresenter(view, iap);

            presenter.Initialize();
            presenter.Activate();
            view.RequestPurchase();
            await WaitUntilAsync(() => iap.PurchaseCount == 1);

            Assert.That(view.PurchaseBusy, Is.True);
            Assert.That(view.PurchaseInteractable, Is.False);
            Assert.That(view.Status, Is.EqualTo("Processing purchase..."));

            completion.SetResult(
                new IAPPurchaseResult(
                    IAPPurchaseStatus.Cancelled,
                    "premium_access"));
            await WaitUntilAsync(() => !view.PurchaseBusy);
            presenter.Dispose();
        }

        [Test]
        public async Task Restore_WhenStoreInitialized_DelegatesAndRestoresInteraction()
        {
            RecordingIAPService iap = new RecordingIAPService(
                Snapshot(IAPServiceState.Degraded, false, false));
            RecordingShopView view = new RecordingShopView();
            ShopPresenter presenter = CreatePresenter(view, iap);

            presenter.Initialize();
            presenter.Activate();
            Assert.That(view.RestoreInteractable, Is.True);

            view.RequestRestore();
            await WaitUntilAsync(
                () => iap.RestoreCount == 1 && !view.RestoreBusy);

            Assert.That(view.Status, Is.EqualTo("Restore requested"));
            Assert.That(view.RestoreInteractable, Is.True);
            presenter.Dispose();
        }

        [Test]
        public async Task Close_WhenRequested_DismissesPopup()
        {
            RecordingIAPService iap = new RecordingIAPService(
                Snapshot(IAPServiceState.Ready, true, true));
            RecordingShopView view = new RecordingShopView();
            RecordingPopupService popups = new RecordingPopupService();
            ShopPresenter presenter = CreatePresenter(view, iap, popups);

            presenter.Initialize();
            presenter.Activate();
            view.RequestClose();
            await WaitUntilAsync(() => popups.DismissCount == 1);

            presenter.Dispose();
        }

        [Test]
        public async Task Activate_WhenEntitlementOwned_DisablesPurchase()
        {
            RecordingIAPService iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            RecordingShopView view = new RecordingShopView();
            ShopPresenter presenter = CreatePresenter(view, iap, entitlement: new FixedEntitlement(true));

            presenter.Initialize();
            presenter.Activate();
            await WaitUntilAsync(() => !view.PurchaseInteractable);

            Assert.That(view.Status, Is.EqualTo("Purchase completed"));
            presenter.Dispose();
        }

        [Test]
        public void Activate_WhenEntitlementCannotBeRead_KeepsPurchaseAvailable()
        {
            RecordingIAPService iap = new RecordingIAPService(Snapshot(IAPServiceState.Ready, true, true));
            RecordingShopView view = new RecordingShopView();
            FixedEntitlement entitlement = new FixedEntitlement(new InvalidOperationException("unreadable"));
            ShopPresenter presenter = CreatePresenter(view, iap, entitlement: entitlement);

            presenter.Initialize();
            presenter.Activate();

            Assert.That(view.PurchaseInteractable, Is.True);
            presenter.Dispose();
        }

        private sealed class FixedEntitlement : IGameEntitlement
        {
            private readonly Task<bool> _result;

            public FixedEntitlement(bool isGranted) => _result = Task.FromResult(isGranted);

            public FixedEntitlement(Exception failure) => _result = Task.FromException<bool>(failure);

            public string ProductId => "premium_access";

            public Task<bool> IsGrantedAsync(CancellationToken cancellationToken = default) => _result;
        }

        private static ShopPresenter CreatePresenter(
            RecordingShopView view,
            RecordingIAPService iap,
            RecordingPopupService popups = null,
            IGameEntitlement entitlement = null)
        {
            return new ShopPresenter(
                view,
                iap,
                new FixedLocalizationService(),
                popups ?? new RecordingPopupService(),
                new NoopLogService(),
                "premium_access",
                entitlement);
        }

        private static IAPServiceSnapshot Snapshot(
            IAPServiceState state,
            bool canPurchase,
            bool productAvailable)
        {
            return new IAPServiceSnapshot(
                state,
                new[]
                {
                    new IAPProductSnapshot(
                        "premium_access",
                        IAPProductType.NonConsumable,
                        productAvailable
                            ? IAPProductAvailability.Available
                            : IAPProductAvailability.Unknown,
                        "Premium Access",
                        "Premium description",
                        "$4.99",
                        4.99m,
                        "USD")
                },
                canPurchase,
                0,
                string.Empty);
        }

        private static async Task WaitUntilAsync(Func<bool> predicate)
        {
            for (int index = 0; index < 100 && !predicate(); index++)
            {
                await Task.Yield();
            }

            Assert.That(predicate(), Is.True);
        }

        private sealed class RecordingShopView : IShopView
        {
            public event Action PurchaseRequested;
            public event Action RestoreRequested;
            public event Action CloseRequested;

            public string Status { get; private set; }
            public bool PurchaseBusy { get; private set; }
            public bool RestoreBusy { get; private set; }
            public bool PurchaseInteractable { get; private set; }
            public bool RestoreInteractable { get; private set; }

            public void RequestPurchase() => PurchaseRequested?.Invoke();

            public void RequestRestore() => RestoreRequested?.Invoke();

            public void RequestClose() => CloseRequested?.Invoke();

            public void SetProductTitle(string value)
            {
            }

            public void SetProductDescription(string value)
            {
            }

            public void SetPrice(string value)
            {
            }

            public void SetStatus(string value)
            {
                Status = value;
            }

            public void SetPurchaseBusy(bool isBusy)
            {
                PurchaseBusy = isBusy;
            }

            public void SetRestoreBusy(bool isBusy)
            {
                RestoreBusy = isBusy;
            }

            public void SetCloseBusy(bool isBusy)
            {
            }

            public void SetPurchaseInteractable(bool isInteractable)
            {
                PurchaseInteractable = isInteractable;
            }

            public void SetRestoreInteractable(bool isInteractable)
            {
                RestoreInteractable = isInteractable;
            }

            public void SetCloseInteractable(bool isInteractable)
            {
            }
        }

        private sealed class RecordingIAPService : IIAPService
        {
            public IAPServiceSnapshot Current { get; private set; }
            public int InitializeCount { get; private set; }
            public int PurchaseCount { get; private set; }
            public int RestoreCount { get; private set; }
            public int RetryPendingCount { get; private set; }
            public string LastProductId { get; private set; }
            public TaskCompletionSource<IAPPurchaseResult>
                PurchaseCompletion { get; set; }

            public event Action<IAPServiceSnapshot> Changed;
            public event Action<IAPPurchaseResult> PurchaseCompleted;

            public RecordingIAPService(IAPServiceSnapshot current)
            {
                Current = current;
            }

            public Task InitializeAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                InitializeCount++;
                Current = Snapshot(IAPServiceState.Ready, true, true);
                Changed?.Invoke(Current);
                return Task.CompletedTask;
            }

            public async Task<IAPPurchaseResult> PurchaseAsync(
                string productId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PurchaseCount++;
                LastProductId = productId;
                IAPPurchaseResult result = PurchaseCompletion == null
                    ? new IAPPurchaseResult(
                        IAPPurchaseStatus.Succeeded,
                        productId,
                        "order-1")
                    : await PurchaseCompletion.Task;
                PurchaseCompleted?.Invoke(result);
                return result;
            }

            public Task<IAPRestoreResult> RestoreAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RestoreCount++;
                return Task.FromResult(new IAPRestoreResult(true));
            }

            public Task RetryPendingAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RetryPendingCount++;
                return Task.CompletedTask;
            }
        }

        private sealed class FixedLocalizationService : ILocalizationService
        {
            private readonly Dictionary<string, string> _values =
                new Dictionary<string, string>
                {
                    ["ui.shop.status.ready"] = "Shop ready",
                    ["ui.shop.status.degraded"] =
                        "Shop available with limitations",
                    ["ui.shop.status.purchased"] = "Purchase completed",
                    ["ui.shop.status.purchasing"] =
                        "Processing purchase...",
                    ["ui.shop.status.restore_requested"] =
                        "Restore requested",
                    ["ui.shop.price.unavailable"] = "Price unavailable"
                };

            public string CurrentLocale => "en";
            public string FallbackLocale => "en";
            public IReadOnlyList<string> AvailableLocales =>
                new[] { "en" };

            public event Action<string> LocaleChanged
            {
                add { }
                remove { }
            }

            public void SetLocale(string locale)
            {
            }

            public bool TryGet(string key, out string value) =>
                _values.TryGetValue(key, out value);

            public string Get(string key, string fallback = null) =>
                _values.TryGetValue(key, out string value)
                    ? value
                    : fallback ?? key;

            public string Format(string key, params object[] arguments) =>
                string.Format(Get(key), arguments);
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
            public string CurrentRoute => "shop";
            public int Depth => 1;
            public int QueuedCount => 0;
            public bool IsNavigating => false;
            public int DismissCount { get; private set; }

            public event Action Changed
            {
                add { }
                remove { }
            }

            public Task PresentAsync(
                UINavigationRequest request,
                UIPopupPresentationMode mode =
                    UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default)
            {
                return DismissAsync(cancellationToken);
            }

            public Task<bool> DismissAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                DismissCount++;
                return Task.FromResult(true);
            }

            public Task DismissAllAsync(
                bool clearQueue = true,
                CancellationToken cancellationToken = default) =>
                Task.CompletedTask;

            public UINavigationSnapshot GetSnapshot() => default;
        }

        private sealed class NoopLogService : ILogService
        {
            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level) => true;

            public void Log(LogLevel level, string message)
            {
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }
    }
}
