using System;
using System.Threading;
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
    /// Opens the Shop popup when its button is tapped, such as the plus of a coin counter, and tells the Shop which
    /// placement opened it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopOpenButton : PresenterBinder
    {
        [SerializeField, Tooltip("The button; it must implement IActionButtonView.")]
        private MonoBehaviour button;

        [SerializeField, PopupRoute(typeof(ShopPopupNavigationTarget))]
        private string shopRoute = "shop";

        [SerializeField, TrackingPlacement(TrackingPlacementKind.Iap),
         Tooltip("The placement the Shop reports when this button opens it.")]
        private string trackingPlacement = "coin_plus";

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            IActionButtonView view = button as IActionButtonView
                ?? throw new InvalidOperationException($"Shop button '{name}' needs a button that implements " +
                    $"{nameof(IActionButtonView)}.");
            return new ShopOpenPresenter(new ButtonView(view), serviceProvider.GetRequiredService<IUIPopupService>(),
                serviceProvider.GetRequiredService<ILogService>(),
                new UINavigationRequest(shopRoute, new ShopRequest(trackingPlacement)));
        }

        /// <summary>Opens the Shop on each tap; a tap while it opens is ignored. Main thread only.</summary>
        private sealed class ShopOpenPresenter : Presenter<ButtonView>
        {
            private readonly IUIPopupService _popups;
            private readonly ILogService _logging;
            private readonly UINavigationRequest _request;
            private bool _opening;

            public ShopOpenPresenter(ButtonView view, IUIPopupService popups, ILogService logging,
                UINavigationRequest request)
                : base(view)
            {
                _popups = popups;
                _logging = logging.For<ShopOpenButton>();
                _request = request;
            }

            protected override void OnActivate() => View.Button.Clicked += OnClicked;

            protected override void OnDeactivate() => View.Button.Clicked -= OnClicked;

            protected override void OnDispose() => View.Button.Clicked -= OnClicked;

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
                    _logging.Error("Opening the Shop failed.", exception);
                }
                finally
                {
                    _opening = false;
                }
            }
        }

        private sealed class ButtonView : IPresenterView
        {
            public ButtonView(IActionButtonView button) => Button = button;

            public IActionButtonView Button { get; }
        }
    }
}
