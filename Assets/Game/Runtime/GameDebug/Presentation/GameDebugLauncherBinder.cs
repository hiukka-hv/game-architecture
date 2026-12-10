using System;
using Game.Configuration;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.UINavigation;
using UnityEngine;

namespace Game.GameDebug
{
    /// <summary>
    /// The button that opens the Debug popup. Put it on a screen or HUD of any scene whose navigation catalog has
    /// the debug route; it hides itself unless the build allows debug (<see cref="GameRuntimeOptions.IsDebugEnabled"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameDebugLauncherBinder : PresenterBinder
    {
        public const string DefaultRoute = "debug";

        [SerializeField] private MonoBehaviour button;
        [SerializeField] private string route = DefaultRoute;

        protected override IPresenter CreatePresenter(IServiceProvider serviceProvider)
        {
            if (!(button is IActionButtonView view))
            {
                throw new InvalidOperationException("Debug launcher 'button' must implement IActionButtonView.");
            }

            var options = serviceProvider.GetService(typeof(GameRuntimeOptions)) as GameRuntimeOptions;
            return new GameDebugLauncherPresenter(new LauncherView(view), options?.IsDebugEnabled ?? false,
                serviceProvider.GetRequiredService<IUIPopupService>(), route);
        }

        internal sealed class LauncherView : IGameDebugLauncherView
        {
            private readonly IActionButtonView _button;

            public LauncherView(IActionButtonView button) => _button = button;

            public event Action Clicked
            {
                add => _button.Clicked += value;
                remove => _button.Clicked -= value;
            }

            public void SetVisible(bool isVisible) => _button.SetVisible(isVisible);

            public void SetBusy(bool isBusy) => _button.SetBusy(isBusy);
        }
    }

    public interface IGameDebugLauncherView : IPresenterView
    {
        event Action Clicked;

        void SetVisible(bool isVisible);

        void SetBusy(bool isBusy);
    }

    /// <summary>Shows the launcher only in debug builds and opens the Debug popup on a click.</summary>
    public sealed class GameDebugLauncherPresenter : Presenter<IGameDebugLauncherView>
    {
        private readonly bool _enabled;
        private readonly IUIPopupService _popups;
        private readonly UINavigationRequest _request;
        private bool _opening;

        public GameDebugLauncherPresenter(IGameDebugLauncherView view, bool enabled, IUIPopupService popups,
            string route)
            : base(view)
        {
            _enabled = enabled;
            _popups = popups ?? throw new ArgumentNullException(nameof(popups));
            _request = new UINavigationRequest(string.IsNullOrWhiteSpace(route) ? GameDebugLauncherBinder.DefaultRoute
                : route);
        }

        protected override void OnActivate()
        {
            View.SetVisible(_enabled);
            if (_enabled)
            {
                View.Clicked += OnClicked;
            }
        }

        protected override void OnDeactivate()
        {
            View.Clicked -= OnClicked;
        }

        private async void OnClicked()
        {
            if (_opening || _popups.CurrentRoute == _request.Route)
            {
                return;
            }

            _opening = true;
            View.SetBusy(true);
            try
            {
                await _popups.PresentAsync(_request, UIPopupPresentationMode.Enqueue, LifetimeToken);
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                _opening = false;
                if (!LifetimeToken.IsCancellationRequested)
                {
                    View.SetBusy(false);
                }
            }
        }
    }
}
