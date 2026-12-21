using System;
using System.Linq;
using Game.Persistent.IAP;
using Game.Tracking;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.UINavigation;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.Shop
{
    /// <summary>
    /// A button that opens a pack offer popup, such as Remove Ads on the Menu, under its tracking placement. It hides
    /// its content once the pack is sold out, on this launch or an earlier one.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PackOfferButton : PresenterBinder
    {
        [SerializeField, Tooltip("The button; it must implement IActionButtonView.")]
        private MonoBehaviour button;

        [SerializeField, Tooltip("Hidden while the pack is sold out; leave the binder outside it.")]
        private GameObject content;

        [SerializeField, Tooltip("The pack the popup sells; the button hides when it is sold out.")]
        private IAPPack pack;

        [SerializeField, PopupRoute(typeof(PackOfferPopupNavigationTarget))]
        private string popupRoute;

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Iap),
         Tooltip("The placement the popup reports when this button opens it.")]
        private string trackingPlacement;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            IActionButtonView view = button as IActionButtonView
                ?? throw new InvalidOperationException($"Pack offer button '{name}' needs a button that implements " +
                    $"{nameof(IActionButtonView)}.");
            if (content == null || pack == null)
            {
                throw new InvalidOperationException($"Pack offer button '{name}' needs its content and pack.");
            }

            if (string.IsNullOrEmpty(popupRoute))
            {
                throw new InvalidOperationException($"Pack offer button '{name}' needs its popup route.");
            }

            return new OpenPresenter(new ButtonView(view, content), pack, serviceProvider.GetService<IAPPackService>(),
                serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                new UINavigationRequest(popupRoute, new ShopRequest(trackingPlacement)));
        }

        /// <summary>Opens the popup on each tap, ignoring taps while it opens. Main thread only.</summary>
        private sealed class OpenPresenter : Presenter<ButtonView>
        {
            private readonly IAPPack _pack;
            private readonly IAPPackService _packs;
            private readonly IUIPopupService _popups;
            private readonly ILogService _log;
            private readonly UINavigationRequest _request;
            private bool _opening;

            public OpenPresenter(ButtonView view, IAPPack pack, IAPPackService packs, IUIPopupService popups,
                ILogService log, UINavigationRequest request)
                : base(view)
            {
                _pack = pack;
                _packs = packs;
                _popups = popups;
                _log = log.For<PackOfferButton>();
                _request = request;
            }

            protected override void OnActivate()
            {
                View.Button.Clicked += OnClicked;
                if (_packs != null)
                {
                    _packs.Changed += OnPackChanged;
                }

                Refresh();
            }

            protected override void OnDeactivate() => Unsubscribe();

            protected override void OnDispose() => Unsubscribe();

            private void Unsubscribe()
            {
                View.Button.Clicked -= OnClicked;
                if (_packs != null)
                {
                    _packs.Changed -= OnPackChanged;
                }
            }

            private void OnPackChanged(IAPPack pack) => Refresh();

            // The pack service lists only packs that can still be bought; without it nothing is sold.
            private void Refresh() =>
                View.Content.SetActive(_packs != null && _packs.GetOffers().Any(offer => offer.Pack.Id == _pack.Id));

            private async void OnClicked()
            {
                if (_opening)
                {
                    return;
                }

                _opening = true;
                try
                {
                    await _popups.PresentAsync(_request, UIPopupPresentationMode.Stack, LifetimeToken);
                }
                catch (OperationCanceledException) when (LifetimeToken.IsCancellationRequested)
                {
                }
                catch (Exception exception)
                {
                    _log.Error("Opening the pack offer popup failed.", exception);
                }
                finally
                {
                    _opening = false;
                }
            }
        }

        private sealed class ButtonView : IPresenterView
        {
            public ButtonView(IActionButtonView button, GameObject content)
            {
                Button = button;
                Content = content;
            }

            public IActionButtonView Button { get; }

            public GameObject Content { get; }
        }
    }
}
